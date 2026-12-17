using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using PurpleOS.UI;

namespace PurpleOS.Shell;

/// <summary>Liquid Glass surfaces shared by the Dock, the menu bar and the Control Center.</summary>
public static class Glass
{
    public static Brush Fill(double strength = 1)
    {
        var b = Theme.Dark
            ? new LinearGradientBrush(Color.FromArgb((byte)(0x70 * strength), 0x3A, 0x34, 0x48), Color.FromArgb((byte)(0x88 * strength), 0x16, 0x14, 0x1C), 90)
            : new LinearGradientBrush(Color.FromArgb((byte)(0x9A * strength), 0xFF, 0xFF, 0xFF), Color.FromArgb((byte)(0x70 * strength), 0xF2, 0xF0, 0xF8), 90);
        b.Freeze();
        return b;
    }

    public static Brush Edge()
    {
        var b = new LinearGradientBrush(Color.FromArgb(Theme.Dark ? (byte)0x70 : (byte)0xE0, 255, 255, 255), Color.FromArgb(0x12, 255, 255, 255), 90);
        b.Freeze();
        return b;
    }

    public static Brush Text => Theme.Dark ? Brushes.White : new SolidColorBrush(Color.FromRgb(0x1C, 0x1C, 0x1E));
    public static Brush SubText => Theme.Dark ? new SolidColorBrush(Color.FromArgb(0xB0, 255, 255, 255)) : new SolidColorBrush(Color.FromArgb(0x99, 0x3C, 0x3C, 0x43));

    /// <summary>A glass panel: tinted fill, light from the top, bright rim. No blur effect: it stays light on the GPU.</summary>
    public static Border Panel(UIElement child, double radius, Thickness padding, double strength = 1)
    {
        var g = new Grid();
        g.Children.Add(new Border
        {
            CornerRadius = new CornerRadius(radius),
            Background = new LinearGradientBrush(Color.FromArgb(0x26, 255, 255, 255), Color.FromArgb(0, 255, 255, 255), 90),
            IsHitTestVisible = false,
        });
        g.Children.Add(new Border { Padding = padding, Child = child });
        return new Border
        {
            CornerRadius = new CornerRadius(radius),
            Background = Fill(strength),
            BorderBrush = Edge(),
            BorderThickness = new Thickness(1),
            Child = g,
        };
    }

    /// <summary>Tool window: not in Alt+Tab or the taskbar.</summary>
    public static void MakeToolWindow(Window w, bool noActivate = false)
    {
        var h = new WindowInteropHelper(w).Handle;
        int ex = Win32.GetWindowLong(h, Win32.GWL_EXSTYLE);
        ex |= Win32.WS_EX_TOOLWINDOW;
        ex &= ~Win32.WS_EX_APPWINDOW;
        if (noActivate) ex |= Win32.WS_EX_NOACTIVATE;
        Win32.SetWindowLong(h, Win32.GWL_EXSTYLE, ex);
    }

    /// <summary>Places a window in physical pixels (exact, whatever the display scaling).</summary>
    public static void Place(Window w, int x, int y, int width, int height)
    {
        var h = new WindowInteropHelper(w).Handle;
        // HWND_TOPMOST, SWP_NOACTIVATE
        Win32.SetWindowPos(h, new IntPtr(-1), x, y, width, height, 0x0010);
    }

    public static double Dpi(Visual v)
    {
        try { return VisualTreeHelper.GetDpi(v).DpiScaleX; } catch { return 1; }
    }
}
