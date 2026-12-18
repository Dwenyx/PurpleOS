using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using PurpleOS.UI;

namespace PurpleOS.Shell;

/// <summary>
/// The PurpleOS Dock: a glass bar at the bottom of the screen. Icons grow smoothly as the mouse passes over
/// them (switchable), open apps have a dot, a click opens or brings the app to the front.
/// </summary>
public sealed class DockWindow : Window
{
    private enum Kind { Start, Purple, App, Running, Trash, Separator }

    private sealed class Item
    {
        public Kind Kind;
        public string Name = "";
        public string? Path;       // shortcut or exe
        public string? Exe;        // lower-case exe path (to match open windows)
        public Grid Root = null!;
        public FrameworkElement Icon = null!;
        public Border Dot = null!;
        public Border Label = null!;
        public TranslateTransform Bounce = new();
        public double Scale = 1, Target = 1, Center;
        public bool Pinned;
    }

    private const double Max = 1.75;   // magnification at the cursor
    private const double Pad = 9;      // inside the glass
    private const double Gap = 8;      // between icons
    private const double SepWidth = 15;
    private const double Bottom = 8;   // space under the Dock

    private readonly ShellService _svc;
    private readonly Grid _root = new();
    private readonly Grid _area = new() { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom };
    private readonly Border _glass;
    private readonly StackPanel _panel = new() { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Bottom, HorizontalAlignment = HorizontalAlignment.Center };
    private readonly TranslateTransform _slide = new();
    private readonly List<Item> _items = new();
    private AppBar? _bar;
    private bool _hover, _rendering, _hidden, _closing;
    private double _base = 52;
    private int _lastAppCount = -1;

    public DockWindow(ShellService svc)
    {
        _svc = svc;
        Title = "PurpleOS Dock";
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ShowInTaskbar = false;
        Topmost = true;
        ShowActivated = false;
        ResizeMode = ResizeMode.NoResize;
        Width = 600; Height = 200; Left = -10000; Top = -10000;
        FontFamily = Ui.Font("UiFont");

        _glass = new Border { CornerRadius = new CornerRadius(26), BorderThickness = new Thickness(1), VerticalAlignment = VerticalAlignment.Bottom };
        _area.Children.Add(_glass);
        _panel.Margin = new Thickness(Pad, 0, Pad, Pad);
        _area.Children.Add(_panel);
        _area.Margin = new Thickness(0, 0, 0, Bottom);
        _area.RenderTransform = _slide;
        _root.Children.Add(_area);
        Content = _root;

        _area.MouseEnter += (_, _) => { _hover = true; StartRendering(); };
        _area.MouseLeave += (_, _) => { _hover = false; StartRendering(); };
        _area.MouseMove += (_, _) => StartRendering();
        _panel.SizeChanged += (_, _) => _glass.Width = _panel.ActualWidth + Pad * 2;

        SourceInitialized += (_, _) =>
        {
            Glass.MakeToolWindow(this);
            _bar = new AppBar(new WindowInteropHelper(this).Handle);
        };
        Loaded += (_, _) =>
        {
            Rebuild();
            if (Ui.AnimationsEnabled) Ui.Animate(_slide, TranslateTransform.YProperty, 0, 600, Ui.Back, 100, 140);
        };
        svc.RunningChanged += OnRunning;
        Closed += (_, _) => { svc.RunningChanged -= OnRunning; _bar?.Dispose(); StopRendering(); };
    }

    private void OnRunning() => Rebuild();

    public void CloseDock()
    {
        if (_closing) return;
        _closing = true;
        _bar?.Dispose();
        if (!Ui.AnimationsEnabled || !IsLoaded) { Close(); return; }
        Ui.Animate(_slide, TranslateTransform.YProperty, 160, 320, Ui.Out, 0, null, Close);
    }

    /// <summary>Slides away while a full-screen app (game, video) is in front.</summary>
    public void SetHidden(bool hidden)
    {
        if (hidden == _hidden) return;
        _hidden = hidden;
        if (hidden) { Ui.Animate(_slide, TranslateTransform.YProperty, 160, 280, Ui.Out, 0, null, () => { if (_hidden) Visibility = Visibility.Hidden; }); }
        else { Visibility = Visibility.Visible; Ui.Animate(_slide, TranslateTransform.YProperty, 0, 420, Ui.Back); }
    }

    // ---------------- Build ----------------

    public void Rebuild()
    {
        if (_closing) return;
        _base = Math.Clamp(_svc.Settings.DockSize, 36, 80);
        _glass.Background = Glass.Fill();
        _glass.BorderBrush = Glass.Edge();
        _glass.Height = _base + Pad * 2;
        _glass.CornerRadius = new CornerRadius(Math.Round(_base * 0.42 + Pad));

        var old = _items.Where(i => i.Path != null).ToDictionary(i => i.Kind + "|" + i.Path, i => i.Scale);
        _items.Clear();
        _panel.Children.Clear();

        Add(new Item { Kind = Kind.Start, Name = "Démarrer" });
        Add(new Item { Kind = Kind.Purple, Name = "PurpleOS" });
        var pinnedExes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var p in _svc.DockApps())
        {
            var exe = ShellService.TargetOf(p);
            if (exe != null) pinnedExes.Add(exe);
            Add(new Item { Kind = Kind.App, Name = System.IO.Path.GetFileNameWithoutExtension(p), Path = p, Exe = exe, Pinned = true });
        }
        var running = _svc.Running.Keys.Where(e => !pinnedExes.Contains(e)).ToList();
        if (running.Count > 0)
        {
            Add(new Item { Kind = Kind.Separator });
            foreach (var exe in running)
                Add(new Item { Kind = Kind.Running, Name = ShellService.AppName(exe) ?? "", Path = exe, Exe = exe });
        }
        Add(new Item { Kind = Kind.Separator });
        Add(new Item { Kind = Kind.Trash, Name = "Corbeille" });
        int apps = _items.Count(i => i.Kind is Kind.App or Kind.Running);
        if (apps != _lastAppCount) { _lastAppCount = apps; Log.Write($"Dock: {apps} app icons"); }

        foreach (var it in _items)
            if (it.Path != null && old.TryGetValue(it.Kind + "|" + it.Path, out var sc)) { it.Scale = sc; Apply(it); }
        UpdateDots();
        Resize();
        StartRendering();
    }

    private void Add(Item it)
    {
        _items.Add(it);
        if (it.Kind == Kind.Separator)
        {
            it.Root = new Grid { Width = SepWidth, Height = _base, VerticalAlignment = VerticalAlignment.Bottom };
            it.Root.Children.Add(new Border { Width = 1, Height = _base * 0.78, Background = Glass.SubText, Opacity = 0.5, VerticalAlignment = VerticalAlignment.Center });
            it.Icon = it.Root;
            it.Dot = new Border();
            it.Label = new Border();
            _panel.Children.Add(it.Root);
            return;
        }

        it.Icon = MakeIcon(it);
        it.Icon.Width = it.Icon.Height = _base;
        it.Icon.RenderTransform = it.Bounce;
        it.Dot = new Border { Width = 4, Height = 4, CornerRadius = new CornerRadius(2), Background = Glass.Text, Opacity = 0, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 3, 0, 0) };

        var text = new TextBlock { Text = it.Name, Foreground = Glass.Text, FontSize = 12.5, Margin = new Thickness(10, 4, 10, 5) };
        it.Label = Glass.Panel(text, 9, new Thickness(0), 1.2);
        it.Label.HorizontalAlignment = HorizontalAlignment.Center;
        it.Label.VerticalAlignment = VerticalAlignment.Bottom;
        it.Label.Opacity = 0;
        it.Label.IsHitTestVisible = false;

        var column = new StackPanel { VerticalAlignment = VerticalAlignment.Bottom };
        column.Children.Add(it.Icon);
        column.Children.Add(it.Dot);
        it.Root = new Grid { Width = _base + Gap, VerticalAlignment = VerticalAlignment.Bottom, Background = Brushes.Transparent, Margin = new Thickness(0, 0, 0, -7) };
        it.Root.Children.Add(column);
        // the name floats above the icon (outside the Dock), like on a Mac
        var canvas = new Canvas { IsHitTestVisible = false, VerticalAlignment = VerticalAlignment.Top, HorizontalAlignment = HorizontalAlignment.Center, Width = 0, Height = 0 };
        canvas.Children.Add(it.Label);
        it.Root.Children.Add(canvas);
        it.Label.Loaded += (_, _) => PlaceLabel(it);

        it.Root.Cursor = Cursors.Hand;
        it.Root.MouseEnter += (_, _) => { PlaceLabel(it); Ui.Animate(it.Label, OpacityProperty, 1, 120); };
        it.Root.MouseLeave += (_, _) => Ui.Animate(it.Label, OpacityProperty, 0, 120);
        it.Root.MouseLeftButtonDown += (_, e) => e.Handled = true;
        it.Root.MouseLeftButtonUp += (_, e) => { e.Handled = true; Click(it); };
        it.Root.MouseRightButtonUp += (_, e) => { e.Handled = true; Menu(it); };
        _panel.Children.Add(it.Root);
    }

    private void PlaceLabel(Item it)
    {
        it.Label.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        var size = it.Label.DesiredSize;
        Canvas.SetLeft(it.Label, -size.Width / 2);
        Canvas.SetTop(it.Label, -size.Height - 10);
    }

    private FrameworkElement MakeIcon(Item it)
    {
        switch (it.Kind)
        {
            case Kind.Start:
                return Ui.Tile("M5,5 L10,5 L10,10 L5,10 Z M14,5 L19,5 L19,10 L14,10 Z M5,14 L10,14 L10,19 L5,19 Z M14,14 L19,14 L19,19 L14,19 Z", "#BF5AF2", "#5E5CE6", 64);
            case Kind.Purple:
                return new Image { Source = new BitmapImage(new Uri("pack://application:,,,/Assets/logo-1024.png")), Stretch = Stretch.Uniform };
            case Kind.Trash:
                return Ui.Tile("M5,7 L19,7 M9,7 L9,4.5 L15,4.5 L15,7 M7,7 L8,20 L16,20 L17,7 M10,11 L10,16 M14,11 L14,16", "#AEAEB2", "#636366", 64);
            default:
                var src = it.Path != null ? ShellIcon.Get(it.Path, 128) : null;
                if (src == null) return Ui.Tile("M5,5 L19,5 L19,19 L5,19 Z", "#8E8E93", "#48484A", 64);
                var img = new Image { Source = src, Stretch = Stretch.Uniform };
                RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
                return img;
        }
    }

    // ---------------- Size & position ----------------

    private double BaseWidth(Item it) => it.Kind == Kind.Separator ? SepWidth : _base + Gap;

    private void Resize()
    {
        double total = _items.Sum(BaseWidth) + Pad * 2;
        double w = total + _base * (Max - 1) * 3 + 80;
        double h = _base * Max + Pad * 2 + Bottom + 60;
        double dpi = Glass.Dpi(this);
        var screen = System.Windows.Forms.Screen.PrimaryScreen!.Bounds;
        int pw = (int)Math.Ceiling(w * dpi), ph = (int)Math.Ceiling(h * dpi);
        Width = w; Height = h;
        Glass.Place(this, screen.Left + (screen.Width - pw) / 2, screen.Bottom - ph, pw, ph);
        _bar?.Reserve(Win32.ABE_BOTTOM, (int)Math.Ceiling((_base + Pad * 2 + Bottom + 6) * dpi));

        // centers in the resting layout: the magnification follows these, so it never wobbles
        double x = (w - total) / 2 + Pad;
        foreach (var it in _items) { it.Center = x + BaseWidth(it) / 2; x += BaseWidth(it); }
    }

    // ---------------- Magnification ----------------

    private void StartRendering()
    {
        if (_rendering) return;
        _rendering = true;
        CompositionTarget.Rendering += OnFrame;
    }

    private void StopRendering()
    {
        if (!_rendering) return;
        _rendering = false;
        CompositionTarget.Rendering -= OnFrame;
    }

    private void OnFrame(object? sender, EventArgs e)
    {
        bool magnify = _svc.Settings.DockMagnify && _hover;
        double mx = magnify ? Mouse.GetPosition(this).X : 0;
        double range = _base * 3.0;
        bool moving = false;
        foreach (var it in _items)
        {
            if (it.Kind == Kind.Separator) continue;
            double target = 1;
            if (magnify)
            {
                double d = Math.Abs(mx - it.Center);
                if (d < range) target = 1 + (Max - 1) * (Math.Cos(Math.PI * d / range) + 1) / 2;
            }
            it.Target = target;
            double next = Ui.AnimationsEnabled ? it.Scale + (target - it.Scale) * 0.26 : target;
            if (Math.Abs(next - target) < 0.002) next = target;
            if (next != it.Scale) { it.Scale = next; Apply(it); moving = true; }
        }
        if (!moving && !_hover) StopRendering();
    }

    private void Apply(Item it)
    {
        if (it.Kind == Kind.Separator) return;
        double size = _base * it.Scale;
        it.Icon.Width = it.Icon.Height = size;
        it.Root.Width = size + Gap;
    }

    private void UpdateDots()
    {
        foreach (var it in _items)
        {
            bool open = it.Kind == Kind.Purple
                || (it.Exe != null && _svc.Running.ContainsKey(it.Exe));
            it.Dot.Opacity = open ? 0.9 : 0;
        }
    }

    // ---------------- Actions ----------------

    private void Click(Item it)
    {
        switch (it.Kind)
        {
            case Kind.Start:
                Win32.PressKey(Win32.VK_LWIN);
                return;
            case Kind.Purple:
                ((App)Application.Current).ShowMain();
                return;
            case Kind.Trash:
                ShellService.Launch("explorer.exe", "shell:RecycleBinFolder");
                return;
        }
        if (it.Exe != null && _svc.Running.TryGetValue(it.Exe, out var wins) && wins.Count > 0)
        {
            ShellService.Activate(wins);
            return;
        }
        if (it.Path != null)
        {
            BounceIcon(it);
            ShellService.Launch(it.Path);
        }
    }

    /// <summary>The icon hops while the app starts, like on a Mac.</summary>
    private void BounceIcon(Item it)
    {
        if (!Ui.AnimationsEnabled) return;
        var a = new DoubleAnimationUsingKeyFrames();
        double h = -_base * 0.45;
        for (int i = 0; i < 3; i++)
        {
            a.KeyFrames.Add(new EasingDoubleKeyFrame(h, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(i * 560 + 260)), new QuadraticEase { EasingMode = EasingMode.EaseOut }));
            a.KeyFrames.Add(new EasingDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(i * 560 + 560)), new QuadraticEase { EasingMode = EasingMode.EaseIn }));
        }
        it.Bounce.BeginAnimation(TranslateTransform.YProperty, a);
    }

    private void Menu(Item it)
    {
        var menu = new ContextMenu();
        void AddItem(string text, Action a)
        {
            var mi = new MenuItem { Header = text };
            mi.Click += (_, _) => a();
            menu.Items.Add(mi);
        }
        List<IntPtr>? wins = it.Exe != null && _svc.Running.TryGetValue(it.Exe, out var w) ? w : null;
        switch (it.Kind)
        {
            case Kind.Purple:
                AddItem("Ouvrir PurpleOS", () => ((App)Application.Current).ShowMain());
                AddItem("Réglages du Dock…", () => ((App)Application.Current).ShowMain(UI.MainWindow.DesktopPage));
                menu.Items.Add(new Separator());
                AddItem("Quitter PurpleOS", () => ((App)Application.Current).Quit());
                break;
            case Kind.Start:
                AddItem("Ouvrir Démarrer", () => Win32.PressKey(Win32.VK_LWIN));
                AddItem("Paramètres Windows", () => ShellService.Launch("ms-settings:"));
                break;
            case Kind.Trash:
                AddItem("Ouvrir la Corbeille", () => ShellService.Launch("explorer.exe", "shell:RecycleBinFolder"));
                break;
            default:
                if (wins != null) AddItem("Afficher", () => ShellService.Activate(wins));
                if (it.Path != null) AddItem("Nouvelle fenêtre", () => { BounceIcon(it); ShellService.Launch(it.Path); });
                menu.Items.Add(new Separator());
                if (it.Pinned)
                {
                    AddItem("Déplacer à gauche", () => _svc.MovePin(it.Path!, -1));
                    AddItem("Déplacer à droite", () => _svc.MovePin(it.Path!, 1));
                    AddItem("Retirer du Dock", () => _svc.Unpin(it.Path!));
                }
                else if (it.Path != null) AddItem("Garder dans le Dock", () => _svc.Pin(it.Path));
                if (wins != null)
                {
                    menu.Items.Add(new Separator());
                    AddItem("Quitter", () => ShellService.CloseAll(wins));
                }
                break;
        }
        menu.PlacementTarget = it.Root;
        menu.Placement = System.Windows.Controls.Primitives.PlacementMode.Top;
        menu.IsOpen = true;
    }
}
