using System.Windows;
using System.Windows.Threading;

namespace PurpleOS.Shell;

/// <summary>
/// Runs the PurpleOS desktop: the Dock, the menu bar, and the watch on open windows that both rely on.
/// Everything here can be switched off and puts Windows back as it was.
/// </summary>
public sealed class ShellService
{
    public AppSettings Settings { get; }
    public DockWindow? Dock { get; private set; }
    public MenuBarWindow? MenuBar { get; private set; }

    /// <summary>Open windows by program (lower-case .exe path), most recent first.</summary>
    public Dictionary<string, List<IntPtr>> Running { get; private set; } = new();
    public event Action? RunningChanged;
    public event Action? ForegroundChanged;

    public IntPtr Foreground { get; private set; }
    public string ForegroundApp { get; private set; } = "Bureau";
    public bool Fullscreen { get; private set; }

    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(450) };
    private int _tick;
    private string _runningKey = "";
    private static readonly string Self = (Environment.ProcessPath ?? "").ToLowerInvariant();
    private static readonly HashSet<string> Ignored = new(StringComparer.OrdinalIgnoreCase)
    {
        "applicationframehost.exe", "textinputhost.exe", "shellexperiencehost.exe", "startmenuexperiencehost.exe",
        "searchhost.exe", "lockapp.exe", "systemsettingsbroker.exe",
    };

    public ShellService(AppSettings settings)
    {
        Settings = settings;
        _timer.Tick += (_, _) => Tick();
    }

    /// <summary>Creates or removes the Dock and menu bar to match the settings.</summary>
    public void Apply()
    {
        try
        {
            // for now PurpleOS only changes the taskbar: the top menu bar stays off
            if (MenuBar != null) { MenuBar.CloseBar(); MenuBar = null; }

            if (Settings.DockEnabled && Dock == null) { Dock = new DockWindow(this); Dock.Show(); }
            else if (!Settings.DockEnabled && Dock != null) { Dock.CloseDock(); Dock = null; }
            Dock?.Rebuild();

            if (Settings.DockEnabled && Settings.HideTaskbar) Taskbar.Hide(Settings);
            else Taskbar.Restore(Settings);

            if (Settings.ShellActive) { _timer.Start(); Refresh(force: true); }
            else _timer.Stop();
            StartWithWindows(Settings.ShellActive);
        }
        catch (Exception ex) { Log.Write("Shell apply: " + ex); }
    }

    public void Stop()
    {
        _timer.Stop();
        MenuBar?.CloseBar(); MenuBar = null;
        Dock?.CloseDock(); Dock = null;
        Taskbar.Restore(Settings);
    }

    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

    /// <summary>The desktop must come back after a restart: PurpleOS starts quietly with Windows while it is on.</summary>
    public static void StartWithWindows(bool on)
    {
        try
        {
            using var k = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(RunKey);
            if (on && Installer.IsRunningInstalled) k.SetValue("PurpleOS", $"\"{Environment.ProcessPath}\" --shell");
            else if (!on) k.DeleteValue("PurpleOS", false);
        }
        catch (Exception ex) { Log.Write("Run key: " + ex.Message); }
    }

    private void Tick()
    {
        _tick++;
        // foreground app + full screen (games, videos): the desktop steps aside
        var fg = Win32.GetForegroundWindow();
        bool full = IsFullscreen(fg);
        if (full != Fullscreen)
        {
            Fullscreen = full;
            Dock?.SetHidden(full);
            MenuBar?.SetHidden(full);
        }
        if (fg != Foreground)
        {
            Foreground = fg;
            UpdateForegroundName(fg);
        }
        if (Settings.DockEnabled && Settings.HideTaskbar && _tick % 4 == 0) Taskbar.Hide(Settings);
        if (_tick % 3 == 0) Refresh();
    }

    private readonly Dictionary<uint, string> _names = new();

    private void UpdateForegroundName(IntPtr fg)
    {
        string name = "Bureau";
        try
        {
            string cls = Win32.ClassName(fg);
            if (fg != IntPtr.Zero && cls is not ("Progman" or "WorkerW" or "Shell_TrayWnd") && !IsOurs(fg))
            {
                Win32.GetWindowThreadProcessId(fg, out uint pid);
                if (!_names.TryGetValue(pid, out var n))
                {
                    n = AppName(Win32.ProcessPath(pid)) ?? Win32.Title(fg);
                    if (_names.Count > 200) _names.Clear();
                    _names[pid] = n;
                }
                name = string.IsNullOrWhiteSpace(n) ? "Bureau" : n;
            }
            else if (IsOurs(fg)) name = ForegroundApp; // clicking the Dock or menu bar keeps the current name
        }
        catch { }
        ForegroundApp = name;
        ForegroundChanged?.Invoke();
    }

    private static bool IsOurs(IntPtr hwnd)
    {
        Win32.GetWindowThreadProcessId(hwnd, out uint pid);
        return pid == (uint)Environment.ProcessId && Win32.ClassName(hwnd).StartsWith("HwndWrapper", StringComparison.Ordinal) && !IsMainWindow(hwnd);
    }

    private static bool IsMainWindow(IntPtr hwnd)
    {
        foreach (Window w in Application.Current.Windows)
            if (w is UI.MainWindow && new System.Windows.Interop.WindowInteropHelper(w).Handle == hwnd) return true;
        return false;
    }

    /// <summary>A friendly name for a program: its description ("Google Chrome"), else its file name.</summary>
    public static string? AppName(string? exe)
    {
        if (string.IsNullOrEmpty(exe)) return null;
        try
        {
            var v = FileVersionInfo.GetVersionInfo(exe);
            var n = !string.IsNullOrWhiteSpace(v.FileDescription) ? v.FileDescription : v.ProductName;
            if (!string.IsNullOrWhiteSpace(n) && n.Length < 40) return n.Trim();
        }
        catch { }
        return Path.GetFileNameWithoutExtension(exe);
    }

    private static bool IsFullscreen(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero || hwnd == Win32.GetShellWindow() || hwnd == Win32.GetDesktopWindow()) return false;
        string cls = Win32.ClassName(hwnd);
        if (cls is "Progman" or "WorkerW" or "Shell_TrayWnd") return false;
        if (!Win32.GetWindowRect(hwnd, out var r)) return false;
        var screen = System.Windows.Forms.Screen.FromHandle(hwnd).Bounds;
        return r.Left <= screen.Left && r.Top <= screen.Top && r.Right >= screen.Right && r.Bottom >= screen.Bottom;
    }

    public void Refresh(bool force = false)
    {
        var map = new Dictionary<string, List<IntPtr>>(StringComparer.OrdinalIgnoreCase);
        try
        {
            foreach (var h in Win32.AppWindows())
            {
                Win32.GetWindowThreadProcessId(h, out uint pid);
                if (pid == (uint)Environment.ProcessId) continue;
                var exe = Win32.ProcessPath(pid)?.ToLowerInvariant();
                if (exe == null || exe == Self || Ignored.Contains(Path.GetFileName(exe))) continue;
                if (!map.TryGetValue(exe, out var list)) map[exe] = list = new List<IntPtr>();
                list.Add(h);
            }
        }
        catch (Exception ex) { Log.Write("Windows list: " + ex.Message); }
        string key = string.Join("|", map.Keys.OrderBy(k => k));
        Running = map;
        if (force || key != _runningKey)
        {
            if (force) Log.Write($"Open apps seen by the Dock: {map.Count}");
            _runningKey = key;
            RunningChanged?.Invoke();
        }
    }

    /// <summary>Brings a program's windows to the front (restoring minimized ones).</summary>
    public static void Activate(List<IntPtr> windows)
    {
        if (windows.Count == 0) return;
        var top = windows[0];
        if (Win32.IsIconic(top)) Win32.ShowWindow(top, Win32.SW_RESTORE);
        Win32.SetForegroundWindow(top);
    }

    public static void CloseAll(List<IntPtr> windows)
    {
        foreach (var h in windows) Win32.PostMessage(h, Win32.WM_CLOSE, IntPtr.Zero, IntPtr.Zero);
    }

    public static void Launch(string path, string? args = null)
    {
        try { Process.Start(new ProcessStartInfo(path) { UseShellExecute = true, Arguments = args ?? "" }); }
        catch (Exception ex) { Log.Write("Launch " + path + ": " + ex.Message); }
    }

    // ---------------- Dock apps ----------------

    private static readonly Dictionary<string, string?> Targets = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>The .exe a shortcut points to (lower-case), or null for Store apps and the like.</summary>
    public static string? TargetOf(string path)
    {
        if (!path.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase)) return path.ToLowerInvariant();
        if (Targets.TryGetValue(path, out var t)) return t;
        try
        {
            var shellType = Type.GetTypeFromProgID("WScript.Shell")!;
            dynamic shell = Activator.CreateInstance(shellType)!;
            dynamic sc = shell.CreateShortcut(path);
            string target = sc.TargetPath;
            t = string.IsNullOrWhiteSpace(target) ? null : Environment.ExpandEnvironmentVariables(target).ToLowerInvariant();
        }
        catch { t = null; }
        Targets[path] = t;
        return t;
    }

    public static string TaskbarPinsFolder => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        @"Microsoft\Internet Explorer\Quick Launch\User Pinned\TaskBar");

    public List<string> DockApps()
    {
        // first use, or every saved app is gone: start from the Windows taskbar pins, else from common apps
        if (Settings.DockApps == null || (Settings.DockApps.Count > 0 && !Settings.DockApps.Any(File.Exists)))
        {
            var list = new List<string>();
            try
            {
                if (Directory.Exists(TaskbarPinsFolder))
                    list.AddRange(Directory.GetFiles(TaskbarPinsFolder, "*.lnk").OrderBy(f => f));
            }
            catch (Exception ex) { Log.Write("Taskbar pins: " + ex.Message); }
            if (list.Count == 0) list.AddRange(DefaultApps());
            Settings.DockApps = list;
            Settings.Save();
            Log.Write($"Dock apps initialised: {list.Count} ({string.Join(", ", list.Select(Path.GetFileNameWithoutExtension))})");
        }
        return Settings.DockApps.Where(File.Exists).ToList();
    }

    /// <summary>Apps found on most PCs, used when Windows has no taskbar pins to copy.</summary>
    private static IEnumerable<string> DefaultApps()
    {
        string win = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        string common = Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms);
        string user = Environment.GetFolderPath(Environment.SpecialFolder.Programs);
        var candidates = new[]
        {
            Path.Combine(win, "explorer.exe"),
            Path.Combine(common, "Microsoft Edge.lnk"),
            Path.Combine(common, "Google Chrome.lnk"),
            Path.Combine(user, "Google Chrome.lnk"),
            Path.Combine(common, "Firefox.lnk"),
            Path.Combine(user, "Discord Inc", "Discord.lnk"),
            Path.Combine(common, "Steam", "Steam.lnk"),
            Path.Combine(win, "System32", "notepad.exe"),
        };
        return candidates.Where(File.Exists);
    }

    public void Pin(string path)
    {
        var apps = DockApps();
        if (!apps.Any(a => string.Equals(TargetOf(a), TargetOf(path), StringComparison.OrdinalIgnoreCase)))
        {
            Settings.DockApps!.Add(path);
            Settings.Save();
        }
        Dock?.Rebuild();
    }

    public void Unpin(string path)
    {
        Settings.DockApps?.RemoveAll(a => string.Equals(a, path, StringComparison.OrdinalIgnoreCase));
        Settings.Save();
        Dock?.Rebuild();
    }

    public void MovePin(string path, int delta)
    {
        var list = Settings.DockApps;
        if (list == null) return;
        int i = list.FindIndex(a => string.Equals(a, path, StringComparison.OrdinalIgnoreCase));
        int j = i + delta;
        if (i < 0 || j < 0 || j >= list.Count) return;
        (list[i], list[j]) = (list[j], list[i]);
        Settings.Save();
        Dock?.Rebuild();
    }
}
