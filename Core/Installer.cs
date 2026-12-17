using Microsoft.Win32;

namespace PurpleOS;

/// <summary>
/// PurpleOS installs itself like Clipr: PurpleOS-Setup.exe carries the app inside, copies it to
/// %LOCALAPPDATA%\Programs\PurpleOS (no admin rights), creates shortcuts and registers in "Apps &amp; features".
/// </summary>
public static class Installer
{
    private const string AppKey = @"Software\PurpleOS";
    private const string UninstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\PurpleOS";

    public static string Version =>
        typeof(Installer).Assembly.GetName().Version is { } v ? $"{v.Major}.{v.Minor}.{v.Build}" : "0";

    public static string DefaultDir => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "PurpleOS");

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

    public static string StartMenuShortcut => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "PurpleOS.lnk");
    public static string DesktopShortcut => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "PurpleOS.lnk");

    public sealed record Options(string Dir, bool DesktopShortcut);

    public static string NormalizeDir(string picked) =>
        string.Equals(Path.GetFileName(picked.TrimEnd('\\')), "PurpleOS", StringComparison.OrdinalIgnoreCase)
            ? picked.TrimEnd('\\')
            : Path.Combine(picked, "PurpleOS");

    public enum Step { Copy, Prepare, Finish }

    public static bool HasPayload => typeof(Installer).Assembly.GetManifestResourceInfo("Payload.PurpleOS.exe.br") != null;

    private static async Task ExtractPayload(string target, Action<double> progress, long expected, CancellationToken ct)
    {
        await using var res = typeof(Installer).Assembly.GetManifestResourceStream("Payload.PurpleOS.exe.br")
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
        string target = Path.Combine(o.Dir, "PurpleOS.exe");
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
                progress.Report((Step.Copy, (double)done / total, "Copie de PurpleOS…"));
            }
            dst.Close();
            File.Move(target + ".new", target, overwrite: true);
        }
        progress.Report((Step.Copy, 1, "PurpleOS est copié"));
        await Task.Run(RemoveOldPurple, ct);

        // check the tools PurpleOS relies on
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
                k.SetValue("DisplayName", "PurpleOS");
                k.SetValue("DisplayVersion", Version);
                k.SetValue("Publisher", "PurpleOS");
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

    /// <summary>The first test builds were called "Purple": remove that install (its Windows backup is kept and migrated).</summary>
    private static void RemoveOldPurple()
    {
        try
        {
            string? dir;
            using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Purple")) dir = k?.GetValue("InstallDir") as string;
            foreach (var p in Process.GetProcessesByName("Purple")) { try { p.Kill(true); p.WaitForExit(3000); } catch { } }
            TryDelete(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "Purple.lnk"));
            TryDelete(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "Purple.lnk"));
            Registry.CurrentUser.DeleteSubKeyTree(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\Purple", false);
            Registry.CurrentUser.DeleteSubKeyTree(@"Software\Purple", false);
            if (dir != null)
            {
                TryDelete(Path.Combine(dir, "Purple.exe"));
                try { Directory.Delete(dir); } catch { }
            }
        }
        catch (Exception ex) { Log.Write("Old Purple cleanup: " + ex.Message); }
    }

    private static void CloseRunningInstances(string dir)
    {
        foreach (var p in Process.GetProcessesByName("PurpleOS"))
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

    /// <summary>Removes PurpleOS. Windows settings are restored first if the user asked for it.</summary>
    public static void Uninstall(bool restoreWindows)
    {
        if (restoreWindows) { try { Reg.RestoreAll(); } catch (Exception ex) { Log.Write("Restore on uninstall: " + ex.Message); } }
        // the PurpleOS desktop: the Windows taskbar comes back, no more start with Windows
        try
        {
            if (System.Windows.Application.Current is App app) app.StopShell();
            Shell.Taskbar.Restore(AppSettings.Load());
            Shell.ShellService.StartWithWindows(false);
        }
        catch (Exception ex) { Log.Write("Shell on uninstall: " + ex.Message); }
        string dir = InstalledDir ?? Path.GetDirectoryName(CurrentExe)!;
        CloseRunningInstances(dir);
        try { Shell.Taskbar.Restore(AppSettings.Load()); } catch { } // again: a running PurpleOS may have hidden it meanwhile
        TryDelete(StartMenuShortcut);
        TryDelete(DesktopShortcut);
        try { Registry.CurrentUser.DeleteSubKeyTree(UninstallKey, false); } catch { }
        try { Registry.CurrentUser.DeleteSubKeyTree(AppKey, false); } catch { }
        try { Directory.Delete(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "PurpleOS"), true); } catch { }

        // The running exe cannot delete itself: a hidden cmd finishes the job once we have exited.
        string exe = Path.Combine(dir, "PurpleOS.exe");
        Process.Start(new ProcessStartInfo("cmd.exe", $"/c ping 127.0.0.1 -n 3 > nul & del /f /q \"{exe}\" & rmdir \"{dir}\"")
        {
            CreateNoWindow = true, UseShellExecute = false, WindowStyle = ProcessWindowStyle.Hidden,
        });
    }
}
