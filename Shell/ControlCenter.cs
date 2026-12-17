using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using Path = System.Windows.Shapes.Path;
using PurpleOS.UI;

namespace PurpleOS.Shell;

/// <summary>
/// The Control Center: glass tiles under the menu bar (network, media, dark mode, brightness, sound,
/// quick apps). It closes as soon as you click elsewhere.
/// </summary>
public sealed class ControlCenter : Window
{
    private const double W = 340;
    private readonly ShellService _svc;
    private readonly ScaleTransform _scale = new(1, 1);
    private readonly Grid _content = new();
    private bool _closing;

    public ControlCenter(ShellService svc)
    {
        _svc = svc;
        Title = "Centre de contrôle";
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ShowInTaskbar = false;
        Topmost = true;
        ResizeMode = ResizeMode.NoResize;
        SizeToContent = SizeToContent.Height;
        Width = W + 24;
        FontFamily = Ui.Font("UiFont");

        var stack = new StackPanel { Margin = new Thickness(12) };
        stack.Children.Add(TopRow());
        stack.Children.Add(Sliders());
        stack.Children.Add(Shortcuts());
        _content.Children.Add(stack);
        _content.RenderTransformOrigin = new Point(1, 0);
        _content.RenderTransform = _scale;
        Content = _content;

        SourceInitialized += (_, _) =>
        {
            Glass.MakeToolWindow(this);
            var screen = System.Windows.Forms.Screen.PrimaryScreen!.Bounds;
            double dpi = Glass.Dpi(this);
            Left = (screen.Right / dpi) - Width - 4;
            Top = screen.Top / dpi + MenuBarWindow.BarHeight + 2;
        };
        Loaded += (_, _) =>
        {
            if (!Ui.AnimationsEnabled) return;
            _content.Opacity = 0;
            Ui.Animate(_content, OpacityProperty, 1, 180);
            Ui.Animate(_scale, ScaleTransform.ScaleXProperty, 1, 420, Ui.Back, 0, 0.9);
            Ui.Animate(_scale, ScaleTransform.ScaleYProperty, 1, 420, Ui.Back, 0, 0.9);
        };
        Deactivated += (_, _) => Dismiss();
        // Windows may refuse to give it the focus: then close when another window comes to the front
        void OnFg()
        {
            var me = new WindowInteropHelper(this).Handle;
            if (_svc.Foreground != me && _svc.Foreground != IntPtr.Zero) Dispatcher.BeginInvoke(Dismiss);
        }
        Loaded += (_, _) => Ui.After(300, () => _svc.ForegroundChanged += OnFg);
        Closed += (_, _) => _svc.ForegroundChanged -= OnFg;
        KeyDown += (_, e) => { if (e.Key == Key.Escape) Dismiss(); };
    }

    public void Dismiss()
    {
        if (_closing) return;
        _closing = true;
        if (!Ui.AnimationsEnabled) { Close(); return; }
        Ui.Animate(_scale, ScaleTransform.ScaleXProperty, 0.94, 160);
        Ui.Animate(_scale, ScaleTransform.ScaleYProperty, 0.94, 160);
        Ui.Animate(_content, OpacityProperty, 0, 160, Ui.Out, 0, null, Close);
    }

    private void Run(Action a, bool close = true)
    {
        try { a(); } catch (Exception ex) { Log.Write("Control Center: " + ex.Message); }
        if (close) Dismiss();
    }

    // ---------------- Pieces ----------------

    private static Border Tile(UIElement child, double height, Thickness? margin = null)
    {
        var b = Glass.Panel(child, 22, new Thickness(12), 1.15);
        b.Height = height;
        b.Margin = margin ?? new Thickness(0, 0, 0, 10);
        return b;
    }

    private static FrameworkElement Glyph(string data, double size, Brush stroke) => new Path
    {
        Data = Geometry.Parse(data), Stroke = stroke, StrokeThickness = 1.8, Stretch = Stretch.Uniform, Width = size, Height = size,
        StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round,
        HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
    };

    /// <summary>A round glass button (accent-colored when on), with a label next to or under it.</summary>
    private FrameworkElement Round(string glyph, bool on, Action click, double size = 38)
    {
        var circle = new Border
        {
            Width = size, Height = size, CornerRadius = new CornerRadius(size / 2),
            Background = on ? new SolidColorBrush(Theme.Accent) : new SolidColorBrush(Color.FromArgb(Theme.Dark ? (byte)0x33 : (byte)0x22, 0x80, 0x80, 0x80)),
            Child = Glyph(glyph, size * 0.45, on ? Brushes.White : Glass.Text),
            Cursor = Cursors.Hand,
        };
        Ui.Pressable(circle, () => Run(click));
        return circle;
    }

    private FrameworkElement TopRow()
    {
        var g = new Grid();
        g.ColumnDefinitions.Add(new ColumnDefinition());
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10) });
        g.ColumnDefinitions.Add(new ColumnDefinition());

        // network + bluetooth
        var net = new StackPanel();
        net.Children.Add(Labeled(Round("M2,9 A15,15 0 0 1 22,9 M5.5,12.5 A10,10 0 0 1 18.5,12.5 M9,16 A5,5 0 0 1 15,16 M12,19.5 L12.1,19.5", true,
            () => ShellService.Launch("ms-availablenetworks:")), "Wi-Fi", "Réseaux"));
        net.Children.Add(new Border { Height = 10 });
        net.Children.Add(Labeled(Round("M7,7 L17,17 L12,21 L12,3 L17,7 L7,17", false,
            () => ShellService.Launch("ms-settings:bluetooth")), "Bluetooth", "Appareils"));
        g.Children.Add(Tile(net, 128));

        // media
        var media = new Grid();
        media.RowDefinitions.Add(new RowDefinition());
        media.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        var title = new TextBlock { Text = "Lecture", FontWeight = FontWeights.SemiBold, FontSize = 14, Foreground = Glass.Text };
        var sub = new TextBlock { Text = "Musique et vidéos", FontSize = 12, Foreground = Glass.SubText, Margin = new Thickness(0, 2, 0, 0) };
        var info = new StackPanel(); info.Children.Add(title); info.Children.Add(sub);
        media.Children.Add(info);
        var buttons = new UniformGrid { Columns = 3, Height = 38 };
        buttons.Children.Add(MediaButton("M18,6 L10,12 L18,18 Z M7,6 L7,18", Win32.VK_MEDIA_PREV));
        buttons.Children.Add(MediaButton("M8,5 L19,12 L8,19 Z", Win32.VK_MEDIA_PLAY_PAUSE));
        buttons.Children.Add(MediaButton("M6,6 L14,12 L6,18 Z M17,6 L17,18", Win32.VK_MEDIA_NEXT));
        Grid.SetRow(buttons, 1);
        media.Children.Add(buttons);
        var mt = Tile(media, 128);
        Grid.SetColumn(mt, 2);
        g.Children.Add(mt);
        return g;
    }

    private FrameworkElement MediaButton(string glyph, int vk)
    {
        var b = new Border { Background = Brushes.Transparent, Cursor = Cursors.Hand, Child = Glyph(glyph, 16, Glass.Text) };
        Ui.Pressable(b, () => Win32.PressKey((byte)vk));
        return b;
    }

    private static FrameworkElement Labeled(FrameworkElement button, string title, string sub)
    {
        var sp = new StackPanel { Orientation = Orientation.Horizontal };
        sp.Children.Add(button);
        var t = new StackPanel { Margin = new Thickness(10, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        t.Children.Add(new TextBlock { Text = title, FontWeight = FontWeights.SemiBold, FontSize = 13.5, Foreground = Glass.Text });
        t.Children.Add(new TextBlock { Text = sub, FontSize = 12, Foreground = Glass.SubText });
        sp.Children.Add(t);
        return sp;
    }

    private FrameworkElement Sliders()
    {
        var sp = new StackPanel();

        // dark mode + Windows settings + PurpleOS
        var row = new UniformGrid { Columns = 3, Margin = new Thickness(0, 0, 0, 10) };
        bool dark = Tweaks.IsDark;
        row.Children.Add(Small(Round("M20,14.5 A8.5,8.5 0 1 1 9.5,4 A7,7 0 0 0 20,14.5 Z", dark, () =>
        {
            // Windows switches, and PurpleOS (on Auto) follows it
            Tweaks.SetDark(!dark);
            var s = _svc.Settings;
            s.Mode = "Auto";
            s.Save();
            Theme.Apply(s);
        }), "Mode sombre"));
        row.Children.Add(Small(Round("M12,8.5 A3.5,3.5 0 1 1 11.99,8.5 Z M12,2.5 L12,5 M12,19 L12,21.5 M2.5,12 L5,12 M19,12 L21.5,12", false,
            () => ShellService.Launch("ms-settings:")), "Paramètres"));
        row.Children.Add(Small(Round("M5,5 L10,5 L10,10 L5,10 Z M14,5 L19,5 L19,10 L14,10 Z M5,14 L10,14 L10,19 L5,19 Z M14,14 L19,14 L19,19 L14,19 Z", false,
            () => ((App)Application.Current).ShowMain()), "PurpleOS"));
        sp.Children.Add(Tile(row, 96));

        // brightness: only on screens Windows can dim (loaded in the background, WMI is slow)
        var brightHost = new ContentControl { Focusable = false };
        sp.Children.Add(brightHost);
        Task.Run(Brightness.Get).ContinueWith(t =>
        {
            int b = t.Result;
            if (b < 0) return;
            Dispatcher.BeginInvoke(() => brightHost.Content = SliderTile("Luminosité",
                "M12,8 A4,4 0 1 1 11.99,8 Z M12,2.5 L12,4.5 M12,19.5 L12,21.5 M2.5,12 L4.5,12 M19.5,12 L21.5,12",
                b / 100.0, v => Brightness.Set((int)Math.Round(v * 100))));
        });

        double vol = 0.5;
        try { vol = Volume.Get(); } catch { }
        sp.Children.Add(SliderTile("Son", "M3,9 L7,9 L12,5 L12,19 L7,15 L3,15 Z M15.5,9.5 A3.5,3.5 0 0 1 15.5,14.5 M18,7 A7,7 0 0 1 18,17",
            vol, v => { try { Volume.Set((float)v); } catch { } }));
        return sp;
    }

    private static FrameworkElement Small(FrameworkElement button, string label)
    {
        var sp = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };
        button.HorizontalAlignment = HorizontalAlignment.Center;
        sp.Children.Add(button);
        sp.Children.Add(new TextBlock { Text = label, FontSize = 11.5, Foreground = Glass.SubText, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 5, 0, 0) });
        return sp;
    }

    /// <summary>A wide iOS slider: the fill grows from the left, the icon sits inside.</summary>
    private FrameworkElement SliderTile(string title, string glyph, double value, Action<double> changed)
    {
        var sp = new StackPanel();
        sp.Children.Add(new TextBlock { Text = title, FontWeight = FontWeights.SemiBold, FontSize = 13.5, Foreground = Glass.Text, Margin = new Thickness(2, 0, 0, 8) });

        var track = new Grid { Height = 30, Cursor = Cursors.Hand, ClipToBounds = true };
        var bg = new Border { CornerRadius = new CornerRadius(15), Background = new SolidColorBrush(Color.FromArgb(Theme.Dark ? (byte)0x3A : (byte)0x26, 0x80, 0x80, 0x80)) };
        var fillScale = new ScaleTransform(Math.Clamp(value, 0, 1), 1);
        var fill = new Border
        {
            CornerRadius = new CornerRadius(15),
            Background = new SolidColorBrush(Theme.Dark ? Color.FromRgb(0xF2, 0xF2, 0xF7) : Colors.White),
            RenderTransform = fillScale, RenderTransformOrigin = new Point(0, 0.5),
        };
        var mask = new Border { CornerRadius = new CornerRadius(15), Background = Brushes.Black };
        track.OpacityMask = new VisualBrush(mask);
        track.Children.Add(bg);
        track.Children.Add(fill);
        var icon = Glyph(glyph, 15, Theme.Dark ? Brushes.Gray : new SolidColorBrush(Color.FromRgb(0x63, 0x63, 0x66)));
        icon.HorizontalAlignment = HorizontalAlignment.Left;
        icon.Margin = new Thickness(10, 0, 0, 0);
        track.Children.Add(icon);
        track.SizeChanged += (_, _) => { mask.Width = track.ActualWidth; mask.Height = track.ActualHeight; };

        DateTime last = DateTime.MinValue;
        void SetFrom(MouseEventArgs e, bool final)
        {
            double v = Math.Clamp(e.GetPosition(track).X / Math.Max(1, track.ActualWidth), 0, 1);
            fillScale.ScaleX = v;
            // brightness over WMI is slow: limit how often it is sent while dragging
            if (final || (DateTime.Now - last).TotalMilliseconds > 60)
            {
                last = DateTime.Now;
                if (title == "Luminosité") Task.Run(() => changed(v)); else changed(v);
            }
        }
        track.MouseLeftButtonDown += (_, e) => { track.CaptureMouse(); SetFrom(e, false); e.Handled = true; };
        track.MouseMove += (_, e) => { if (track.IsMouseCaptured) SetFrom(e, false); };
        track.MouseLeftButtonUp += (_, e) => { if (track.IsMouseCaptured) { SetFrom(e, true); track.ReleaseMouseCapture(); } };
        track.MouseWheel += (_, e) =>
        {
            double v = Math.Clamp(fillScale.ScaleX + (e.Delta > 0 ? 0.05 : -0.05), 0, 1);
            fillScale.ScaleX = v;
            if (title == "Luminosité") Task.Run(() => changed(v)); else changed(v);
        };
        sp.Children.Add(track);
        return Tile(sp, 86);
    }

    private FrameworkElement Shortcuts()
    {
        var row = new UniformGrid { Columns = 4 };
        row.Children.Add(Small(Round("M6,3 L18,3 L18,21 L6,21 Z M8.5,6 L15.5,6 L15.5,9 L8.5,9 Z M9,13 L9.1,13 M12,13 L12.1,13 M15,13 L15.1,13 M9,17 L9.1,17 M12,17 L12.1,17 M15,17 L15.1,17", false,
            () => ShellService.Launch("calc.exe")), "Calcul"));
        row.Children.Add(Small(Round("M4,8 L4,5 L7,5 M17,5 L20,5 L20,8 M20,16 L20,19 L17,19 M7,19 L4,19 L4,16", false,
            () => ShellService.Launch("ms-screenclip:")), "Capture"));
        row.Children.Add(Small(Round("M12,3 A9,9 0 1 1 11.99,3 Z M12,7 L12,12 L15.5,14", false,
            () => ShellService.Launch("ms-clock:")), "Horloge"));
        row.Children.Add(Small(Round("M12,3 L12,12 M6.3,6.3 A8,8 0 1 0 17.7,6.3", false,
            () => ((App)Application.Current).Quit()), "Quitter"));
        return Tile(row, 92, new Thickness(0));
    }
}
