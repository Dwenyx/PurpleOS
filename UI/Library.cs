using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Effects;
using Path = System.Windows.Shapes.Path;

namespace PurpleOS.UI;

/// <summary>Download state of one app. Lives outside the page, so a download continues while browsing.</summary>
public sealed class AppJob
{
    public enum State { Unknown, Available, Queued, Working, Installed }
    public string Id { get; }
    public State Current { get; private set; } = State.Unknown;
    public double Progress { get; private set; } = -1;
    public string Detail { get; private set; } = "";
    public event Action? Changed;
    private CancellationTokenSource? _cts;

    private static readonly SemaphoreSlim Queue = new(1, 1); // winget installs one app at a time
    public static readonly Dictionary<string, AppJob> All = Catalog.All.ToDictionary(a => a.Id, a => new AppJob(a.Id));
    private static bool _scanned;

    private AppJob(string id) => Id = id;

    private void Set(State s, double progress = -1, string detail = "")
    {
        Current = s; Progress = progress; Detail = detail;
        Changed?.Invoke();
    }

    /// <summary>Finds which catalog apps are already installed (once per session).</summary>
    public static async Task ScanAsync()
    {
        if (_scanned || !Winget.Available) return;
        _scanned = true;
        var installed = await Winget.InstalledAsync(All.Keys, CancellationToken.None);
        foreach (var j in All.Values)
            if (j.Current == State.Unknown) j.Set(installed.Contains(j.Id) ? State.Installed : State.Available);
    }

    public async Task InstallAsync(MainWindow mw, string name)
    {
        if (Current is State.Queued or State.Working) { _cts?.Cancel(); return; }
        _cts = new CancellationTokenSource();
        var ct = _cts.Token;
        Set(State.Queued, -1, "En attente");
        try
        {
            await Queue.WaitAsync(ct);
            try
            {
                Set(State.Working, -1, "Connexion…");
                var progress = new Progress<(Winget.Phase phase, double frac, string detail)>(p =>
                {
                    // download = 0..85 %, install = 85..100 %
                    double v = p.frac < 0 ? -1 : p.phase == Winget.Phase.Download ? p.frac * 0.85 : 0.85 + p.frac * 0.15;
                    Set(State.Working, v, p.detail);
                });
                await Winget.InstallAsync(Id, progress, ct);
                Set(State.Installed);
                mw.Toast($"{name} est installé");
            }
            finally { Queue.Release(); }
        }
        catch (OperationCanceledException) { Set(State.Available); mw.Toast($"{name} : annulé", false); }
        catch (Exception ex) { Set(State.Available); mw.Toast($"{name} : {ex.Message}", false); }
    }

    public async Task UninstallAsync(MainWindow mw, string name)
    {
        Set(State.Working, -1, "Désinstallation…");
        try
        {
            await Queue.WaitAsync();
            try { await Winget.UninstallAsync(Id, CancellationToken.None); }
            finally { Queue.Release(); }
            Set(State.Available);
            mw.Toast($"{name} est désinstallé");
        }
        catch (Exception ex) { Set(State.Installed); mw.Toast($"{name} : {ex.Message}", false); }
    }
}

public static partial class Pages
{
    private static string _category = "Tout";

    public static FrameworkElement Library(MainWindow mw)
    {
        var sp = PageRoot("Bibliothèque", "Télécharge en un clic les meilleures apps pour personnaliser et améliorer Windows.");

        if (!Winget.Available)
        {
            var warn = Ui.Row("Le téléchargeur de Windows est absent",
                "Installe « Programme d'installation d'application » (gratuit, Microsoft Store) puis rouvre PurpleOS.",
                Ui.Button("Installer", "PrimaryButton", () =>
                {
                    try { Process.Start(new ProcessStartInfo("ms-windows-store://pdp/?productid=9NBLGGH4NNS1") { UseShellExecute = true }); } catch { }
                }), null, Ui.Tile("M12,4 L12,15 M7.5,10.5 L12,15 L16.5,10.5 M5,19 L19,19", "#FF9F0A", "#FF375F", 30));
            sp.Children.Add(Ui.Group(null, null, new[] { warn }));
        }
        else _ = AppJob.ScanAsync();

        // ---- featured, like the App Store "Today" cards ----
        var featured = Catalog.All.First(a => a.Name == "Windhawk");
        sp.Children.Add(FeaturedCard(mw, featured));

        // ---- category filter ----
        var listHost = new StackPanel();
        void Fill()
        {
            listHost.Children.Clear();
            var apps = Catalog.All.Where(a => _category == "Tout" || a.Category == _category).ToList();
            var grid = new UniformGrid { Columns = 2 };
            int n = 0;
            foreach (var a in apps)
            {
                var card = AppCard(mw, a);
                card.Margin = new Thickness(n % 2 == 0 ? 0 : 8, 0, n % 2 == 0 ? 8 : 0, 16);
                grid.Children.Add(card);
                Ui.Enter(card, 30 + n * 25, 12, 320);
                n++;
            }
            listHost.Children.Add(grid);
        }
        var seg = Ui.Segmented(Catalog.Categories, Math.Max(0, Array.IndexOf(Catalog.Categories, _category)), i =>
        {
            _category = Catalog.Categories[i];
            Fill();
            return true;
        }, 112);
        seg.HorizontalAlignment = HorizontalAlignment.Left;
        seg.Margin = new Thickness(0, 30, 0, 18);
        sp.Children.Add(seg);
        Fill();
        sp.Children.Add(listHost);

        var foot = Ui.Text("Les apps viennent de leurs éditeurs officiels, via winget, le gestionnaire d'apps intégré à Windows. Certaines peuvent demander une confirmation de Windows.", 12.5, "SubText");
        foot.Margin = new Thickness(4, 6, 0, 0);
        sp.Children.Add(foot);
        return sp;
    }

    private static FrameworkElement FeaturedCard(MainWindow mw, Catalog.App a)
    {
        var g = new Grid { Height = 210 };
        var bg = new Border
        {
            CornerRadius = new CornerRadius(26),
            Background = new LinearGradientBrush(Theme.Parse(a.From), Theme.Parse(a.To), new Point(0, 0), new Point(1, 1)),
            Effect = new DropShadowEffect { BlurRadius = 30, ShadowDepth = 8, Direction = 270, Opacity = Theme.Dark ? 0.5 : 0.2, Color = Colors.Black },
        };
        g.Children.Add(bg);
        // big soft glyph in the corner
        var big = Ui.Icon(a.Glyph, 230, new SolidColorBrush(Color.FromArgb(0x40, 255, 255, 255)), 2.2);
        big.HorizontalAlignment = HorizontalAlignment.Right;
        big.VerticalAlignment = VerticalAlignment.Center;
        big.Margin = new Thickness(0, 0, 30, 0);
        g.Children.Add(big);
        var sp = new StackPanel { Margin = new Thickness(30, 26, 30, 24) };
        sp.Children.Add(new TextBlock { Text = "À LA UNE", Foreground = new SolidColorBrush(Color.FromArgb(0xCC, 255, 255, 255)), FontSize = 12.5, FontWeight = FontWeights.Bold });
        sp.Children.Add(new TextBlock { Text = a.Name, Foreground = Brushes.White, FontSize = 32, FontWeight = FontWeights.Bold, FontFamily = Ui.Font("DisplayFont"), Margin = new Thickness(0, 4, 0, 0) });
        sp.Children.Add(new TextBlock { Text = a.Description, Foreground = new SolidColorBrush(Color.FromArgb(0xE6, 255, 255, 255)), FontSize = 14, TextWrapping = TextWrapping.Wrap, MaxWidth = 430, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 6, 0, 16) });
        var get = GetButton(mw, a, onColor: true);
        get.HorizontalAlignment = HorizontalAlignment.Left;
        sp.Children.Add(get);
        g.Children.Add(sp);
        Ui.Enter(g, 60);
        return g;
    }

    private static FrameworkElement AppCard(MainWindow mw, Catalog.App a)
    {
        var grid = new Grid { Margin = new Thickness(16) };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition());
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var tile = Ui.Tile(a.Glyph, a.From, a.To, 58);
        tile.VerticalAlignment = VerticalAlignment.Top;
        grid.Children.Add(tile);
        var texts = new StackPanel { Margin = new Thickness(14, 2, 10, 0) };
        texts.Children.Add(Ui.Text(a.Name, 15.5, "Text", FontWeights.SemiBold));
        var tag = Ui.Text(a.Tagline, 12.5, "SubText");
        tag.Margin = new Thickness(0, 1, 0, 6);
        texts.Children.Add(tag);
        var desc = Ui.Text(a.Description, 12.5, "SubText");
        desc.Opacity = 0.85;
        texts.Children.Add(desc);
        Grid.SetColumn(texts, 1);
        grid.Children.Add(texts);
        var get = GetButton(mw, a);
        get.VerticalAlignment = VerticalAlignment.Top;
        get.Margin = new Thickness(0, 4, 0, 0);
        Grid.SetColumn(get, 2);
        grid.Children.Add(get);
        var card = Ui.Card(grid, 20);
        return card;
    }

    /// <summary>The App Store button: OBTENIR → progress ring (click to cancel) → INSTALLÉ.</summary>
    private static FrameworkElement GetButton(MainWindow mw, Catalog.App a, bool onColor = false)
    {
        var job = AppJob.All[a.Id];
        var host = new Grid { MinWidth = 92, Height = 32, Cursor = System.Windows.Input.Cursors.Hand, Background = Brushes.Transparent };

        var pill = new Border { CornerRadius = new CornerRadius(16), Padding = new Thickness(16, 0, 16, 0) };
        var label = new TextBlock { FontSize = 13.5, FontWeight = FontWeights.Bold, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center, FontFamily = Ui.Font("UiFont") };
        pill.Child = label;

        // progress ring with a stop square, like the App Store
        var ring = new Grid { Width = 30, Height = 30, HorizontalAlignment = HorizontalAlignment.Center };
        var track = new System.Windows.Shapes.Ellipse { StrokeThickness = 3, Stroke = onColor ? new SolidColorBrush(Color.FromArgb(0x55, 255, 255, 255)) : Ui.Brush("Fill") };
        var arc = new Path { StrokeThickness = 3, Stroke = onColor ? Brushes.White : Ui.Brush("Accent"), StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round };
        var spin = new RotateTransform(0, 15, 15);
        var stop = new Border { Width = 9, Height = 9, CornerRadius = new CornerRadius(2), Background = onColor ? Brushes.White : Ui.Brush("Accent"), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        ring.Children.Add(track);
        ring.Children.Add(arc);
        ring.Children.Add(stop);
        ring.ToolTip = "Annuler";

        host.Children.Add(pill);
        host.Children.Add(ring);

        void SetArc(double frac)
        {
            if (frac < 0)
            {
                // unknown: a turning quarter
                arc.Data = Geometry.Parse("M15,1.5 A13.5,13.5 0 0 1 28.5,15");
                arc.RenderTransform = spin;
                if (spin.HasAnimatedProperties == false)
                    spin.BeginAnimation(RotateTransform.AngleProperty, new System.Windows.Media.Animation.DoubleAnimation(0, 360, TimeSpan.FromSeconds(0.9)) { RepeatBehavior = System.Windows.Media.Animation.RepeatBehavior.Forever });
                return;
            }
            spin.BeginAnimation(RotateTransform.AngleProperty, null);
            arc.RenderTransform = null;
            frac = Math.Clamp(frac, 0.02, 0.9999);
            const double r = 13.5, c = 15;
            double angle = frac * 2 * Math.PI;
            var fig = new PathFigure { StartPoint = new Point(c, c - r) };
            fig.Segments.Add(new ArcSegment(new Point(c + r * Math.Sin(angle), c - r * Math.Cos(angle)), new Size(r, r), 0, angle > Math.PI, SweepDirection.Clockwise, true));
            arc.Data = new PathGeometry(new[] { fig });
        }

        void Update()
        {
            bool busy = job.Current is AppJob.State.Queued or AppJob.State.Working;
            pill.Visibility = busy ? Visibility.Collapsed : Visibility.Visible;
            ring.Visibility = busy ? Visibility.Visible : Visibility.Collapsed;
            if (busy) { SetArc(job.Current == AppJob.State.Queued ? -1 : job.Progress); host.ToolTip = job.Detail + " · clique pour annuler"; return; }
            spin.BeginAnimation(RotateTransform.AngleProperty, null);
            bool installed = job.Current == AppJob.State.Installed;
            label.Text = installed ? "INSTALLÉ" : "OBTENIR";
            host.ToolTip = installed ? "Clique pour désinstaller" : "Télécharger et installer " + a.Name;
            if (onColor)
            {
                pill.Background = Brushes.White;
                label.Foreground = new SolidColorBrush(Theme.Parse(a.To));
            }
            else
            {
                pill.Background = Ui.Brush(installed ? "Fill" : "AccentSoft");
                label.Foreground = Ui.Brush(installed ? "SubText" : "Accent");
            }
        }

        Update();
        void OnChanged() => host.Dispatcher.BeginInvoke(Update);
        host.Loaded += (_, _) => { job.Changed -= OnChanged; job.Changed += OnChanged; Update(); };
        host.Unloaded += (_, _) => job.Changed -= OnChanged;
        Ui.Pressable(host, () =>
        {
            if (!Winget.Available) { mw.Toast("Installe d'abord le téléchargeur de Windows (voir en haut de la page).", false); return; }
            if (job.Current == AppJob.State.Installed)
            {
                mw.Confirm($"Désinstaller {a.Name} ?", "L'app sera supprimée de ton PC.", "Désinstaller", () => _ = job.UninstallAsync(mw, a.Name), destructive: true);
                return;
            }
            _ = job.InstallAsync(mw, a.Name);
        });
        return host;
    }
}
