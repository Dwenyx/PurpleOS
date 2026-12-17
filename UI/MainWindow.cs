using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Shell;

namespace Purple.UI;

/// <summary>
/// The main window, laid out like the iPad Settings app: a frosted sidebar with colored icons on the
/// left, the selected page on the right, over a soft colored "aura" that follows the accent color.
/// </summary>
public sealed class MainWindow : Window
{
    public sealed record PageDef(string Name, string Glyph, string From, string To, Func<MainWindow, FrameworkElement> Build, int Group);

    public static readonly PageDef[] PagesList =
    {
        new("Accueil", "M3,10.5 L12,3.5 L21,10.5 L21,20 L14.5,20 L14.5,14 L9.5,14 L9.5,20 L3,20 Z", "#0A84FF", "#5E5CE6", Pages.Home, 0),
        new("Apparence", "M12,7 A5,5 0 1 1 11.99,7 Z M12,2 L12,3.5 M12,20.5 L12,22 M2,12 L3.5,12 M20.5,12 L22,12 M4.9,4.9 L6,6 M18,18 L19.1,19.1 M4.9,19.1 L6,18 M18,6 L19.1,4.9", "#0A84FF", "#64D2FF", Pages.Appearance, 1),
        new("Fond d'écran", "M4,5 L20,5 L20,19 L4,19 Z M4,15 L9,10 L14,15 M13,14 L16,11 L20,15 M15.5,8 L15.6,8", "#32ADE6", "#5E5CE6", Pages.Wallpaper, 1),
        new("Barre des tâches", "M3,16 L21,16 L21,20 L3,20 Z M7,18 L7.1,18 M11,18 L13,18 M16.9,18 L17,18 M6,5 L18,5 L18,12 L6,12 Z", "#8E8E93", "#636366", Pages.Taskbar, 1),
        new("Explorateur", "M3,7 L9,7 L11,9 L21,9 L21,19 L3,19 Z", "#FF9F0A", "#FFCC00", Pages.Explorer, 1),
        new("Performances", "M13,2 L5,13.5 L11.5,13.5 L10.5,22 L19,10 L12.5,10 Z", "#30D158", "#28A745", Pages.Performance, 2),
        new("Confidentialité", "M12,3 L19,6 L19,11.5 C19,16 16,19.5 12,21 C8,19.5 5,16 5,11.5 L5,6 Z M9,12 L11,14 L15,10", "#0A84FF", "#0040DD", Pages.Privacy, 2),
        new("Bibliothèque", "M12,4 L12,15 M7.5,10.5 L12,15 L16.5,10.5 M5,19 L19,19", "#FF375F", "#FF9F0A", Pages.Library, 3),
        new("Réglages de Purple", "M12,8.5 A3.5,3.5 0 1 1 11.99,8.5 Z M12,2.5 L12,5 M12,19 L12,21.5 M2.5,12 L5,12 M19,12 L21.5,12 M5.3,5.3 L7,7 M17,17 L18.7,18.7 M5.3,18.7 L7,17 M17,7 L18.7,5.3", "#8E8E93", "#48484A", Pages.PurpleSettings, 4),
    };

    public AppSettings Settings { get; }
    private readonly Grid _root = new();
    private readonly Grid _aura = new() { IsHitTestVisible = false, ClipToBounds = true };
    private readonly StackPanel _nav = new();
    private readonly ContentControl _pageHost = new() { Focusable = false };
    private readonly ScrollViewer _scroll = new() { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Focusable = false };
    private readonly Grid _overlay = new();
    private readonly StackPanel _captions = new() { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 10, 12, 0) };
    private Border? _restartBanner;
    private int _current = -1;
    private bool _glass;

    public MainWindow(AppSettings settings, int startPage = 0)
    {
        Settings = settings;
        Title = "Purple";
        Width = 1140; Height = 760; MinWidth = 960; MinHeight = 620;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        FontFamily = Ui.Font("UiFont");
        UseLayoutRounding = true;
        Icon = System.Windows.Media.Imaging.BitmapFrame.Create(new Uri("pack://application:,,,/Assets/Purple.ico"));
        _glass = settings.Glass && Native.SupportsBackdrop;
        WindowChrome.SetWindowChrome(this, new WindowChrome
        {
            CaptionHeight = 52, ResizeBorderThickness = new Thickness(6), CornerRadius = new CornerRadius(0),
            GlassFrameThickness = _glass ? new Thickness(-1) : new Thickness(0),
            UseAeroCaptionButtons = _glass, // the real Windows 11 buttons (snap layouts) over the glass
        });
        Background = _glass ? Brushes.Transparent : Ui.Brush("Bg");
        Content = _root;
        SourceInitialized += (_, _) => StyleFrame();
        StateChanged += (_, _) => _root.Margin = WindowState == WindowState.Maximized ? new Thickness(7) : new Thickness(0);
        Theme.Changed += OnThemeChanged;
        Closed += (_, _) => Theme.Changed -= OnThemeChanged;
        Build();
        Loaded += (_, _) => Navigate(startPage);
        PreviewKeyDown += (_, e) =>
        {
            // Ctrl+1..9 jumps to a page
            if (Keyboard.Modifiers == ModifierKeys.Control && e.Key >= Key.D1 && e.Key <= Key.D9)
            {
                int i = e.Key - Key.D1;
                if (i < PagesList.Length) { Navigate(i); e.Handled = true; }
            }
        };
    }

    private void StyleFrame()
    {
        var h = new WindowInteropHelper(this).Handle;
        Native.SetDarkFrame(h, Theme.Dark);
        Native.SetRoundCorners(h);
        if (_glass)
        {
            HwndSource.FromHwnd(h).CompositionTarget.BackgroundColor = Colors.Transparent;
            if (!Native.SetBackdrop(h, 3 /* acrylic: frosted glass */))
            {
                // no backdrop after all: fall back to a solid window
                _glass = false;
                Theme.GlassActive = false;
                Background = Ui.Brush("Bg");
                var chrome = WindowChrome.GetWindowChrome(this);
                chrome.GlassFrameThickness = new Thickness(0);
                chrome.UseAeroCaptionButtons = false;
                Rebuild();
            }
        }
    }

    private void OnThemeChanged()
    {
        try
        {
            Native.SetDarkFrame(new WindowInteropHelper(this).Handle, Theme.Dark);
            if (!_glass) Background = Ui.Brush("Bg");
            Rebuild();
        }
        catch (Exception ex) { Log.Write("Theme change: " + ex); }
    }

    /// <summary>Rebuilds every part of the window with the current palette, staying on the same page.</summary>
    public void Rebuild()
    {
        int page = Math.Max(0, _current);
        double offset = _scroll.VerticalOffset;
        Build();
        _current = -1;
        Navigate(page, animate: false);
        _scroll.ScrollToVerticalOffset(offset);
    }

    private void Build()
    {
        Theme.GlassActive = _glass;
        // these parts are reused: take them out of the previous layout first
        Detach(_scroll); Detach(_captions); Detach(_nav); Detach(_overlay); Detach(_aura);
        _root.Children.Clear();
        _root.ColumnDefinitions.Clear();
        _root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(292) });
        _root.ColumnDefinitions.Add(new ColumnDefinition());

        // ---- the aura: soft colored light behind everything ----
        BuildPurple();
        Grid.SetColumnSpan(_aura, 2);
        _root.Children.Add(_aura);

        // ---- sidebar ----
        var side = new Border
        {
            Margin = new Thickness(12, 12, 6, 12),
            CornerRadius = new CornerRadius(26),
            Background = Ui.Brush(_glass ? "Sidebar" : "Card"),
            BorderBrush = Ui.Brush("Edge"),
            BorderThickness = new Thickness(Theme.Dark ? 0.6 : 1),
            Padding = new Thickness(10, 18, 10, 14),
            Effect = new DropShadowEffect { BlurRadius = 30, ShadowDepth = 6, Direction = 270, Opacity = Theme.Dark ? 0.45 : 0.10, Color = Colors.Black },
        };
        var sideStack = new DockPanel();
        var header = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(8, 22, 0, 22) };
        WindowChrome.SetIsHitTestVisibleInChrome(header, false);
        header.Children.Add(Ui.Logo(40));
        var names = new StackPanel { Margin = new Thickness(12, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        names.Children.Add(Ui.Text("Purple", 23, "Text", FontWeights.Bold, true));
        names.Children.Add(Ui.Text("Ton Windows, à ta façon", 12.5, "SubText"));
        header.Children.Add(names);
        DockPanel.SetDock(header, Dock.Top);
        sideStack.Children.Add(header);

        var version = Ui.Text("Version " + Installer.Version, 11.5, "Tertiary");
        version.Margin = new Thickness(12, 8, 0, 0);
        DockPanel.SetDock(version, Dock.Bottom);
        sideStack.Children.Add(version);

        _nav.Children.Clear();
        int lastGroup = -1;
        for (int i = 0; i < PagesList.Length; i++)
        {
            var p = PagesList[i];
            if (lastGroup != -1 && p.Group != lastGroup) _nav.Children.Add(new Border { Height = 14 });
            lastGroup = p.Group;
            _nav.Children.Add(NavRow(i));
        }
        var navScroll = new ScrollViewer { Content = _nav, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false };
        sideStack.Children.Add(navScroll);
        side.Child = sideStack;
        _root.Children.Add(side);

        // ---- content ----
        var content = new Grid();
        Grid.SetColumn(content, 1);
        _pageHost.MaxWidth = 900;
        _pageHost.Margin = new Thickness(34, 58, 40, 40);
        _pageHost.HorizontalAlignment = HorizontalAlignment.Stretch;
        _scroll.Content = _pageHost;
        content.Children.Add(_scroll);

        // our own window buttons, only when the real ones are not there
        _captions.Children.Clear();
        if (!_glass)
        {
            _captions.Children.Add(Caption("M5,12 L19,12", () => WindowState = WindowState.Minimized));
            _captions.Children.Add(Caption("M6,6 L18,6 L18,18 L6,18 Z", () => WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized));
            _captions.Children.Add(Caption("M6,6 L18,18 M18,6 L6,18", Close));
            content.Children.Add(_captions);
        }
        _root.Children.Add(content);

        // the overlay keeps its island / banner across a rebuild (theme change right after a change)
        Grid.SetColumnSpan(_overlay, 2);
        _root.Children.Add(_overlay);
    }

    private static void Detach(FrameworkElement el)
    {
        switch (el.Parent)
        {
            case Panel p: p.Children.Remove(el); break;
            case ContentControl c: c.Content = null; break;
            case Decorator d: d.Child = null; break;
        }
    }

    private Button Caption(string glyph, Action click)
    {
        var b = new Button { Style = Ui.Style("CaptionButton") };
        var icon = Ui.Icon(glyph, 11, null, 1.6);
        icon.SetBinding(System.Windows.Shapes.Shape.StrokeProperty, new System.Windows.Data.Binding("Foreground") { Source = b });
        b.Content = icon;
        b.Click += (_, _) => click();
        WindowChrome.SetIsHitTestVisibleInChrome(b, true);
        return b;
    }

    private void BuildPurple()
    {
        _aura.Children.Clear();
        _aura.Children.Add(new Border { Background = Ui.Brush(_glass ? "Bg2" : "Bg"), Opacity = _glass ? (Theme.Dark ? 0.55 : 0.45) : 1 });
        var a = Theme.Accent;
        // complementary hues around the accent
        var c2 = Shift(a, 0.18);
        var c3 = Shift(a, -0.22);
        byte alpha = Theme.Dark ? (byte)0x55 : (byte)0x4A;
        _aura.Children.Add(Blob(a, alpha, HorizontalAlignment.Right, VerticalAlignment.Top, 900, new Thickness(0, -420, -300, 0)));
        _aura.Children.Add(Blob(c2, (byte)(alpha * 0.8), HorizontalAlignment.Right, VerticalAlignment.Bottom, 760, new Thickness(0, 0, -260, -380)));
        _aura.Children.Add(Blob(c3, (byte)(alpha * 0.7), HorizontalAlignment.Left, VerticalAlignment.Bottom, 700, new Thickness(-300, 0, 0, -360)));
    }

    private static FrameworkElement Blob(Color c, byte alpha, HorizontalAlignment h, VerticalAlignment v, double size, Thickness margin)
    {
        var brush = new RadialGradientBrush();
        brush.GradientStops.Add(new GradientStop(Color.FromArgb(alpha, c.R, c.G, c.B), 0));
        brush.GradientStops.Add(new GradientStop(Color.FromArgb((byte)(alpha / 3), c.R, c.G, c.B), 0.5));
        brush.GradientStops.Add(new GradientStop(Color.FromArgb(0, c.R, c.G, c.B), 1));
        return new System.Windows.Shapes.Ellipse { Width = size, Height = size, Fill = brush, HorizontalAlignment = h, VerticalAlignment = v, Margin = margin };
    }

    /// <summary>Rotates a color's hue (turns: 0..1).</summary>
    private static Color Shift(Color c, double turns)
    {
        System.Drawing.Color d = System.Drawing.Color.FromArgb(c.R, c.G, c.B);
        double h = (d.GetHue() / 360.0 + turns + 1) % 1, s = Math.Max(0.55, d.GetSaturation()), l = Math.Clamp(d.GetBrightness(), 0.45, 0.65);
        double q = l < 0.5 ? l * (1 + s) : l + s - l * s, p = 2 * l - q;
        double F(double t) { t = (t + 1) % 1; return t < 1 / 6.0 ? p + (q - p) * 6 * t : t < 0.5 ? q : t < 2 / 3.0 ? p + (q - p) * (2 / 3.0 - t) * 6 : p; }
        return Color.FromRgb((byte)(F(h + 1 / 3.0) * 255), (byte)(F(h) * 255), (byte)(F(h - 1 / 3.0) * 255));
    }

    private FrameworkElement NavRow(int i)
    {
        var p = PagesList[i];
        bool selected = i == _current;
        var bg = new Border { CornerRadius = new CornerRadius(12), Background = Ui.Brush("Accent"), Opacity = selected ? 1 : 0 };
        var hover = new Border { CornerRadius = new CornerRadius(12), Background = Ui.Brush("Fill"), Opacity = 0 };
        var label = Ui.Text(p.Name, 14.5, selected ? "OnAccent" : "Text", selected ? FontWeights.SemiBold : FontWeights.Normal);
        label.VerticalAlignment = VerticalAlignment.Center;
        label.Margin = new Thickness(12, 0, 0, 0);
        var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(8, 0, 8, 0) };
        row.Children.Add(Ui.Tile(p.Glyph, p.From, p.To, 29));
        row.Children.Add(label);
        var g = new Grid { Height = 44, Margin = new Thickness(0, 1, 0, 1), Cursor = Cursors.Hand, Background = Brushes.Transparent, Tag = i };
        g.Children.Add(hover);
        g.Children.Add(bg);
        g.Children.Add(row);
        g.MouseEnter += (_, _) => { if (_current != i) Ui.Animate(hover, OpacityProperty, 1, 120); };
        g.MouseLeave += (_, _) => Ui.Animate(hover, OpacityProperty, 0, 200);
        g.MouseLeftButtonUp += (_, _) => Navigate(i);
        return g;
    }

    public void Navigate(int index, bool animate = true)
    {
        if (index == _current) return;
        _current = index;
        // redraw the nav rows to move the selection
        int k = 0;
        for (int c = 0; c < _nav.Children.Count; c++)
        {
            if (_nav.Children[c] is Grid g && g.Tag is int)
            {
                // replacing in place throws in WPF: remove, then insert
                _nav.Children.RemoveAt(c);
                _nav.Children.Insert(c, NavRow(k));
                k++;
            }
        }
        FrameworkElement page;
        try { page = PagesList[index].Build(this); }
        catch (Exception ex)
        {
            Log.Write($"Page {PagesList[index].Name}: {ex}");
            page = Ui.Text("Cette page n'a pas pu s'afficher : " + ex.Message, 15, "Red");
        }
        _pageHost.Content = page;
        _scroll.ScrollToTop();
        if (animate) Ui.Enter(_pageHost, 0, 18, 420);
    }

    public void Refresh() => Rebuild();

    // ---------------- Island notification (top, like the Dynamic Island) ----------------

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
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(292, 12, 0, 0),
            Child = row, IsHitTestVisible = false, RenderTransformOrigin = new Point(0.5, 0),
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
        catch (UnauthorizedAccessException)
        {
            Toast("Windows protège ce réglage : change-le dans Paramètres > Personnalisation.", false);
        }
        catch (System.Security.SecurityException)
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
        card.Margin = new Thickness(292, 0, 0, 22);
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

    /// <summary>A modal sheet (iOS style) over the window. onYes runs when confirmed.</summary>
    public void Confirm(string title, string message, string yes, Action onYes, bool destructive = false)
    {
        var dim = new Border { Background = new SolidColorBrush(Color.FromArgb(0x66, 0, 0, 0)) };
        var sp = new StackPanel { Margin = new Thickness(26, 24, 26, 20), Width = 360 };
        var h = Ui.Text(title, 18, "Text", FontWeights.SemiBold, true);
        h.TextAlignment = TextAlignment.Center;
        sp.Children.Add(h);
        var m = Ui.Text(message, 13.5, "SubText");
        m.TextAlignment = TextAlignment.Center;
        m.Margin = new Thickness(0, 8, 0, 20);
        sp.Children.Add(m);
        var buttons = new UniformGrid2();
        var host = new Grid();
        void CloseSheet() => Ui.Animate(host, OpacityProperty, 0, 180, done: () => _overlay.Children.Remove(host));
        var no = Ui.Button("Annuler", "GrayButton", CloseSheet);
        var ok = Ui.Button(yes, destructive ? "DangerButton" : "PrimaryButton", () => { CloseSheet(); onYes(); });
        buttons.Add(no, ok);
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

    /// <summary>Two equal buttons side by side.</summary>
    private sealed class UniformGrid2 : Grid
    {
        public void Add(Button a, Button b)
        {
            ColumnDefinitions.Add(new ColumnDefinition());
            ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10) });
            ColumnDefinitions.Add(new ColumnDefinition());
            a.HorizontalAlignment = HorizontalAlignment.Stretch;
            b.HorizontalAlignment = HorizontalAlignment.Stretch;
            Children.Add(a);
            SetColumn(b, 2);
            Children.Add(b);
        }
    }
}
