using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;

namespace PurpleOS.UI;

/// <summary>
/// Opening screen: the icon pops in the middle of the screen with a spring (like an app opening on
/// iPhone), a halo of color breathes behind it, then "PurpleOS" slides out next to it.
/// </summary>
public sealed class SplashWindow : Window
{
    private readonly Grid _group = new();
    private readonly ScaleTransform _iconScale = new(0.3, 0.3);
    private readonly TranslateTransform _iconMove = new();
    private readonly FrameworkElement _icon;
    private readonly TextBlock _word;
    private readonly TranslateTransform _wordMove = new(-20, 0);
    private readonly System.Windows.Shapes.Ellipse _halo;
    private readonly Stopwatch _shown = new();
    private bool _finishing;

    public SplashWindow()
    {
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ShowInTaskbar = false;
        Topmost = true;
        ShowActivated = false;
        ResizeMode = ResizeMode.NoResize;
        Width = 520; Height = 300;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;

        var halo = new RadialGradientBrush();
        halo.GradientStops.Add(new GradientStop(Color.FromArgb(0x90, 0x7A, 0x5C, 0xFF), 0));
        halo.GradientStops.Add(new GradientStop(Color.FromArgb(0x40, 0xFF, 0x37, 0x5F), 0.5));
        halo.GradientStops.Add(new GradientStop(Color.FromArgb(0x00, 0xFF, 0x9F, 0x0A), 1));
        _halo = new System.Windows.Shapes.Ellipse { Width = 260, Height = 260, Fill = halo, Opacity = 0, RenderTransformOrigin = new Point(0.5, 0.5), RenderTransform = new ScaleTransform(0.6, 0.6) };
        _group.Children.Add(_halo);

        _icon = Ui.Logo(112);
        var tg = new TransformGroup();
        tg.Children.Add(_iconScale);
        tg.Children.Add(_iconMove);
        _icon.RenderTransformOrigin = new Point(0.5, 0.5);
        _icon.RenderTransform = tg;
        _icon.Effect = new DropShadowEffect { BlurRadius = 30, ShadowDepth = 8, Direction = 270, Opacity = 0.45, Color = Colors.Black };
        _icon.Opacity = 0;
        _group.Children.Add(_icon);

        _word = new TextBlock
        {
            Text = "PurpleOS", FontSize = 72, FontWeight = FontWeights.Bold, Foreground = Brushes.White,
            FontFamily = new FontFamily("Segoe UI Variable Display, Segoe UI"),
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(150, 0, 0, 6), Opacity = 0, RenderTransform = _wordMove,
            Effect = new DropShadowEffect { BlurRadius = 18, ShadowDepth = 0, Opacity = 0.55, Color = Colors.Black },
        };
        _group.Children.Add(_word);
        Content = _group;

        Loaded += (_, _) =>
        {
            Ui.Animate(_icon, OpacityProperty, 1, 180, Ui.Out, 0, 0);
            Ui.Animate(_iconScale, ScaleTransform.ScaleXProperty, 1, 750, Ui.Spring, 0, 0.3);
            Ui.Animate(_iconScale, ScaleTransform.ScaleYProperty, 1, 750, Ui.Spring, 0, 0.3);
            Ui.Animate(_halo, OpacityProperty, 1, 600, Ui.Out, 100);
            // the halo breathes while loading
            var st = (ScaleTransform)_halo.RenderTransform;
            var breathe = new DoubleAnimation(0.85, 1.1, TimeSpan.FromSeconds(1.1)) { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever, EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut } };
            st.BeginAnimation(ScaleTransform.ScaleXProperty, breathe);
            st.BeginAnimation(ScaleTransform.ScaleYProperty, breathe);
        };
    }

    public static SplashWindow Begin()
    {
        var s = new SplashWindow();
        s.Show();
        s._shown.Start();
        return s;
    }

    /// <summary>Waits until the splash has been visible minimumMs, writes "PurpleOS", runs next() and fades out.</summary>
    public void Finish(Action? next = null, int minimumMs = 800)
    {
        if (_finishing) return;
        _finishing = true;
        int wait = (int)Math.Max(1, minimumMs - _shown.ElapsedMilliseconds);
        Ui.After(wait, () =>
        {
            if (!Ui.AnimationsEnabled) { Run(next); Close(); return; }
            var glide = new QuinticEase { EasingMode = EasingMode.EaseInOut };
            Ui.Animate(_iconMove, TranslateTransform.XProperty, -110, 620, glide);
            Ui.Animate(_word, OpacityProperty, 1, 320, Ui.Out, 260);
            Ui.Animate(_wordMove, TranslateTransform.XProperty, 0, 520, new BackEase { Amplitude = 0.4, EasingMode = EasingMode.EaseOut }, 260);
            Ui.After(1250, () =>
            {
                Run(next);
                Ui.Animate(_group, OpacityProperty, 0, 320, Ui.Out, 120, done: Close);
            });
        });
    }

    private static void Run(Action? next)
    {
        try { next?.Invoke(); }
        catch (Exception ex) { Log.Write("After splash: " + ex); }
    }

    public static void Run(Action next, int minimumMs = 800) => Begin().Finish(next, minimumMs);
}
