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
/// The PurpleOS window, laid out like Clipr: a slim rail on the left with a floating pill of icons
/// (the selected one sits in a raised knob that glides), the page on the right.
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
        new("Réglages", "M4,7 L9,7 M13,7 L20,7 M4,17 L13,17 M17,17 L20,17 M11,4.5 A2.5,2.5 0 1 1 10.99,4.5 Z M15,14.5 A2.5,2.5 0 1 1 14.99,14.5 Z", "#8E8E93", "#3A3A3C", Pages.PurpleOSSettings),
        new("Dock", "M3,15 L21,15 A2,2 0 0 1 21,20 L3,20 A2,2 0 0 1 3,15 Z M7,17.5 L7.1,17.5 M12,17.5 L12.1,17.5 M17,17.5 L17.1,17.5 M8,4 L16,4 L16,11 L8,11 Z", "#FF375F", "#BF5AF2", Pages.Desktop),
    };

    /// <summary>The PurpleOS Dock settings (it replaces the Windows taskbar).</summary>
    public const int DesktopPage = 9;

    /// <summary>Order of the icons in the rail (Réglages sits last, like in Clipr).</summary>
    private static readonly int[] RailOrder = { 0, 9, 3, 1, 2, 4, 5, 6, 7, 8 };
    private const double ItemSize = 44, ItemStep = 50;

    public AppSettings Settings { get; }
    private readonly Grid _root = new();
    private readonly Grid _rail = new();
    private readonly Grid _content = new() { ClipToBounds = true };
    private readonly ContentControl _pageHost = new() { Focusable = false };
    private readonly ScrollViewer _scroll = new() { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Focusable = false };
    private readonly Grid _overlay = new();
    private readonly StackPanel _captions = new() { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top };
    private readonly TranslateTransform _knobMove = new();
    private readonly TranslateTransform _labelMove = new(-10, 0);
    private readonly Border _label = new() { Height = 30, CornerRadius = new CornerRadius(9), Padding = new Thickness(11, 0, 11, 0), Opacity = 0, IsHitTestVisible = false, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
    private readonly TextBlock _labelText = new() { FontSize = 13, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center };
    private readonly List<(int page, Grid item, System.Windows.Shapes.Path icon)> _navItems = new();
    private Border? _restartBanner;
    private int _current = -1;

    public MainWindow(AppSettings settings, int startPage = -1)
    {
        Settings = settings;
        Title = "PurpleOS";
        Width = 1040; Height = 700; MinWidth = 860; MinHeight = 620;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        FontFamily = Ui.Font("UiFont");
        UseLayoutRounding = true;
        Icon = System.Windows.Media.Imaging.BitmapFrame.Create(new Uri("pack://application:,,,/Assets/PurpleOS.ico"));
        WindowChrome.SetWindowChrome(this, new WindowChrome
        {
            CaptionHeight = 44, ResizeBorderThickness = new Thickness(6), CornerRadius = new CornerRadius(0),
            GlassFrameThickness = new Thickness(0), UseAeroCaptionButtons = false,
        });
        Theme.GlassActive = false; // plain cards on the window background, like Clipr
        Content = _root;
        _root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(84) });
        _root.ColumnDefinitions.Add(new ColumnDefinition());
        _root.Children.Add(_rail);
        Grid.SetColumn(_content, 1);
        _root.Children.Add(_content);
        _label.Child = _labelText;
        _label.RenderTransform = _labelMove;
        Grid.SetColumn(_label, 1);
        _root.Children.Add(_label);
        Grid.SetColumnSpan(_fade, 2);
        _root.Children.Add(_fade);
        Grid.SetColumnSpan(_overlay, 2);
        _root.Children.Add(_overlay);

        SourceInitialized += (_, _) =>
        {
            var h = new WindowInteropHelper(this).Handle;
            Native.SetDarkFrame(h, Theme.Dark);
            Native.SetRoundCorners(h);
        };
        StateChanged += (_, _) => _root.Margin = WindowState == WindowState.Maximized ? new Thickness(7) : new Thickness(0);
        Theme.Changed += OnThemeChanged;
        Closed += (_, _) => Theme.Changed -= OnThemeChanged;
        PreviewKeyDown += (_, e) =>
        {
            if (Keyboard.FocusedElement is TextBox) return;
            int pos = Array.IndexOf(RailOrder, _current);
            if (e.Key == Key.Down && pos < RailOrder.Length - 1) { Navigate(RailOrder[pos + 1]); e.Handled = true; }
            else if (e.Key == Key.Up && pos > 0) { Navigate(RailOrder[pos - 1]); e.Handled = true; }
        };

        BuildAll();
        _root.Opacity = 0;
        Loaded += (_, _) =>
        {
            Ui.Animate(_root, OpacityProperty, 1, 300, Ui.Out, 0, 0);
            Navigate(startPage >= 0 ? startPage : 0, animate: false);
        };
    }

    private void OnThemeChanged()
    {
        try
        {
            CrossFade(Rebuild);
            var h = new WindowInteropHelper(this).Handle;
            if (h != IntPtr.Zero) Native.SetDarkFrame(h, Theme.Dark);
        }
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

    public void Refresh() => CrossFade(Rebuild);

    /// <summary>Rebuilds everything with the current palette, staying where the user is.</summary>
    public void Rebuild()
    {
        double offset = _scroll.VerticalOffset;
        BuildAll();
        if (_current >= 0)
        {
            ShowPage(_current);
            PlaceKnob(false);
            _scroll.ScrollToVerticalOffset(offset);
        }
    }

    private void BuildAll()
    {
        Background = Ui.Brush("Bg");
        BuildRail();
        BuildContent();
        _label.Background = Ui.Brush("Elevated");
        _labelText.Foreground = Ui.Brush("Text");
        _label.Effect = new DropShadowEffect { BlurRadius = 14, ShadowDepth = 3, Opacity = Theme.Dark ? 0.4 : 0.15, Color = Colors.Black };
    }

    // ======================================================================
    // Rail (Clipr's menu)
    // ======================================================================

    private void BuildRail()
    {
        _rail.Children.Clear();
        _rail.RowDefinitions.Clear();
        _navItems.Clear();
        _rail.Margin = new Thickness(0, 0, 0, 18);
        _rail.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        _rail.RowDefinitions.Add(new RowDefinition());

        var logo = Ui.Logo(30);
        logo.HorizontalAlignment = HorizontalAlignment.Center;
        logo.Margin = new Thickness(0, 20, 0, 22);
        logo.ToolTip = "PurpleOS " + Installer.Version;
        _rail.Children.Add(logo);

        // the raised knob under the selected icon
        var knob = new Grid { Width = ItemSize, Height = ItemSize, VerticalAlignment = VerticalAlignment.Top, HorizontalAlignment = HorizontalAlignment.Center, IsHitTestVisible = false, RenderTransform = _knobMove };
        knob.Effect = new DropShadowEffect { BlurRadius = 14, ShadowDepth = 3, Opacity = Theme.Dark ? 0.55 : 0.18, Color = Colors.Black };
        knob.Children.Add(new System.Windows.Shapes.Ellipse { Fill = Ui.Brush("Elevated") });
        knob.Children.Add(new System.Windows.Shapes.Ellipse
        {
            Fill = new LinearGradientBrush(Color.FromArgb(Theme.Dark ? (byte)0x2E : (byte)0x00, 255, 255, 255), Color.FromArgb(0, 255, 255, 255), 90),
            Stroke = new LinearGradientBrush(Color.FromArgb(Theme.Dark ? (byte)0x40 : (byte)0x18, Theme.Dark ? (byte)255 : (byte)0, Theme.Dark ? (byte)255 : (byte)0, Theme.Dark ? (byte)255 : (byte)0), Color.FromArgb(0x08, 255, 255, 255), 90),
            StrokeThickness = 1,
        });
        // a small accent dot inside the knob
        var list = new StackPanel();
        var layers = new Grid();
        layers.Children.Add(knob);
        layers.Children.Add(list);

        foreach (int page in RailOrder)
        {
            var p = PagesList[page];
            var icon = new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse(p.Glyph), Width = 19, Height = 19, Stretch = Stretch.Uniform,
                Stroke = Ui.Brush("SubText"), StrokeThickness = 1.8, StrokeLineJoin = PenLineJoin.Round,
                StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round,
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
                RenderTransformOrigin = new Point(0.5, 0.5), RenderTransform = new ScaleTransform(1, 1),
            };
            var item = new Grid { Width = ItemSize, Height = ItemSize, Margin = new Thickness(0, 0, 0, ItemStep - ItemSize), Background = Brushes.Transparent, Cursor = Cursors.Hand };
            item.Children.Add(icon);
            int k = page;
            item.MouseEnter += (_, _) =>
            {
                var st = (ScaleTransform)icon.RenderTransform;
                Ui.Animate(st, ScaleTransform.ScaleXProperty, 1.12, 200, new BackEase { Amplitude = 0.5, EasingMode = EasingMode.EaseOut });
                Ui.Animate(st, ScaleTransform.ScaleYProperty, 1.12, 200, new BackEase { Amplitude = 0.5, EasingMode = EasingMode.EaseOut });
                icon.Stroke = Ui.Brush("Text");
                ShowLabel(item, p.Name);
            };
            item.MouseLeave += (_, _) =>
            {
                var st = (ScaleTransform)icon.RenderTransform;
                Ui.Animate(st, ScaleTransform.ScaleXProperty, 1, 250);
                Ui.Animate(st, ScaleTransform.ScaleYProperty, 1, 250);
                if (k != _current) icon.Stroke = Ui.Brush("SubText");
                HideLabel();
            };
            item.MouseLeftButtonUp += (_, _) => Navigate(k);
            WindowChrome.SetIsHitTestVisibleInChrome(item, true);
            list.Children.Add(item);
            _navItems.Add((page, item, icon));
        }
        if (list.Children.Count > 0) ((FrameworkElement)list.Children[^1]).Margin = new Thickness(0);

        var pill = new Border
        {
            Width = ItemSize + 14, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Top,
            CornerRadius = new CornerRadius((ItemSize + 14) / 2), Padding = new Thickness(7, 7, 7, 7),
            Background = Ui.Brush("Card"),
            BorderBrush = new SolidColorBrush(Theme.Dark ? Color.FromArgb(0x1C, 255, 255, 255) : Color.FromArgb(0x14, 0, 0, 0)), BorderThickness = new Thickness(1),
            Effect = new DropShadowEffect { BlurRadius = 22, ShadowDepth = 4, Opacity = Theme.Dark ? 0.35 : 0.1, Color = Colors.Black },
            Child = layers,
        };
        var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Hidden, Content = pill, Focusable = false };
        Grid.SetRow(scroll, 1);
        _rail.Children.Add(scroll);
    }

    private void PlaceKnob(bool animate)
    {
        int pos = Array.IndexOf(RailOrder, _current);
        if (pos < 0) return;
        double y = pos * ItemStep;
        if (animate) Ui.Animate(_knobMove, TranslateTransform.YProperty, y, 380, new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.35 });
        else { _knobMove.BeginAnimation(TranslateTransform.YProperty, null); _knobMove.Y = y; }
        foreach (var (page, _, icon) in _navItems)
            icon.Stroke = Ui.Brush(page == _current ? "Text" : "SubText");
    }

    /// <summary>The page name slides out of the rail on hover, like in Clipr.</summary>
    private void ShowLabel(FrameworkElement item, string name)
    {
        _labelText.Text = name;
        try
        {
            var center = item.TranslatePoint(new Point(0, item.ActualHeight / 2), _root);
            _label.Margin = new Thickness(-4, Math.Round(center.Y - 15), 0, 0);
        }
        catch { return; }
        Ui.Animate(_label, OpacityProperty, 1, 160, Ui.Out);
        Ui.Animate(_labelMove, TranslateTransform.XProperty, 0, 300, Ui.Back);
    }

    private void HideLabel()
    {
        Ui.Animate(_label, OpacityProperty, 0, 140, Ui.Out);
        Ui.Animate(_labelMove, TranslateTransform.XProperty, -10, 200, Ui.Out);
    }

    // ======================================================================
    // Content
    // ======================================================================

    private void BuildContent()
    {
        _content.Children.Clear();
        // soft accent glow, follows the chosen color (like Clipr)
        var a = Theme.Accent;
        _content.Children.Add(new System.Windows.Shapes.Ellipse
        {
            Width = 760, Height = 560, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(0, -300, -300, 0), IsHitTestVisible = false,
            Fill = new RadialGradientBrush(Color.FromArgb(Theme.Dark ? (byte)0x30 : (byte)0x22, a.R, a.G, a.B), Color.FromArgb(0, a.R, a.G, a.B)),
        });
        if (_scroll.Parent is Panel old) old.Children.Remove(_scroll);
        _scroll.Content = null;
        _pageHost.Content = null;
        _pageHost.MaxWidth = 820;
        _pageHost.HorizontalAlignment = HorizontalAlignment.Left;
        _pageHost.Margin = new Thickness(20, 48, 36, 40);
        _scroll.Content = _pageHost;
        _content.Children.Add(_scroll);

        _captions.Children.Clear();
        _captions.Children.Add(Caption("M5,12 L19,12", () => WindowState = WindowState.Minimized));
        _captions.Children.Add(Caption("M6,6 L18,6 L18,18 L6,18 Z", () => WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized));
        _captions.Children.Add(Caption("M6,6 L18,18 M18,6 L6,18", Close));
        if (_captions.Parent is Panel p) p.Children.Remove(_captions);
        _content.Children.Add(_captions);
    }

    private Button Caption(string glyph, Action click)
    {
        var b = new Button { Style = Ui.Style("CaptionButton"), Foreground = Ui.Brush("SubText") };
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

    private static readonly IEasingFunction PageEase = new QuinticEase { EasingMode = EasingMode.EaseOut };

    /// <summary>Shows a page: the knob glides to its icon, the page fades in from slightly below.</summary>
    public void Navigate(int index, bool animate = true, FrameworkElement? from = null)
    {
        if (index < 0 || index >= PagesList.Length) index = 0;
        if (index == _current && _pageHost.Content != null) return;
        _current = index;
        PlaceKnob(animate);
        ShowPage(index);
        _scroll.ScrollToTop();
        if (!animate || !Ui.AnimationsEnabled) { _pageHost.Opacity = 1; return; }
        var move = new TranslateTransform(0, 14);
        _pageHost.RenderTransform = move;
        Ui.Animate(_pageHost, OpacityProperty, 1, 240, Ui.Out, 0, 0);
        Ui.Animate(move, TranslateTransform.YProperty, 0, 380, PageEase, 0, 14);
    }

    /// <summary>Back to the first page.</summary>
    public void GoHome() => Navigate(0);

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
