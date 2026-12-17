namespace PurpleOS.Shell;

/// <summary>Hides the Windows taskbar while the PurpleOS Dock replaces it, and always puts it back.</summary>
public static class Taskbar
{
    private static bool _hidden;

    private static IEnumerable<IntPtr> Bars()
    {
        var main = Win32.FindWindow("Shell_TrayWnd", null);
        if (main != IntPtr.Zero) yield return main;
        IntPtr h = IntPtr.Zero;
        while ((h = Win32.FindWindowEx(IntPtr.Zero, h, "Shell_SecondaryTrayWnd", null)) != IntPtr.Zero) yield return h;
    }

    private static int GetState()
    {
        var d = new Win32.APPBARDATA { cbSize = System.Runtime.InteropServices.Marshal.SizeOf<Win32.APPBARDATA>(), hWnd = Win32.FindWindow("Shell_TrayWnd", null) };
        return (int)Win32.SHAppBarMessage(Win32.ABM_GETSTATE, ref d);
    }

    private static void SetState(int state)
    {
        var d = new Win32.APPBARDATA
        {
            cbSize = System.Runtime.InteropServices.Marshal.SizeOf<Win32.APPBARDATA>(),
            hWnd = Win32.FindWindow("Shell_TrayWnd", null), lParam = (IntPtr)state,
        };
        Win32.SHAppBarMessage(Win32.ABM_SETSTATE, ref d);
    }

    /// <summary>Auto-hide (frees the space) + hidden. Called again regularly: Windows sometimes shows it back.</summary>
    public static void Hide(AppSettings s)
    {
        try
        {
            if (!_hidden)
            {
                if (s.TaskbarPrevState < 0)
                {
                    s.TaskbarPrevState = GetState();
                    s.Save();
                }
                SetState(Win32.ABS_AUTOHIDE | Win32.ABS_ALWAYSONTOP);
                _hidden = true;
            }
            foreach (var b in Bars())
                if (Win32.IsWindowVisible(b)) Win32.ShowWindow(b, Win32.SW_HIDE);
        }
        catch (Exception ex) { Log.Write("Hide taskbar: " + ex.Message); }
    }

    /// <summary>Shows the taskbar and restores its auto-hide setting. Safe to call any time.</summary>
    public static void Restore(AppSettings? s)
    {
        try
        {
            foreach (var b in Bars()) Win32.ShowWindow(b, Win32.SW_SHOWNA);
            if (s != null && s.TaskbarPrevState >= 0)
            {
                SetState(s.TaskbarPrevState);
                s.TaskbarPrevState = -1;
                s.Save();
            }
            _hidden = false;
        }
        catch (Exception ex) { Log.Write("Restore taskbar: " + ex.Message); }
    }
}

/// <summary>Reserves a strip of the screen (like the taskbar does) so maximized windows stay clear of it.</summary>
public sealed class AppBar : IDisposable
{
    private readonly IntPtr _hwnd;
    private bool _registered;

    public AppBar(IntPtr hwnd) => _hwnd = hwnd;

    private Win32.APPBARDATA Data() => new() { cbSize = System.Runtime.InteropServices.Marshal.SizeOf<Win32.APPBARDATA>(), hWnd = _hwnd };

    /// <summary>edge: ABE_TOP or ABE_BOTTOM. thickness in physical pixels, on the primary screen.</summary>
    public void Reserve(int edge, int thickness)
    {
        try
        {
            var d = Data();
            if (!_registered)
            {
                Win32.SHAppBarMessage(Win32.ABM_NEW, ref d);
                _registered = true;
            }
            var screen = System.Windows.Forms.Screen.PrimaryScreen!.Bounds;
            d = Data();
            d.uEdge = edge;
            d.rc = new Win32.RECT { Left = screen.Left, Right = screen.Right, Top = screen.Top, Bottom = screen.Bottom };
            if (edge == Win32.ABE_TOP) d.rc.Bottom = screen.Top + thickness;
            else d.rc.Top = screen.Bottom - thickness;
            Win32.SHAppBarMessage(Win32.ABM_QUERYPOS, ref d);
            if (edge == Win32.ABE_TOP) d.rc.Bottom = d.rc.Top + thickness;
            else d.rc.Top = d.rc.Bottom - thickness;
            Win32.SHAppBarMessage(Win32.ABM_SETPOS, ref d);
        }
        catch (Exception ex) { Log.Write("AppBar: " + ex.Message); }
    }

    public void Dispose()
    {
        if (!_registered) return;
        _registered = false;
        try { var d = Data(); Win32.SHAppBarMessage(Win32.ABM_REMOVE, ref d); } catch { }
    }
}
