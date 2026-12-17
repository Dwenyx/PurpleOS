using System.Text;
using System.Text.RegularExpressions;

namespace PurpleOS;

/// <summary>Installs and removes apps with winget (App Installer), which ships with Windows 10/11.</summary>
public static class Winget
{
    public static string? Exe
    {
        get
        {
            var local = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Microsoft", "WindowsApps", "winget.exe");
            if (File.Exists(local)) return local;
            foreach (var dir in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(';'))
            {
                try { var p = Path.Combine(dir.Trim(), "winget.exe"); if (File.Exists(p)) return p; } catch { }
            }
            return null;
        }
    }

    public static bool Available => Exe != null;

    /// <summary>Runs winget; onLine gets each output line (progress bars included). Returns the exit code.</summary>
    private static async Task<(int code, string output)> RunAsync(string args, Action<string>? onLine, CancellationToken ct)
    {
        var exe = Exe ?? throw new InvalidOperationException("winget est introuvable. Installe « Programme d'installation d'application » depuis le Microsoft Store.");
        var psi = new ProcessStartInfo(exe, args)
        {
            UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardOutput = true, RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
        };
        using var p = new Process { StartInfo = psi };
        var all = new StringBuilder();
        p.Start();
        // progress bars rewrite the same line with \r: split on both
        var reader = Task.Run(async () =>
        {
            var buf = new char[256];
            var line = new StringBuilder();
            int n;
            while ((n = await p.StandardOutput.ReadAsync(buf, 0, buf.Length)) > 0)
            {
                for (int i = 0; i < n; i++)
                {
                    char c = buf[i];
                    if (c == '\r' || c == '\n')
                    {
                        if (line.Length > 0) { var s = line.ToString(); all.AppendLine(s); onLine?.Invoke(s); line.Clear(); }
                    }
                    else line.Append(c);
                }
            }
            if (line.Length > 0) { all.AppendLine(line.ToString()); onLine?.Invoke(line.ToString()); }
        });
        var err = p.StandardError.ReadToEndAsync();
        using (ct.Register(() => { try { p.Kill(true); } catch { } }))
        {
            await p.WaitForExitAsync(ct).ConfigureAwait(false);
        }
        await reader;
        all.Append(await err);
        return (p.ExitCode, all.ToString());
    }

    private static readonly Regex Percent = new(@"(\d{1,3})\s?%", RegexOptions.Compiled);
    private static readonly Regex Bytes = new(@"([\d.,]+)\s*(KB|MB|GB)\s*/\s*([\d.,]+)\s*(KB|MB|GB)", RegexOptions.Compiled);

    public enum Phase { Download, Install }

    /// <summary>progress: (phase, fraction 0..1 or -1 when unknown, detail).</summary>
    public static async Task InstallAsync(string id, IProgress<(Phase phase, double frac, string detail)> progress, CancellationToken ct)
    {
        progress.Report((Phase.Download, -1, "Connexion…"));
        var phase = Phase.Download;
        var (code, output) = await RunAsync(
            $"install --id {id} -e --silent --accept-package-agreements --accept-source-agreements --disable-interactivity",
            line =>
            {
                if (line.Contains("Successfully verified", StringComparison.OrdinalIgnoreCase) ||
                    line.Contains("Starting package install", StringComparison.OrdinalIgnoreCase) ||
                    line.Contains("Démarrage de l", StringComparison.OrdinalIgnoreCase))
                    phase = Phase.Install;
                var b = Bytes.Match(line);
                if (b.Success && phase == Phase.Download)
                {
                    double done = Num(b.Groups[1].Value, b.Groups[2].Value), total = Num(b.Groups[3].Value, b.Groups[4].Value);
                    if (total > 0) progress.Report((phase, Math.Clamp(done / total, 0, 1), $"{b.Groups[1].Value} {b.Groups[2].Value} sur {b.Groups[3].Value} {b.Groups[4].Value}"));
                    return;
                }
                var m = Percent.Match(line);
                if (m.Success && int.TryParse(m.Groups[1].Value, out int pct))
                {
                    progress.Report((phase, Math.Clamp(pct / 100.0, 0, 1), phase == Phase.Download ? "Téléchargement…" : "Installation…"));
                    return;
                }
                if (phase == Phase.Install) progress.Report((phase, -1, "Installation…"));
            }, ct);
        // 0 = ok; -1978335189 = already installed / no upgrade available
        if (code != 0 && code != -1978335189 && code != -1978335135)
        {
            Log.Write($"winget install {id} failed ({code}):\n{output}");
            throw new InvalidOperationException(FriendlyError(code, output));
        }
    }

    public static async Task UninstallAsync(string id, CancellationToken ct)
    {
        var (code, output) = await RunAsync($"uninstall --id {id} -e --silent --accept-source-agreements --disable-interactivity", null, ct);
        if (code != 0)
        {
            Log.Write($"winget uninstall {id} failed ({code}):\n{output}");
            throw new InvalidOperationException(FriendlyError(code, output));
        }
    }

    /// <summary>Ids from the catalog that are installed on this PC (one winget call for all).</summary>
    public static async Task<HashSet<string>> InstalledAsync(IEnumerable<string> ids, CancellationToken ct)
    {
        var found = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        // "export" writes full package ids as JSON ("list" truncates long ids in its table)
        var file = Path.Combine(Path.GetTempPath(), "purpleos-winget-" + Environment.ProcessId + ".json");
        try
        {
            await RunAsync($"export -o \"{file}\" --accept-source-agreements --disable-interactivity", null, ct);
            if (File.Exists(file))
            {
                using var doc = System.Text.Json.JsonDocument.Parse(await File.ReadAllTextAsync(file, ct));
                foreach (var src in doc.RootElement.GetProperty("Sources").EnumerateArray())
                    foreach (var pkg in src.GetProperty("Packages").EnumerateArray())
                        if (pkg.TryGetProperty("PackageIdentifier", out var id) && id.GetString() is string s) found.Add(s);
            }
        }
        catch (Exception ex) { Log.Write("winget export: " + ex.Message); }
        finally { try { File.Delete(file); } catch { } }

        if (found.Count == 0)
        {
            try
            {
                var (_, output) = await RunAsync("list --accept-source-agreements --disable-interactivity", null, ct);
                foreach (var id in ids)
                    if (output.Contains(id, StringComparison.OrdinalIgnoreCase)) found.Add(id);
            }
            catch (Exception ex) { Log.Write("winget list: " + ex.Message); }
        }
        found.IntersectWith(ids);
        return found;
    }

    private static double Num(string v, string unit)
    {
        double.TryParse(v.Replace(',', '.'), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var d);
        return d * unit switch { "GB" => 1 << 30, "MB" => 1 << 20, _ => 1 << 10 };
    }

    private static string FriendlyError(int code, string output) => code switch
    {
        -1978335212 => "Cette app est introuvable dans le catalogue winget.",
        -1978335230 or -1978334975 => "Pas de connexion Internet ?",
        -1978335215 => "L'installation a été annulée.",
        -1978334963 or -1978334964 => "Une autre installation est en cours, réessaie dans un instant.",
        _ => "L'installation a échoué (code " + code + "). Détails dans le journal.",
    };
}
