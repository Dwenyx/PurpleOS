using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Shell;

namespace PurpleOS.UI;

/// <summary>
/// PurpleOS works like an iPhone: a home screen (wallpaper, big clock, app icons and a glass Dock).
/// Clicking an icon opens that "app" full window with a zoom, with a "‹ Accueil" back button.
/// </summary>
public sealed class MainWindow : Window
{
    public sealed record PageDef(string Name, string Glyph, string From, string To, Func<MainWindow, FrameworkElement> Build);

    // indexes are used by the pages: keep the order
    public static readonly PageDef[] PagesList =
    {
        new("Styles", "M12,3 L14.2,9.2 L21,9.5 L15.6,13.6 L17.5,20.5 L12,16.6 L6.5,20.5 L8.4,13.6 L3,9.5 L9.8,9.2 Z", "#BF5AF2", "#7A2BD9", Pages.Home),
        new("Apparence", "M12,7 A5,5 0 1 1 11.99,7 Z M12,2 L12,3.5 M12,20.5 L12,22 M2,12 L3.5,12 M20.5,12 L22,12 M4.9,4.9 L6,6 M18,18 L19.1,19.1 M4.9,19.1 L6,18 M18,6 L19.1,4.9", "#0A84FF", "#64D2FF", Pages.Appearance),
        new("Fonds d'écran", "M4,5 L20,5 L20,19 L4,19 Z M4,15 L9,10 L14,15 M13,14 L16,11 L20,15 M15.5,8 L15.6,8", "#32ADE6", "#5E5CE6", Pages.Wallpaper),
        new("Barre des tâches", "M3,16 L21,16 L21,20 L3,20 Z M7,18 L7.1,18 M11,18 L13,18 M16.9,18 L17,18 M6,5 L18,5 L18,12 L6,12 Z", "#8E8E93", "#48484A", Pages.Taskbar),
        new("Fichiers", "M3,7 L9,7 L11,9 L21,9 L21,19 L3,19 Z", "#0A84FF", "#0040DD", Pages.Explorer),
        new("Performances", "M13,2 L5,13.5 L11.5,13.5 L10.5,22 L19,10 L12.5,10 Z", "#30D158", "#1E9E45", Pages.Performance),
        new("Confidentialité", "M12,3 L19,6 L19,11.5 C19,16 16,19.5 12,21 C8,19.5 5,16 5,11.5 L5,6 Z M9,12 L11,14 L15,10", "#FF9F0A", "#FF6A00", Pages.Privacy),
        new("Store", "M12,4 L12,15 M7.5,10.5 L12,15 L16.5,10.5 M5,19 L19,19", "#2997FF", "#0058D6", Pages.Library),
        new("Réglages", "M12,8.5 A3.5,3.5 0 1 1 11.99,8.5 Z M12,2.5 L12,5 M12,19 L12,21.5 M2.5,12 L5,12 M19,12 L21.5,12 M5.3,5.3 L7,7 M17,17 L18.7,18.7 M5.3,18.7 L7,17 M17,7 L18.7,5.3", "#8E8E93", "#3A3A3C", Pages.PurpleOSSettings),
        new("Bureau", "M3,4 L21,4 L21,15 L3,15 Z M7,19 L17,19 M7.5,12 L8.5,12 M11.5,12 L12.5,12 M15.5,12 L16.5,12", "#FF375F", "#BF5AF2", Pages.Desktop),
    };

    /// <summary>The "Bureau" app: Dock, menu bar and Control Center settings.</summary>
    public const int DesktopPage = 9;

    private static readonly int[] HomeApps = { 9, 1, 3, 4, 5, 6 };
    private static readonly int[] DockApps = { 0, 2, 7, 8 };
    private static readonly CultureInfo Fr = new("fr-FR");

    public AppSettings Settings { get; }
    private readonly Grid _root = new();
    private readonly Grid _home = new();
    private readonly Grid _app = new() { Visibility = Visibility.Collapsed };
    private readonly ContentControl _pageHost = new() { Focusable = false };
    private readonly ScrollViewer _scroll = new() { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Focusable = false };
    private readonly Grid _overlay = new();
    private readonly StackPanel _captions = new() { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 8, 10, 0) };
    private readonly ScaleTransform _appScale = new(1, 1);
    private readonly ScaleTransform _homeScale = new(1, 1);
    private readonly System.Windows.Threading.DispatcherTimer _clock = new() { Interval = TimeSpan.FromSeconds(5) };
    private Border? _restartBanner;
    private int _current = -1; // -1 = home screen
    private Point _openFrom = new(0.5, 0.5);

    public MainWindow(AppSettings settings, int startPage = -1)
    {
        Settings = settings;
        Title = "PurpleOS";
        Width = 1100; Height = 760; MinWidth = 900; MinHeight = 620;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        FontFamily = Ui.Font("UiFont");
        UseLayoutRounding = true;
        Background = Brushes.Black;
        Icon = System.Windows.Media.Imaging.BitmapFrame.Create(new Uri("pack://application:,,,/Assets/PurpleOS.ico"));
        WindowChrome.SetWindowChrome(this, new WindowChrome
        {
            CaptionHeight = 40, ResizeBorderThickness = new Thickness(6), CornerRadius = new CornerRadius(0),
            GlassFrameThickness = new Thickness(0), UseAeroCaptionButtons = false,
        });
        Theme.GlassActive = true; // cards are frosted glass over the blurred wallpaper
        Content = _root;
        _root.Children.Add(_home);
        _root.Children.Add(_app);
        _root.Children.Add(_fade);
        _root.Children.Add(_captions);
        _root.Children.Add(_overlay);
        _home.RenderTransformOrigin = new Point(0.5, 0.5);
        _home.RenderTransform = _homeScale;
        _app.RenderTransform = _appScale;

        SourceInitialized += (_, _) =>
        {
            var h = new WindowInteropHelper(this).Handle;
            Native.SetDarkFrame(h, true);
            Native.SetRoundCorners(h);
        };
        StateChanged += (_, _) => _root.Margin = WindowState == WindowState.Maximized ? new Thickness(7) : new Thickness(0);
        Theme.Changed += OnThemeChanged;
        _clock.Tick += (_, _) => UpdateClock();
        Closed += (_, _) => { Theme.Changed -= OnThemeChanged; _clock.Stop(); };
        PreviewKeyDown += (_, e) =>
        {
            if ((e.Key == Key.Escape || (e.Key == Key.Back && Keyboard.FocusedElement is not TextBox)) && _current >= 0) { GoHome(); e.Handled = true; }
        };
        MouseDown += (_, e) => { if (e.ChangedButton == MouseButton.XButton1 && _current >= 0) GoHome(); };

        BuildHome();
        BuildApp();
        BuildCaptions();
        _clock.Start();
        Loaded += (_, _) =>
        {
            if (startPage >= 0) Navigate(startPage, animate: false);
            else AnimateHomeIn();
        };
    }

    private void OnThemeChanged()
    {
        try { CrossFade(Rebuild); }
        catch (Exception ex) { Log.Write("Theme change: " + ex); }
    }

    /// <summary>
    /// Smooth change: a picture of the window as it is now is laid on top, the window is rebuilt
    /// underneath, then the picture fades away. No flash, no visible rebuild.
    /// </summary>
    public void CrossFade(Action change)
    {
        Image? shot = null;
        if (Ui.AnimationsEnabled && _root.ActualWidth > 0 && _root.ActualHeight > 0)
        {
            try
            {
                var dpi = VisualTreeHelper.GetDpi(this);
                var bmp = new System.Windows.Media.Imaging.RenderTargetBitmap(
                    (int)(_root.ActualWidth * dpi.DpiScaleX), (int)(_root.ActualHeight * dpi.DpiScaleY),
                    96 * dpi.DpiScaleX, 96 * dpi.DpiScaleY, PixelFormats.Pbgra32);
                bmp.Render(_root);
                bmp.Freeze();
                shot = new Image { Source = bmp, Stretch = Stretch.Fill, IsHitTestVisible = false };
            }
            catch (Exception ex) { Log.Write("Snapshot: " + ex.Message); }
        }
        change();
        if (shot == null) return;
        _fade.Children.Clear();
        _fade.Children.Add(shot);
        Ui.Animate(shot, OpacityProperty, 0, 340, Ui.Out, 30, 1, () => _fade.Children.Remove(shot));
    }

    private readonly Grid _fade = new() { IsHitTestVisible = false };

    /// <summary>Animated parts are drawn once as a bitmap while they move (much smoother), then go back to live.</summary>
    private static void Cache(UIElement el, bool on)
    {
        if (on) el.CacheMode = new BitmapCache { EnableClearType = false, RenderAtScale = 1, SnapsToDevicePixels = false };
        else el.CacheMode = null;
    }

    public void Refresh() => CrossFade(Rebuild);

    /// <summary>Rebuilds everything with the current palette, staying where the user is.</summary>
    public void Rebuild()
    {
        double offset = _scroll.VerticalOffset;
        BuildHome();
        BuildApp();
        BuildCaptions();
        if (_current >= 0)
        {
            ShowPage(_current);
            _scroll.ScrollToVerticalOffset(offset);
        }
    }

    // ======================================================================
    // Home screen
    // ======================================================================

    private TextBlock? _statusTime, _bigTime, _bigDate;

    private void BuildHome()
    {
        _home.Children.Clear();
        _home.RowDefinitions.Clear();

        // wallpaper
        var def = Wallpapers.All.First(w => w.Name == (Theme.Dark ? "Purple" : "Lilas"));
        _home.Children.Add(new Border { Background = Wallpapers.Brush(def, 1600, 1000) });

        var layout = new Grid();
        layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // status bar
        layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // clock
        layout.RowDefinitions.Add(new RowDefinition());                            // icons
        layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // page dots
        layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // dock
        _home.Children.Add(layout);

        // ---- status bar: time on the left, like iOS ----
        var status = new DockPanel { Height = 40, Margin = new Thickness(26, 4, 150, 0) };
        _statusTime = WhiteText("", 14.5, FontWeights.SemiBold);
        _statusTime.VerticalAlignment = VerticalAlignment.Center;
        status.Children.Add(_statusTime);
        layout.Children.Add(status);

        // ---- big lock-screen style clock ----
        var clock = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 10), IsHitTestVisible = false };
        _bigDate = WhiteText("", 19, FontWeights.SemiBold);
        _bigDate.HorizontalAlignment = HorizontalAlignment.Center;
        _bigDate.Opacity = 0.9;
        _bigTime = WhiteText("", 104, FontWeights.Bold);
        _bigTime.HorizontalAlignment = HorizontalAlignment.Center;
        _bigTime.Margin = new Thickness(0, -14, 0, 0);
        clock.Children.Add(_bigDate);
        clock.Children.Add(_bigTime);
        Grid.SetRow(clock, 1);
        layout.Children.Add(clock);
        UpdateClock();

        // ---- widgets + icons ----
        var middle = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 0, 10) };
        var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
        row.Children.Add(StatusWidget());
        var icons = new System.Windows.Controls.Primitives.UniformGrid { Columns = 3, Margin = new Thickness(18, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        foreach (var i in HomeApps) icons.Children.Add(AppIcon(i, true));
        // fill the last slot with a "Sauvegarde" shortcut look-alike: the Styles app again is in the Dock, so use Restore info
        row.Children.Add(icons);
        middle.Children.Add(row);
        Grid.SetRow(middle, 2);
        layout.Children.Add(middle);

        // ---- page dots ----
        var dots = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 14) };
        dots.Children.Add(new System.Windows.Shapes.Ellipse { Width = 7, Height = 7, Fill = Brushes.White, Margin = new Thickness(4, 0, 4, 0) });
        dots.Children.Add(new System.Windows.Shapes.Ellipse { Width = 7, Height = 7, Fill = new SolidColorBrush(Color.FromArgb(0x70, 255, 255, 255)), Margin = new Thickness(4, 0, 4, 0) });
        Grid.SetRow(dots, 3);
        layout.Children.Add(dots);

        // ---- the Dock: frosted glass, 4 apps ----
        var dockIcons = new StackPanel { Orientation = Orientation.Horizontal };
        foreach (var i in DockApps) dockIcons.Children.Add(AppIcon(i, false));
        var dock = new Border
        {
            CornerRadius = new CornerRadius(34), Padding = new Thickness(14, 12, 14, 12),
            Background = new SolidColorBrush(Theme.Dark ? Color.FromArgb(0x55, 0x2A, 0x1A, 0x40) : Color.FromArgb(0x70, 0xFF, 0xFF, 0xFF)),
            BorderBrush = new LinearGradientBrush(Color.FromArgb(0x80, 255, 255, 255), Color.FromArgb(0x18, 255, 255, 255), 90),
            BorderThickness = new Thickness(1),
            HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 22),
            Child = dockIcons,
            Effect = new DropShadowEffect { BlurRadius = 30, ShadowDepth = 8, Direction = 270, Opacity = 0.25, Color = Colors.Black },
        };
        Grid.SetRow(dock, 4);
        layout.Children.Add(dock);
    }

    private static TextBlock WhiteText(string text, double size, FontWeight weight) => new()
    {
        Text = text, FontSize = size, FontWeight = weight, Foreground = Brushes.White,
        FontFamily = Ui.Font(size > 16 ? "DisplayFont" : "UiFont"),
        Effect = new DropShadowEffect { BlurRadius = 14, ShadowDepth = 0, Opacity = 0.25, Color = Colors.Black },
    };

    private void UpdateClock()
    {
        var now = DateTime.Now;
        if (_statusTime != null) _statusTime.Text = now.ToString("HH:mm", Fr);
        if (_bigTime != null) _bigTime.Text = now.ToString("HH:mm", Fr);
        if (_bigDate != null) _bigDate.Text = Fr.TextInfo.ToTitleCase(now.ToString("dddd d MMMM", Fr));
    }

    /// <summary>A medium iOS widget: what PurpleOS changed, and the current style.</summary>
    private FrameworkElement StatusWidget()
    {
        var sp = new StackPanel { Margin = new Thickness(18, 16, 18, 16) };
        var head = new StackPanel { Orientation = Orientation.Horizontal };
        var logo = Ui.Logo(26);
        head.Children.Add(logo);
        var name = WhiteText("PurpleOS", 15, FontWeights.SemiBold);
        name.Effect = null;
        name.VerticalAlignment = VerticalAlignment.Center;
        name.Margin = new Thickness(9, 0, 0, 0);
        head.Children.Add(name);
        sp.Children.Add(head);
        int count = Reg.ChangeCount;
        var big = WhiteText(count.ToString(), 44, FontWeights.Bold);
        big.Effect = null;
        big.Margin = new Thickness(0, 6, 0, -4);
        sp.Children.Add(big);
        var line = WhiteText(count == 1 ? "réglage personnalisé" : "réglages personnalisés", 13, FontWeights.Normal);
        line.Effect = null;
        line.Opacity = 0.85;
        sp.Children.Add(line);
        var hint = WhiteText(count == 0 ? "Ouvre Styles pour commencer." : "Tout est réversible dans Réglages.", 12, FontWeights.Normal);
        hint.Effect = null;
        hint.Opacity = 0.65;
        hint.Margin = new Thickness(0, 8, 0, 0);
        hint.TextWrapping = TextWrapping.Wrap;
        sp.Children.Add(hint);
        var w = new Border
        {
            Width = 190, Height = 190, CornerRadius = new CornerRadius(24), Child = sp,
            Background = new SolidColorBrush(Theme.Dark ? Color.FromArgb(0x50, 0x1C, 0x10, 0x30) : Color.FromArgb(0x45, 0x40, 0x20, 0x70)),
            BorderBrush = new SolidColorBrush(Color.FromArgb(0x40, 255, 255, 255)), BorderThickness = new Thickness(1),
            Effect = new DropShadowEffect { BlurRadius = 24, ShadowDepth = 6, Direction = 270, Opacity = 0.2, Color = Colors.Black },
            VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 6, 0, 0),
        };
        Ui.Pressable(w, () => Navigate(0, from: w));
        return w;
    }

    /// <summary>An iOS app icon: rounded gradient tile, white glyph, name under it (not in the Dock).</summary>
    private FrameworkElement AppIcon(int index, bool withLabel)
    {
        var p = PagesList[index];
        var sp = new StackPanel { Width = withLabel ? 100 : 86, Margin = new Thickness(withLabel ? 2 : 4, withLabel ? 4 : 0, withLabel ? 2 : 4, withLabel ? 10 : 0), Background = Brushes.Transparent };
        var tile = Ui.Tile(p.Glyph, p.From, p.To, 66);
        tile.HorizontalAlignment = HorizontalAlignment.Center;
        tile.Effect = new DropShadowEffect { BlurRadius = 14, ShadowDepth = 4, Direction = 270, Opacity = 0.25, Color = Colors.Black };
        sp.Children.Add(tile);
        if (withLabel)
        {
            var label = WhiteText(p.Name, 12.5, FontWeights.Medium);
            label.HorizontalAlignment = HorizontalAlignment.Center;
            label.TextTrimming = TextTrimming.CharacterEllipsis;
            label.Margin = new Thickness(0, 7, 0, 0);
            sp.Children.Add(label);
        }
        sp.ToolTip = withLabel ? null : p.Name;
        Ui.Pressable(tile, () => Navigate(index, from: tile));
        return sp;
    }

    private void AnimateHomeIn()
    {
        _homeScale.ScaleX = _homeScale.ScaleY = 1;
        Ui.Animate(_homeScale, ScaleTransform.ScaleXProperty, 1, 520, Ui.Out, 0, 1.08);
        Ui.Animate(_homeScale, ScaleTransform.ScaleYProperty, 1, 520, Ui.Out, 0, 1.08);
        Ui.Animate(_home, OpacityProperty, 1, 300, Ui.Out, 0, 0);
    }

    // ======================================================================
    // App view (a page, full window)
    // ======================================================================

    private void BuildApp()
    {
        _app.Children.Clear();
        _app.RowDefinitions.Clear();
        // frosted background: the wallpaper rendered tiny and stretched is naturally blurred (and costs nothing)
        var def = Wallpapers.All.First(w => w.Name == (Theme.Dark ? "Purple" : "Lilas"));
        var blur = new Image { Source = Wallpapers.Bitmap(def, 96, 60), Stretch = Stretch.UniformToFill };
        RenderOptions.SetBitmapScalingMode(blur, BitmapScalingMode.Linear);
        Grid.SetRowSpan(blur, 2);
        _app.Children.Add(blur);
        var veil = new Border { Background = Ui.Brush("Bg"), Opacity = Theme.Dark ? 0.72 : 0.62 };
        Grid.SetRowSpan(veil, 2);
        _app.Children.Add(veil);
        _app.Background = Ui.Brush("Bg");
        _app.RowDefinitions.Add(new RowDefinition { Height = new GridLength(48) });
        _app.RowDefinitions.Add(new RowDefinition());

        // navigation bar: "‹ Accueil" in the accent color
        var back = new StackPanel { Orientation = Orientation.Horizontal, Background = Brushes.Transparent, Cursor = Cursors.Hand, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(14, 6, 0, 0) };
        back.Children.Add(Ui.Icon("M15,4 L7,12 L15,20", 18, Ui.Brush("Accent"), 2.6));
        var bt = Ui.Text("Accueil", 16, "Accent");
        bt.Margin = new Thickness(4, 0, 0, 1);
        bt.VerticalAlignment = VerticalAlignment.Center;
        back.Children.Add(bt);
        back.MouseLeftButtonUp += (_, _) => GoHome();
        back.MouseEnter += (_, _) => back.Opacity = 0.6;
        back.MouseLeave += (_, _) => back.Opacity = 1;
        WindowChrome.SetIsHitTestVisibleInChrome(back, true);
        back.HorizontalAlignment = HorizontalAlignment.Left;
        _app.Children.Add(back);

        if (_scroll.Parent is Panel old) old.Children.Remove(_scroll);
        _scroll.Content = null;
        _pageHost.Content = null;
        _pageHost.MaxWidth = 820;
        _pageHost.Margin = new Thickness(36, 6, 36, 60);
        _scroll.Content = _pageHost;
        Grid.SetRow(_scroll, 1);
        _app.Children.Add(_scroll);

        // home indicator
        var bar = new Border
        {
            Width = 140, Height = 5, CornerRadius = new CornerRadius(2.5), Background = Ui.Brush("Text"), Opacity = 0.35,
            VerticalAlignment = VerticalAlignment.Bottom, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 8),
            Cursor = Cursors.Hand, ToolTip = "Retour à l'accueil (Échap)",
        };
        var hit = new Border { Height = 22, Width = 220, Background = Brushes.Transparent, VerticalAlignment = VerticalAlignment.Bottom, HorizontalAlignment = HorizontalAlignment.Center, Cursor = Cursors.Hand };
        hit.MouseLeftButtonUp += (_, _) => GoHome();
        hit.MouseEnter += (_, _) => Ui.Animate(bar, OpacityProperty, 0.7, 150);
        hit.MouseLeave += (_, _) => Ui.Animate(bar, OpacityProperty, 0.35, 200);
        Grid.SetRow(bar, 1); Grid.SetRow(hit, 1);
        _app.Children.Add(bar);
        _app.Children.Add(hit);
    }

    private void BuildCaptions()
    {
        _captions.Children.Clear();
        _captions.Children.Add(Caption("M5,12 L19,12", () => WindowState = WindowState.Minimized));
        _captions.Children.Add(Caption("M6,6 L18,6 L18,18 L6,18 Z", () => WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized));
        _captions.Children.Add(Caption("M6,6 L18,18 M18,6 L6,18", Close));
    }

    private Button Caption(string glyph, Action click)
    {
        var b = new Button { Style = Ui.Style("CaptionButton") };
        bool onApp = _current >= 0;
        b.Foreground = onApp ? Ui.Brush("SubText") : new SolidColorBrush(Color.FromArgb(0xCC, 255, 255, 255));
        var icon = Ui.Icon(glyph, 11, null, 1.6);
        icon.SetBinding(System.Windows.Shapes.Shape.StrokeProperty, new System.Windows.Data.Binding("Foreground") { Source = b });
        b.Content = icon;
        b.Click += (_, _) => click();
        WindowChrome.SetIsHitTestVisibleInChrome(b, true);
        return b;
    }

    private void ShowPage(int index)
    {
        FrameworkElement page;
        try { page = PagesList[index].Build(this); }
        catch (Exception ex)
        {
            Log.Write($"Page {PagesList[index].Name}: {ex}");
            page = Ui.Text("Cette page n'a pas pu s'afficher : " + ex.Message, 15, "Red");
        }
        _pageHost.Content = page;
    }

    /// <summary>Opens an app (page). from = the icon it zooms out of.</summary>
    public void Navigate(int index, bool animate = true, FrameworkElement? from = null)
    {
        if (index < 0) { GoHome(); return; }
        bool wasHome = _current < 0;
        _current = index;
        BuildCaptions();
        ShowPage(index);
        _scroll.ScrollToTop();
        _app.Visibility = Visibility.Visible;

        if (!animate || !Ui.AnimationsEnabled)
        {
            _app.Opacity = 1;
            _appScale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
            _appScale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
            _appScale.ScaleX = _appScale.ScaleY = 1;
            _home.Visibility = Visibility.Collapsed;
            return;
        }
        if (wasHome)
        {
            // zoom out of the icon, like an app opening on iPhone
            _openFrom = new Point(0.5, 0.5);
            if (from != null && from.IsLoaded)
            {
                try
                {
                    var c = from.TranslatePoint(new Point(from.ActualWidth / 2, from.ActualHeight / 2), _root);
                    _openFrom = new Point(Math.Clamp(c.X / Math.Max(1, _root.ActualWidth), 0, 1), Math.Clamp(c.Y / Math.Max(1, _root.ActualHeight), 0, 1));
                }
                catch { }
            }
            _app.RenderTransformOrigin = _openFrom;
            var ease = new QuinticEase { EasingMode = EasingMode.EaseOut };
            Cache(_app, true); Cache(_home, true);
            Ui.Animate(_appScale, ScaleTransform.ScaleXProperty, 1, 460, ease, 0, 0.12);
            Ui.Animate(_appScale, ScaleTransform.ScaleYProperty, 1, 460, ease, 0, 0.12, () => Cache(_app, false));
            Ui.Animate(_app, OpacityProperty, 1, 200, Ui.Out, 0, 0);
            Ui.Animate(_homeScale, ScaleTransform.ScaleXProperty, 1.06, 460, ease);
            Ui.Animate(_homeScale, ScaleTransform.ScaleYProperty, 1.06, 460, ease, 0, null, () =>
            {
                Cache(_home, false);
                if (_current >= 0) _home.Visibility = Visibility.Collapsed;
            });
        }
        else Ui.Enter(_pageHost, 0, 14, 360);
    }

    public void GoHome()
    {
        if (_current < 0) return;
        _current = -1;
        BuildHome(); // refresh the widget
        BuildCaptions();
        _home.Visibility = Visibility.Visible;
        if (!Ui.AnimationsEnabled)
        {
            _app.Visibility = Visibility.Collapsed;
            _homeScale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
            _homeScale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
            _homeScale.ScaleX = _homeScale.ScaleY = 1;
            return;
        }
        var ease = new QuinticEase { EasingMode = EasingMode.EaseOut };
        _app.RenderTransformOrigin = _openFrom;
        Cache(_app, true); Cache(_home, true);
        Ui.Animate(_homeScale, ScaleTransform.ScaleYProperty, 1, 420, ease, 0, 1.06, () => Cache(_home, false));
        Ui.Animate(_appScale, ScaleTransform.ScaleXProperty, 0.12, 380, ease);
        Ui.Animate(_appScale, ScaleTransform.ScaleYProperty, 0.12, 380, ease);
        Ui.Animate(_app, OpacityProperty, 0, 260, Ui.Out, 80, null, () =>
        {
            Cache(_app, false);
            if (_current < 0) _app.Visibility = Visibility.Collapsed;
        });
        Ui.Animate(_homeScale, ScaleTransform.ScaleXProperty, 1, 420, ease, 0, 1.06);
    }

    // ======================================================================
    // Island notification (top, like the Dynamic Island)
    // ======================================================================

    public void Toast(string text, bool ok = true)
    {
        var dot = new Grid { Width = 22, Height = 22 };
        dot.Children.Add(new System.Windows.Shapes.Ellipse { Fill = Ui.Brush(ok ? "Green" : "Orange") });
        var mark = Ui.Icon(ok ? "M6,11.5 L9.5,15 L16,8" : "M11,6 L11,12.5 M11,16 L11,16.1", 12, Brushes.White, 2.4);
        mark.HorizontalAlignment = HorizontalAlignment.Center;
        mark.VerticalAlignment = VerticalAlignment.Center;
        dot.Children.Add(mark);
        var t = new TextBlock { Text = text, Foreground = Brushes.White, FontSize = 13.5, FontFamily = Ui.Font("UiFont"), Margin = new Thickness(10, 0, 4, 0), VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap, MaxWidth = 460 };
        var row = new StackPanel { Orientation = Orientation.Horizontal };
        row.Children.Add(dot);
        row.Children.Add(t);
        var island = new Border
        {
            Background = Brushes.Black, CornerRadius = new CornerRadius(22), Padding = new Thickness(12, 10, 18, 10),
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 8, 0, 0),
            Child = row, IsHitTestVisible = false, RenderTransformOrigin = new Point(0.5, 0),
            BorderBrush = new SolidColorBrush(Color.FromArgb(0x30, 255, 255, 255)), BorderThickness = new Thickness(1),
            Effect = new DropShadowEffect { BlurRadius = 24, ShadowDepth = 6, Direction = 270, Opacity = 0.35, Color = Colors.Black },
        };
        var st = new ScaleTransform(0.4, 0.6);
        island.RenderTransform = st;
        island.Opacity = 0;
        foreach (var old in _overlay.Children.OfType<Border>().Where(b => b.Tag as string == "island").ToList()) _overlay.Children.Remove(old);
        island.Tag = "island";
        _overlay.Children.Add(island);
        Ui.Animate(island, OpacityProperty, 1, 160);
        Ui.Animate(st, ScaleTransform.ScaleXProperty, 1, 600, Ui.Spring);
        Ui.Animate(st, ScaleTransform.ScaleYProperty, 1, 600, Ui.Spring);
        Ui.After(3200, () =>
        {
            Ui.Animate(st, ScaleTransform.ScaleXProperty, 0.5, 280, Ui.Out);
            Ui.Animate(st, ScaleTransform.ScaleYProperty, 0.6, 280, Ui.Out);
            Ui.Animate(island, OpacityProperty, 0, 240, Ui.Out, 40, done: () => _overlay.Children.Remove(island));
        });
    }

    /// <summary>Runs a Windows change; on failure the error shows in the island. Returns success.</summary>
    public bool Try(Action change, Restart restart = Restart.None, string? okText = null)
    {
        try
        {
            change();
            if (restart == Restart.Explorer) ShowRestartBanner();
            if (okText != null) Toast(okText);
            return true;
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException)
        {
            Toast("Windows protège ce réglage : change-le dans Paramètres > Personnalisation.", false);
        }
        catch (Exception ex)
        {
            Log.Write("Change failed: " + ex);
            Toast(ex.Message, false);
        }
        return false;
    }

    // ---------------- "Restart Explorer" banner ----------------

    public void ShowRestartBanner()
    {
        if (_restartBanner != null) return;
        var text = Ui.Text("Certains changements s'appliquent après le redémarrage de l'Explorateur (les dossiers ouverts se fermeront, tes apps restent ouvertes).", 13.5);
        text.MaxWidth = 380;
        text.VerticalAlignment = VerticalAlignment.Center;
        var go = Ui.Button("Redémarrer", "PrimaryButton", async () =>
        {
            HideRestartBanner();
            Toast("Redémarrage de l'Explorateur…");
            await Native.RestartExplorerAsync();
            Toast("C'est appliqué !");
        });
        go.Margin = new Thickness(16, 0, 0, 0);
        var later = Ui.Button("Plus tard", "GrayButton", HideRestartBanner);
        later.Margin = new Thickness(8, 0, 0, 0);
        var row = new StackPanel { Orientation = Orientation.Horizontal };
        row.Children.Add(text);
        row.Children.Add(go);
        row.Children.Add(later);
        var card = Ui.Card(row, 22, new Thickness(20, 12, 12, 12));
        card.Background = Ui.Brush("Elevated");
        card.HorizontalAlignment = HorizontalAlignment.Center;
        card.VerticalAlignment = VerticalAlignment.Bottom;
        card.Margin = new Thickness(0, 0, 0, 26);
        card.Effect = new DropShadowEffect { BlurRadius = 30, ShadowDepth = 8, Direction = 270, Opacity = Theme.Dark ? 0.6 : 0.18, Color = Colors.Black };
        _restartBanner = card;
        _overlay.Children.Add(card);
        Ui.Enter(card, 0, 40, 480);
    }

    private void HideRestartBanner()
    {
        var b = _restartBanner;
        if (b == null) return;
        _restartBanner = null;
        Ui.Animate(b, OpacityProperty, 0, 200, done: () => _overlay.Children.Remove(b));
    }

    /// <summary>An iOS alert over the window. onYes runs when confirmed.</summary>
    public void Confirm(string title, string message, string yes, Action onYes, bool destructive = false)
    {
        var dim = new Border { Background = new SolidColorBrush(Color.FromArgb(0x66, 0, 0, 0)) };
        var sp = new StackPanel { Margin = new Thickness(26, 24, 26, 20), Width = 340 };
        var h = Ui.Text(title, 17, "Text", FontWeights.SemiBold, true);
        h.TextAlignment = TextAlignment.Center;
        sp.Children.Add(h);
        var m = Ui.Text(message, 13.5, "SubText");
        m.TextAlignment = TextAlignment.Center;
        m.Margin = new Thickness(0, 8, 0, 20);
        sp.Children.Add(m);
        var buttons = new Grid();
        buttons.ColumnDefinitions.Add(new ColumnDefinition());
        buttons.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10) });
        buttons.ColumnDefinitions.Add(new ColumnDefinition());
        var host = new Grid();
        void CloseSheet() => Ui.Animate(host, OpacityProperty, 0, 180, done: () => _overlay.Children.Remove(host));
        var no = Ui.Button("Annuler", "GrayButton", CloseSheet);
        var ok = Ui.Button(yes, destructive ? "DangerButton" : "PrimaryButton", () => { CloseSheet(); onYes(); });
        no.HorizontalAlignment = ok.HorizontalAlignment = HorizontalAlignment.Stretch;
        Grid.SetColumn(ok, 2);
        buttons.Children.Add(no);
        buttons.Children.Add(ok);
        sp.Children.Add(buttons);
        var card = Ui.Card(sp, 26);
        card.Background = Ui.Brush("Elevated");
        card.HorizontalAlignment = HorizontalAlignment.Center;
        card.VerticalAlignment = VerticalAlignment.Center;
        card.Effect = new DropShadowEffect { BlurRadius = 40, ShadowDepth = 10, Direction = 270, Opacity = 0.35, Color = Colors.Black };
        dim.MouseLeftButtonUp += (_, _) => CloseSheet();
        host.Children.Add(dim);
        host.Children.Add(card);
        _overlay.Children.Add(host);
        host.Opacity = 0;
        Ui.Animate(host, OpacityProperty, 1, 180);
        Ui.Pop(card, 0.9);
    }
}
