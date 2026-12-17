using System.Runtime.InteropServices;
using System.Text;

namespace PurpleOS;

/// <summary>Win32 calls used to make changes show up right away.</summary>
public static class Native
{
    public static int Build => Environment.OSVersion.Version.Build;
    public static bool IsWindows11 => Build >= 22000;
    /// <summary>System backdrop (Mica / Acrylic) for any window: Windows 11 22H2+.</summary>
    public static bool SupportsBackdrop => Build >= 22621;

    // ---------------- Broadcast ----------------

    /// <summary>Tells Explorer and every app that a setting changed (theme, taskbar, environment…).</summary>
    public static void Broadcast(string area)
    {
        // a busy app can make this wait up to a second: never on the UI thread
        ThreadPool.QueueUserWorkItem(_ =>
        {
            try { SendMessageTimeout((IntPtr)0xFFFF, 0x001A, IntPtr.Zero, area, 0x0002, 1000, out IntPtr _); }
            catch (Exception ex) { Log.Write("Broadcast: " + ex.Message); }
        });
    }

    public static void BroadcastAll()
    {
        Broadcast("ImmersiveColorSet");
        Broadcast("TraySettings");
        Broadcast("WindowsThemeElement");
        Broadcast("Policy");
        Broadcast("intl");
    }

    // ---------------- Wallpaper ----------------

    public static string GetWallpaper()
    {
        var sb = new StringBuilder(520);
        try { SystemParametersInfo(0x0073 /*SPI_GETDESKWALLPAPER*/, sb.Capacity, sb, 0); } catch { }
        return sb.ToString();
    }

    public static void SetWallpaper(string path)
    {
        // SPIF_UPDATEINIFILE | SPIF_SENDCHANGE
        if (!SystemParametersInfo(0x0014 /*SPI_SETDESKWALLPAPER*/, 0, path, 0x01 | 0x02))
            throw new IOException("Windows a refusé le fond d'écran.");
    }

    // ---------------- Menus & mouse ----------------

    public static void SetMenuShowDelay(int ms)
    {
        try { SystemParametersInfo(0x006B /*SPI_SETMENUSHOWDELAY*/, ms, IntPtr.Zero, 0x01 | 0x02); } catch { }
    }

    /// <summary>Re-reads "Control Panel\Mouse" and applies it live (mouse acceleration).</summary>
    public static void ApplyMouseFromRegistry()
    {
        try
        {
            int speed = Reg.GetInt(@"Control Panel\Mouse", "MouseSpeed", 1);
            int t1 = Reg.GetInt(@"Control Panel\Mouse", "MouseThreshold1", 6);
            int t2 = Reg.GetInt(@"Control Panel\Mouse", "MouseThreshold2", 10);
            var arr = new[] { t1, t2, speed };
            SystemParametersInfo(0x0004 /*SPI_SETMOUSE*/, 0, arr, 0x01 | 0x02);
        }
        catch (Exception ex) { Log.Write("Mouse: " + ex.Message); }
    }

    // ---------------- Explorer ----------------

    /// <summary>Restarts the Windows shell (taskbar, desktop): some settings only apply after it.</summary>
    public static async Task RestartExplorerAsync()
    {
        await Task.Run(() =>
        {
            foreach (var p in Process.GetProcessesByName("explorer"))
            {
                try { p.Kill(); p.WaitForExit(4000); } catch { }
            }
            Thread.Sleep(1500);
            // Windows usually brings the shell back by itself; start it if it did not
            if (Process.GetProcessesByName("explorer").Length == 0)
                Process.Start(new ProcessStartInfo("explorer.exe") { UseShellExecute = true });
        });
    }

    // ---------------- Recycle bin ----------------

    [StructLayout(LayoutKind.Sequential, Pack = 4)]
    private struct SHQUERYRBINFO { public int cbSize; public long i64Size; public long i64NumItems; }

    public static (long bytes, long items) RecycleBinSize()
    {
        var info = new SHQUERYRBINFO { cbSize = Marshal.SizeOf<SHQUERYRBINFO>() };
        try { SHQueryRecycleBin(null, ref info); } catch { }
        return (info.i64Size, info.i64NumItems);
    }

    public static void EmptyRecycleBin()
    {
        // SHERB_NOCONFIRMATION | SHERB_NOPROGRESSUI | SHERB_NOSOUND (PurpleOS asks itself)
        SHEmptyRecycleBin(IntPtr.Zero, null, 0x1 | 0x2 | 0x4);
    }

    // ---------------- Window frame ----------------

    public static void SetDarkFrame(IntPtr hwnd, bool dark)
    {
        int v = dark ? 1 : 0;
        DwmSetWindowAttribute(hwnd, 20 /*DWMWA_USE_IMMERSIVE_DARK_MODE*/, ref v, sizeof(int));
    }

    public static void SetRoundCorners(IntPtr hwnd)
    {
        int round = 2;
        DwmSetWindowAttribute(hwnd, 33 /*DWMWA_WINDOW_CORNER_PREFERENCE*/, ref round, sizeof(int));
    }

    /// <summary>1 none, 2 Mica, 3 Acrylic, 4 Mica Alt.</summary>
    public static bool SetBackdrop(IntPtr hwnd, int type)
    {
        if (!SupportsBackdrop) return false;
        var margins = new MARGINS { Left = -1, Right = -1, Top = -1, Bottom = -1 };
        DwmExtendFrameIntoClientArea(hwnd, ref margins);
        return DwmSetWindowAttribute(hwnd, 38 /*DWMWA_SYSTEMBACKDROP_TYPE*/, ref type, sizeof(int)) == 0;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MARGINS { public int Left, Right, Top, Bottom; }

    [DllImport("dwmapi.dll")] private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);
    [DllImport("dwmapi.dll")] private static extern int DwmExtendFrameIntoClientArea(IntPtr hwnd, ref MARGINS margins);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr SendMessageTimeout(IntPtr hWnd, int msg, IntPtr wParam, string lParam, int flags, int timeout, out IntPtr result);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool SystemParametersInfo(int action, int param, string vparam, int winIni);
    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool SystemParametersInfo(int action, int param, StringBuilder vparam, int winIni);
    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool SystemParametersInfo(int action, int param, IntPtr vparam, int winIni);
    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool SystemParametersInfo(int action, int param, int[] vparam, int winIni);

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern int SHQueryRecycleBin(string? rootPath, ref SHQUERYRBINFO info);
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern int SHEmptyRecycleBin(IntPtr hwnd, string? rootPath, int flags);
}
