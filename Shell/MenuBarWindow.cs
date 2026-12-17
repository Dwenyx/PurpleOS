using System.Globalization;
using System.Net.NetworkInformation;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Path = System.Windows.Shapes.Path;
using System.Windows.Threading;
using PurpleOS.UI;

namespace PurpleOS.Shell;

/// <summary>
/// A thin glass bar at the top of the screen: two floating pills. Left: the PurpleOS logo, the name of
/// the app in front, and shortcuts. Right: battery, network, sound, the Control Center and the clock.
/// </summary>
public sealed class MenuBarWindow : Window
{
    public const double BarHeight = 38;

    private static readonly CultureInfo Fr = new("fr-FR");
    private readonly ShellService _svc;
    private readonly Grid _root = new();
    private readonly TranslateTransform _slide = new();
    private readonly TextBlock _app = new() { FontWeight = FontWeights.Bold, FontSize = 13.5, VerticalAlignment = VerticalAlignment.Center };
    private readonly TextBlock _clock = new() { FontSize = 13.5, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center };
    private readonly TextBlock _battery = new() { FontSize = 12.5, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 5, 0) };
    private readonly Path _batteryIcon = new();
    private readonly Path _wifi = new();
    private readonly Path _sound = new();
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(2) };
    private AppBar? _bar;
    private ControlCenter? _cc;
    private bool _hidden, _closing;

    public MenuBarWindow(ShellService svc)
    {
        _svc = svc;
        Title = "PurpleOS Barre";
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ShowInTaskbar = false;
        Topmost = true;
        ShowActivated = false;
        ResizeMode = ResizeMode.NoResize;
        Left = -10000; Top = -10000; Width = 800; Height = BarHeight;
        FontFamily = Ui.Font("UiFont");
        _root.RenderTransform = _slide;
        Content = _root;
        Build();

        SourceInitialized += (_, _) =>
        {
            Glass.MakeToolWindow(this, noActivate: true);
            _bar = new AppBar(new WindowInteropHelper(this).Handle);
            Place();
        };
        Loaded += (_, _) =>
        {
            Update();
            if (Ui.AnimationsEnabled) Ui.Animate(_slide, TranslateTransform.YProperty, 0, 520, Ui.Back, 60, -BarHeight - 10);
        };
        _timer.Tick += (_, _) => Update();
        _timer.Start();
        svc.ForegroundChanged += OnForeground;
        Theme.Changed += OnTheme;
        Microsoft.Win32.SystemEvents.DisplaySettingsChanged += OnDisplay;
        Closed += (_, _) =>
        {
            _timer.Stop();
            svc.ForegroundChanged -= OnForeground;
            Theme.Changed -= OnTheme;
            Microsoft.Win32.SystemEvents.DisplaySettingsChanged -= OnDisplay;
            _bar?.Dispose();
            _cc?.Close();
        };
    }

    private void OnForeground() => Dispatcher.BeginInvoke(() =>
    {
        if (_app.Text == _svc.ForegroundApp) return;
        _app.Text = _svc.ForegroundApp;
        if (Ui.AnimationsEnabled) Ui.Animate(_app, OpacityProperty, 1, 260, Ui.Out, 0, 0.2);
    });

    private void OnTheme() => Dispatcher.BeginInvoke(() =>
    {
        _root.Children.Clear();
        foreach (var e in new FrameworkElement[] { _app, _clock, _battery, _batteryIcon, _wifi, _sound }) Detach(e);
        Build();
        Update();
    });

    private static void Detach(FrameworkElement e)
    {
        if (e.Parent is Panel p) p.Children.Remove(e);
        else if (e.Parent is Decorator d) d.Child = null;
    }
    private void OnDisplay(object? s, EventArgs e) => Dispatcher.BeginInvoke(Place);

    private void Place()
    {
        double dpi = Glass.Dpi(this);
        var screen = System.Windows.Forms.Screen.PrimaryScreen!.Bounds;
        int h = (int)Math.Ceiling(BarHeight * dpi);
        Width = screen.Width / dpi; Height = BarHeight;
        Glass.Place(this, screen.Left, screen.Top, screen.Width, h);
        _bar?.Reserve(Win32.ABE_TOP, h);
    }

    public void SetHidden(bool hidden)
    {
        if (hidden == _hidden) return;
        _hidden = hidden;
        if (hidden) Ui.Animate(_slide, TranslateTransform.YProperty, -BarHeight - 10, 260, Ui.Out, 0, null, () => { if (_hidden) Visibility = Visibility.Hidden; });
        else { Visibility = Visibility.Visible; Ui.Animate(_slide, TranslateTransform.YProperty, 0, 420, Ui.Back); }
    }

    public void CloseBar()
    {
        if (_closing) return;
        _closing = true;
        _bar?.Dispose();
        _cc?.Close();
        if (!Ui.AnimationsEnabled || !IsLoaded) { Close(); return; }
        Ui.Animate(_slide, TranslateTransform.YProperty, -BarHeight - 10, 300, Ui.Out, 0, null, Close);
    }

    // ---------------- Layout ----------------

    private void Build()
    {
        var text = Glass.Text;
        _app.Foreground = text; _clock.Foreground = text; _battery.Foreground = text;
        foreach (var p in new[] { _batteryIcon, _wifi, _sound })
        {
            p.Stroke = text; p.StrokeThickness = 1.7; p.Stretch = Stretch.Uniform; p.Width = 17; p.Height = 15;
            p.StrokeLineJoin = PenLineJoin.Round; p.StrokeStartLineCap = p.StrokeEndLineCap = PenLineCap.Round;
            p.VerticalAlignment = VerticalAlignment.Center;
        }

        // ---- left pill ----
        var left = new StackPanel { Orientation = Orientation.Horizontal };
        var logo = new Image { Source = new BitmapImage(new Uri("pack://application:,,,/Assets/logo-1024.png")), Width = 20, Height = 20 };
        RenderOptions.SetBitmapScalingMode(logo, BitmapScalingMode.HighQuality);
        left.Children.Add(Hit(logo, () => ((App)Application.Current).ShowMain(), "PurpleOS"));
        _app.Margin = new Thickness(4, 0, 6, 0);
        left.Children.Add(_app);
        left.Children.Add(Link("Fichiers", () => ShellService.Launch("explorer.exe")));
        left.Children.Add(Link("Paramètres", () => ShellService.Launch("ms-settings:")));
        left.Children.Add(Link("Store", () => ((App)Application.Current).ShowMain(7)));
        var leftPill = Glass.Panel(left, 15, new Thickness(8, 3, 8, 3));
        leftPill.HorizontalAlignment = HorizontalAlignment.Left;
        leftPill.Margin = new Thickness(8, 5, 0, 3);

        // ---- right pill ----
        var right = new StackPanel { Orientation = Orientation.Horizontal };
        var bat = new StackPanel { Orientation = Orientation.Horizontal };
        bat.Children.Add(_battery);
        bat.Children.Add(_batteryIcon);
        _batteryIcon.Width = 24;
        right.Children.Add(Hit(bat, () => ShellService.Launch("ms-settings:batterysaver"), null));
        right.Children.Add(Hit(_wifi, () => ShellService.Launch("ms-availablenetworks:"), null));
        right.Children.Add(Hit(_sound, () => ToggleControlCenter(), null));
        // Control Center glyph: two toggles
        var ccGlyph = new Path
        {
            Data = Geometry.Parse("M7,4 L17,4 A3,3 0 0 1 17,10 L7,10 A3,3 0 0 1 7,4 Z M7,14 L17,14 A3,3 0 0 1 17,20 L7,20 A3,3 0 0 1 7,14 Z M8,7 L8.1,7 M16,17 L16.1,17"),
            Stroke = text, StrokeThickness = 1.7, Stretch = Stretch.Uniform, Width = 16, Height = 15,
            StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, VerticalAlignment = VerticalAlignment.Center,
        };
        right.Children.Add(Hit(ccGlyph, () => ToggleControlCenter(), null));
        // Win+N: notifications and calendar
        right.Children.Add(Hit(_clock, () => Win32.PressCombo((byte)Win32.VK_LWIN, (byte)'N'), null));
        var rightPill = Glass.Panel(right, 15, new Thickness(6, 3, 8, 3));
        rightPill.HorizontalAlignment = HorizontalAlignment.Right;
        rightPill.Margin = new Thickness(0, 5, 8, 3);

        _root.Children.Add(leftPill);
        _root.Children.Add(rightPill);
        _app.Text = _svc.ForegroundApp;
    }

    private static FrameworkElement Link(string text, Action click)
    {
        var t = new TextBlock { Text = text, FontSize = 13.5, Foreground = Glass.Text, VerticalAlignment = VerticalAlignment.Center };
        return Hit(t, click, null);
    }

    /// <summary>A small hover capsule around an item, like the menu bar items on a Mac.</summary>
    private static FrameworkElement Hit(FrameworkElement content, Action click, string? tip)
    {
        var b = new Border
        {
            Child = content, Padding = new Thickness(7, 3, 7, 3), CornerRadius = new CornerRadius(9),
            Background = Brushes.Transparent, Cursor = Cursors.Hand, VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(1, 0, 1, 0), ToolTip = tip,
        };
        var hover = new SolidColorBrush(Color.FromArgb(Theme.Dark ? (byte)0x2A : (byte)0x1C, Theme.Dark ? (byte)255 : (byte)0, Theme.Dark ? (byte)255 : (byte)0, Theme.Dark ? (byte)255 : (byte)0));
        b.MouseEnter += (_, _) => b.Background = hover;
        b.MouseLeave += (_, _) => b.Background = Brushes.Transparent;
        b.MouseLeftButtonUp += (_, e) => { e.Handled = true; click(); };
        return b;
    }

    // ---------------- Status ----------------

    private void Update()
    {
        var now = DateTime.Now;
        string day = now.ToString("ddd d MMM", Fr).Replace(".", "");
        _clock.Text = char.ToUpper(day[0]) + day[1..] + "   " + now.ToString("HH:mm", Fr);

        try
        {
            var ps = System.Windows.Forms.SystemInformation.PowerStatus;
            bool hasBattery = ps.BatteryChargeStatus != System.Windows.Forms.BatteryChargeStatus.NoSystemBattery
                              && ps.BatteryChargeStatus != System.Windows.Forms.BatteryChargeStatus.Unknown;
            var batteryHost = (FrameworkElement)((FrameworkElement)_batteryIcon.Parent).Parent;
            batteryHost.Visibility = hasBattery ? Visibility.Visible : Visibility.Collapsed;
            if (hasBattery)
            {
                double pct = Math.Clamp(ps.BatteryLifePercent, 0, 1);
                _battery.Text = Math.Round(pct * 100) + " %";
                double fill = 2 + 16 * pct;
                string bolt = ps.PowerLineStatus == System.Windows.Forms.PowerLineStatus.Online ? " M11,8.5 L9.5,12 L12.5,12 L11,15.5" : "";
                _batteryIcon.Data = Geometry.Parse(FormattableString.Invariant(
                    $"M2,7 L20,7 A1.5,1.5 0 0 1 21.5,8.5 L21.5,15.5 A1.5,1.5 0 0 1 20,17 L2,17 A1.5,1.5 0 0 1 0.5,15.5 L0.5,8.5 A1.5,1.5 0 0 1 2,7 Z M23.5,10.5 L23.5,13.5 M3,9.5 L{fill:0.0},9.5 L{fill:0.0},14.5 L3,14.5 Z{bolt}"));
            }
        }
        catch { }

        bool online = false, wifi = false;
        try
        {
            foreach (var n in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (n.OperationalStatus != OperationalStatus.Up || n.NetworkInterfaceType is NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel) continue;
                if (n.Description.Contains("Virtual", StringComparison.OrdinalIgnoreCase) || n.Description.Contains("Hyper-V", StringComparison.OrdinalIgnoreCase)) continue;
                online = true;
                if (n.NetworkInterfaceType == NetworkInterfaceType.Wireless80211) wifi = true;
            }
        }
        catch { }
        _wifi.Data = Geometry.Parse(wifi || !online
            ? "M2,9 A15,15 0 0 1 22,9 M5.5,12.5 A10,10 0 0 1 18.5,12.5 M9,16 A5,5 0 0 1 15,16 M12,19.5 L12.1,19.5"
            : "M3,6 L21,6 L21,16 L3,16 Z M8,20 L16,20 M12,16 L12,20");
        _wifi.Opacity = online ? 1 : 0.4;

        float vol = -1;
        try { vol = Volume.Get(); } catch { }
        _sound.Data = Geometry.Parse(vol <= 0.001
            ? "M3,9 L7,9 L12,5 L12,19 L7,15 L3,15 Z M16,9 L21,15 M21,9 L16,15"
            : vol < 0.5
                ? "M3,9 L7,9 L12,5 L12,19 L7,15 L3,15 Z M15.5,9.5 A3.5,3.5 0 0 1 15.5,14.5"
                : "M3,9 L7,9 L12,5 L12,19 L7,15 L3,15 Z M15.5,9.5 A3.5,3.5 0 0 1 15.5,14.5 M18,7 A7,7 0 0 1 18,17");
    }

    // ---------------- Control Center ----------------

    private DateTime _ccClosedAt;

    public void ToggleControlCenter()
    {
        if (_cc != null) { _cc.Dismiss(); return; }
        if ((DateTime.Now - _ccClosedAt).TotalMilliseconds < 250) return; // the click that closed it
        _cc = new ControlCenter(_svc);
        _cc.Closed += (_, _) => { _cc = null; _ccClosedAt = DateTime.Now; Update(); };
        _cc.Show();
        _cc.Activate();
    }
}
