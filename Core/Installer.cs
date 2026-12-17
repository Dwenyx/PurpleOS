using Microsoft.Win32;

namespace Purple;

/// <summary>
/// Purple installs itself like Clipr: Purple-Setup.exe carries the app inside, copies it to
/// %LOCALAPPDATA%\Programs\Purple (no admin rights), creates shortcuts and registers in "Apps &amp; features".
/// </summary>
public static class Installer
{
    private const string AppKey = @"Software\Purple";
    private const string UninstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\Purple";

    public static string Version =>
        typeof(Installer).Assembly.GetName().Version is { } v ? $"{v.Major}.{v.Minor}.{v.Build}" : "0";

    public static string DefaultDir => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "Purple");

    public static string? InstalledDir
    {
        get
        {
            using var k = Registry.CurrentUser.OpenSubKey(AppKey);
            return k?.GetValue("InstallDir") as string;
        }
    }

    public static string CurrentExe => Environment.ProcessPath!;

    public static bool IsRunningInstalled
    {
        get
        {
            var dir = InstalledDir;
            if (dir == null) return false;
            return string.Equals(Path.GetFullPath(Path.GetDirectoryName(CurrentExe)!).TrimEnd('\\'),
                                 Path.GetFullPath(dir).TrimEnd('\\'), StringComparison.OrdinalIgnoreCase);
        }
    }

    public static string StartMenuShortcut => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "Purple.lnk");
    public static string DesktopShortcut => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "Purple.lnk");

    public sealed record Options(string Dir, bool DesktopShortcut);

    public static string NormalizeDir(string picked) =>
        string.Equals(Path.GetFileName(picked.TrimEnd('\\')), "Purple", StringComparison.OrdinalIgnoreCase)
            ? picked.TrimEnd('\\')
            : Path.Combine(picked, "Purple");

    public enum Step { Copy, Prepare, Finish }

    public static bool HasPayload => typeof(Installer).Assembly.GetManifestResourceInfo("Payload.Purple.exe.br") != null;

    private static async Task ExtractPayload(string target, Action<double> progress, long expected, CancellationToken ct)
    {
        await using var res = typeof(Installer).Assembly.GetManifestResourceStream("Payload.Purple.exe.br")
            ?? throw new InvalidDataException("Fichier d'installation incomplet.");
        await using var brotli = new System.IO.Compression.BrotliStream(res, System.IO.Compression.CompressionMode.Decompress);
        await using (var dst = new FileStream(target + ".new", FileMode.Create, FileAccess.Write, FileShare.None, 1 << 20))
        {
            var buf = new byte[1 << 20];
            long done = 0;
            int read;
            while ((read = await brotli.ReadAsync(buf, ct)) > 0)
            {
                await dst.WriteAsync(buf.AsMemory(0, read), ct);
                done += read;
                progress(Math.Min(0.99, (double)done / expected));
            }
        }
        File.Move(target + ".new", target, overwrite: true);
    }

    public static async Task<string> InstallAsync(Options o, IProgress<(Step step, double frac, string detail)> progress, CancellationToken ct)
    {
        progress.Report((Step.Copy, 0, "Fermeture des anciennes versions…"));
        o = o with { Dir = NormalizeDir(o.Dir) };
        await Task.Run(() => CloseRunningInstances(o.Dir), ct);
        Directory.CreateDirectory(o.Dir);
        string target = Path.Combine(o.Dir, "Purple.exe");
        if (HasPayload)
        {
            await ExtractPayload(target, f => progress.Report((Step.Copy, f, "Installation de l'application…")), 150_000_000, ct);
        }
        else if (!string.Equals(Path.GetFullPath(CurrentExe), Path.GetFullPath(target), StringComparison.OrdinalIgnoreCase))
        {
            await using var src = new FileStream(CurrentExe, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            await using var dst = new FileStream(target + ".new", FileMode.Create, FileAccess.Write);
            var buf = new byte[1 << 20];
            long done = 0, total = src.Length;
            int read;
            while ((read = await src.ReadAsync(buf, ct)) > 0)
            {
                await dst.WriteAsync(buf.AsMemory(0, read), ct);
                done += read;
                progress.Report((Step.Copy, (double)done / total, "Copie de Purple…"));
            }
            dst.Close();
            File.Move(target + ".new", target, overwrite: true);
        }
        progress.Report((Step.Copy, 1, "Purple est copié"));

        // check the tools Purple relies on
        progress.Report((Step.Prepare, 0.3, "Vérification de winget…"));
        await Task.Delay(250, ct);
        string detail = Winget.Available ? "Téléchargements prêts" : "winget absent : la Bibliothèque te proposera de l'installer";
        progress.Report((Step.Prepare, 0.7, Native.IsWindows11 ? "Windows 11 détecté" : "Windows 10 détecté"));
        await Task.Delay(250, ct);
        progress.Report((Step.Prepare, 1, detail));

        progress.Report((Step.Finish, 0.2, "Création des raccourcis…"));
        await Task.Run(() =>
        {
            CreateShortcut(StartMenuShortcut, target);
            if (o.DesktopShortcut) CreateShortcut(DesktopShortcut, target);
            else TryDelete(DesktopShortcut);

            using (var k = Registry.CurrentUser.CreateSubKey(AppKey)) k.SetValue("InstallDir", o.Dir);
            using (var k = Registry.CurrentUser.CreateSubKey(UninstallKey))
            {
                k.SetValue("DisplayName", "Purple");
                k.SetValue("DisplayVersion", Version);
                k.SetValue("Publisher", "Purple");
                k.SetValue("DisplayIcon", target);
                k.SetValue("InstallLocation", o.Dir);
                k.SetValue("UninstallString", $"\"{target}\" --uninstall");
                k.SetValue("NoModify", 1, RegistryValueKind.DWord);
                k.SetValue("NoRepair", 1, RegistryValueKind.DWord);
                k.SetValue("EstimatedSize", (int)(new FileInfo(target).Length / 1024), RegistryValueKind.DWord);
            }
        }, ct);
        RefreshShellIcons();
        progress.Report((Step.Finish, 1, "Tout est prêt"));
        return target;
    }

    private static void CloseRunningInstances(string dir)
    {
        foreach (var p in Process.GetProcessesByName("Purple"))
        {
            try
            {
                if (p.Id == Environment.ProcessId) continue;
                var path = p.MainModule?.FileName;
                if (path != null && path.StartsWith(dir, StringComparison.OrdinalIgnoreCase))
                {
                    p.Kill(true);
                    p.WaitForExit(3000);
                }
            }
            catch { }
        }
    }

    private static void CreateShortcut(string lnk, string target)
    {
        try
        {
            var shellType = Type.GetTypeFromProgID("WScript.Shell")!;
            dynamic shell = Activator.CreateInstance(shellType)!;
            dynamic sc = shell.CreateShortcut(lnk);
            sc.TargetPath = target;
            sc.WorkingDirectory = Path.GetDirectoryName(target);
            sc.IconLocation = target + ",0";
            sc.Description = "Personnalise ton Windows";
            sc.Save();
        }
        catch (Exception ex) { Log.Write("Shortcut: " + ex.Message); }
    }

    private static void RefreshShellIcons()
    {
        try { SHChangeNotify(0x08000000, 0, IntPtr.Zero, IntPtr.Zero); } catch { }
    }

    [System.Runtime.InteropServices.DllImport("shell32.dll")]
    private static extern void SHChangeNotify(int eventId, int flags, IntPtr item1, IntPtr item2);

    private static void TryDelete(string path)
    {
        try { if (File.Exists(path)) File.Delete(path); } catch { }
    }

    /// <summary>Removes Purple. Windows settings are restored first if the user asked for it.</summary>
    public static void Uninstall(bool restoreWindows)
    {
        if (restoreWindows) { try { Reg.RestoreAll(); } catch (Exception ex) { Log.Write("Restore on uninstall: " + ex.Message); } }
        string dir = InstalledDir ?? Path.GetDirectoryName(CurrentExe)!;
        CloseRunningInstances(dir);
        TryDelete(StartMenuShortcut);
        TryDelete(DesktopShortcut);
        try { Registry.CurrentUser.DeleteSubKeyTree(UninstallKey, false); } catch { }
        try { Registry.CurrentUser.DeleteSubKeyTree(AppKey, false); } catch { }
        try { Directory.Delete(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Purple"), true); } catch { }

        // The running exe cannot delete itself: a hidden cmd finishes the job once we have exited.
        string exe = Path.Combine(dir, "Purple.exe");
        Process.Start(new ProcessStartInfo("cmd.exe", $"/c ping 127.0.0.1 -n 3 > nul & del /f /q \"{exe}\" & rmdir \"{dir}\"")
        {
            CreateNoWindow = true, UseShellExecute = false, WindowStyle = ProcessWindowStyle.Hidden,
        });
    }
}
