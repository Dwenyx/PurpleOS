using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using Path = System.Windows.Shapes.Path;
using WpfApp = System.Windows.Application;

namespace PurpleOS.UI;

/// <summary>Small helpers to build an iOS-like UI in code and animate it.</summary>
public static class Ui
{
    public static Brush Brush(string key) => (Brush)WpfApp.Current.Resources[key];
    public static Color Color(string key) => (Color)WpfApp.Current.Resources[key + "Color"];
    public static Style Style(string key) => (Style)WpfApp.Current.Resources[key];
    public static FontFamily Font(string key) => (FontFamily)WpfApp.Current.Resources[key];

    public static SolidColorBrush Hex(string hex)
    {
        var b = new SolidColorBrush(Theme.Parse(hex));
        b.Freeze();
        return b;
    }

    // ---------------- Text ----------------

    public static TextBlock Text(string text, double size = 15, string color = "Text", FontWeight? weight = null, bool display = false) => new()
    {
        Text = text,
        FontSize = size,
        Foreground = Brush(color),
        FontWeight = weight ?? FontWeights.Normal,
        FontFamily = Font(display ? "DisplayFont" : "UiFont"),
        TextWrapping = TextWrapping.Wrap,
    };

    public static TextBlock LargeTitle(string text) => Text(text, 34, "Text", FontWeights.Bold, true);

    // ---------------- Icons ----------------

    public static Path Icon(string data, double size = 18, Brush? stroke = null, double thickness = 1.9) => new()
    {
        Data = Geometry.Parse(data),
        Width = size, Height = size,
        Stretch = Stretch.Uniform,
        Stroke = stroke ?? Brush("Text"),
        StrokeThickness = thickness,
        StrokeStartLineCap = PenLineCap.Round,
        StrokeEndLineCap = PenLineCap.Round,
        StrokeLineJoin = PenLineJoin.Round,
    };

    /// <summary>The iOS Settings icon: a colored rounded square with a white glyph.</summary>
    public static FrameworkElement Tile(string glyph, string from, string to, double size = 30)
    {
        var g = new Grid { Width = size, Height = size };
        g.Children.Add(new Border
        {
            CornerRadius = new CornerRadius(size * 0.26),
            Background = new LinearGradientBrush(Theme.Parse(from), Theme.Parse(to), new Point(0, 0), new Point(1, 1)),
        });
        // glassy top highlight
        g.Children.Add(new Border
        {
            CornerRadius = new CornerRadius(size * 0.26),
            Background = new LinearGradientBrush(System.Windows.Media.Color.FromArgb(0x40, 255, 255, 255), System.Windows.Media.Color.FromArgb(0, 255, 255, 255), 90),
        });
        var icon = Icon(glyph, size * 0.56, Brushes.White, size > 40 ? 2.2 : 1.8);
        icon.HorizontalAlignment = HorizontalAlignment.Center;
        icon.VerticalAlignment = VerticalAlignment.Center;
        g.Children.Add(icon);
        return g;
    }

    public static FrameworkElement Logo(double size)
    {
        var img = new Image
        {
            Source = new BitmapImage(new Uri("pack://application:,,,/Assets/logo-1024.png")),
            Width = size, Height = size,
        };
        RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
        return img;
    }

    // ---------------- Buttons ----------------

    public static Button Button(string text, string style, Action onClick, string? icon = null)
    {
        var content = new StackPanel { Orientation = Orientation.Horizontal };
        var b = new Button { Style = Style(style) };
        if (icon != null)
        {
            var ic = Icon(icon, 14, null, 2);
            ic.SetBinding(Path.StrokeProperty, new System.Windows.Data.Binding("Foreground") { Source = b });
            ic.Margin = new Thickness(0, 0, 7, 0);
            content.Children.Add(ic);
        }
        content.Children.Add(new TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center });
        b.Content = content;
        b.Click += (_, _) => onClick();
        return b;
    }

    // ---------------- Grouped lists (iOS "inset grouped") ----------------

    /// <summary>A card with rows separated by hairlines, a small header above and an optional footer below.</summary>
    public static FrameworkElement Group(string? header, string? footer, IEnumerable<FrameworkElement> rows)
    {
        var sp = new StackPanel { Margin = new Thickness(0, 0, 0, 26) };
        if (!string.IsNullOrEmpty(header))
        {
            var h = Text(header, 12.5, "SubText");
            h.Margin = new Thickness(18, 0, 0, 7);
            sp.Children.Add(h);
        }
        var list = new StackPanel();
        bool first = true;
        foreach (var r in rows)
        {
            if (!first)
                list.Children.Add(new Border { Height = 1, Background = Brush("Separator"), Margin = new Thickness(r.Tag is double inset ? inset : 18, 0, 0, 0) });
            first = false;
            list.Children.Add(r);
        }
        sp.Children.Add(Card(list));
        if (!string.IsNullOrEmpty(footer))
        {
            var f = Text(footer, 12.5, "SubText");
            f.Margin = new Thickness(18, 7, 18, 0);
            sp.Children.Add(f);
        }
        return sp;
    }

    public static Border Card(UIElement child, double radius = 18, Thickness? padding = null) => new()
    {
        CornerRadius = new CornerRadius(radius),
        Background = Brush(Theme.GlassActive ? "CardGlass" : "Card"),
        BorderBrush = Brush("Edge"),
        BorderThickness = new Thickness(Theme.Dark ? 0.6 : 0.8),
        Padding = padding ?? new Thickness(0),
        Child = child,
        ClipToBounds = false,
    };

    /// <summary>A list row: optional icon tile, title + subtitle, trailing control. Clickable if onClick is set.</summary>
    public static FrameworkElement Row(string title, string? subtitle, UIElement? trailing, Action? onClick = null, FrameworkElement? icon = null, string titleColor = "Text")
    {
        var grid = new Grid { MinHeight = 52, Background = Brushes.Transparent };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition());
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        if (icon != null)
        {
            icon.Margin = new Thickness(16, 0, 0, 0);
            icon.VerticalAlignment = VerticalAlignment.Center;
            grid.Children.Add(icon);
        }
        var texts = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(icon != null ? 14 : 18, 10, 12, 10) };
        texts.Children.Add(Text(title, 15, titleColor));
        if (!string.IsNullOrEmpty(subtitle))
        {
            var s = Text(subtitle, 12.5, "SubText");
            s.Margin = new Thickness(0, 2, 0, 0);
            texts.Children.Add(s);
        }
        Grid.SetColumn(texts, 1);
        grid.Children.Add(texts);
        if (trailing is FrameworkElement t)
        {
            t.VerticalAlignment = VerticalAlignment.Center;
            t.Margin = new Thickness(0, 8, 16, 8);
            Grid.SetColumn(t, 2);
            grid.Children.Add(t);
        }
        if (onClick != null)
        {
            var hover = new Border { Background = Brush("Fill"), Opacity = 0, IsHitTestVisible = false };
            Grid.SetColumnSpan(hover, 3);
            grid.Children.Insert(0, hover);
            grid.Cursor = Cursors.Hand;
            grid.MouseEnter += (_, _) => Animate(hover, UIElement.OpacityProperty, 0.6, 120);
            grid.MouseLeave += (_, _) => Animate(hover, UIElement.OpacityProperty, 0, 200);
            grid.MouseLeftButtonUp += (_, _) => onClick();
        }
        if (icon != null) grid.Tag = 60.0; // separator inset aligned with the text
        return grid;
    }

    public static FrameworkElement Chevron() => Icon("M9,5 L16,12 L9,19", 12, Brush("Tertiary"), 2.2);

    public static CheckBox Switch(bool value, Action<bool, CheckBox> changed)
    {
        var c = new CheckBox { Style = Style("Switch"), IsChecked = value };
        c.Checked += (_, _) => changed(true, c);
        c.Unchecked += (_, _) => changed(false, c);
        return c;
    }

    /// <summary>iOS segmented control with a sliding thumb.</summary>
    /// <param name="changed">Returns false when the change failed: the thumb slides back.</param>
    public static FrameworkElement Segmented(string[] options, int index, Func<int, bool> changed, double segWidth = 0)
    {
        if (segWidth <= 0) segWidth = Math.Max(78, options.Max(o => o.Length) * 7.6 + 26);
        double w = segWidth * options.Length + 4;
        var root = new Grid { Width = w, Height = 32 };
        root.Children.Add(new Border { CornerRadius = new CornerRadius(9), Background = Brush("Fill") });
        var move = new TranslateTransform(2 + index * segWidth, 0);
        var thumb = new Border
        {
            Width = segWidth, Height = 28, CornerRadius = new CornerRadius(7),
            HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center,
            Background = Brush(Theme.Dark ? "Thumb" : "Card"),
            RenderTransform = move,
            Effect = new DropShadowEffect { BlurRadius = 8, ShadowDepth = 1.5, Opacity = Theme.Dark ? 0.0 : 0.14, Color = Colors.Black, Direction = 270 },
        };
        root.Children.Add(thumb);
        var labels = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(2, 0, 2, 0) };
        var texts = new List<TextBlock>();
        int current = index;
        for (int i = 0; i < options.Length; i++)
        {
            int k = i;
            var t = new TextBlock
            {
                Text = options[i], FontSize = 13, FontFamily = Font("UiFont"), Foreground = Brush("Text"),
                FontWeight = i == index ? FontWeights.SemiBold : FontWeights.Normal,
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            };
            texts.Add(t);
            var cell = new Grid { Width = segWidth, Background = Brushes.Transparent, Cursor = Cursors.Hand };
            cell.Children.Add(t);
            cell.MouseLeftButtonUp += (_, _) =>
            {
                if (k == current) return;
                int previous = current;
                current = k;
                Animate(move, TranslateTransform.XProperty, 2 + k * segWidth, 340, new BackEase { Amplitude = 0.3, EasingMode = EasingMode.EaseOut });
                for (int j = 0; j < texts.Count; j++) texts[j].FontWeight = j == k ? FontWeights.SemiBold : FontWeights.Normal;
                if (!changed(k))
                {
                    current = previous;
                    Animate(move, TranslateTransform.XProperty, 2 + previous * segWidth, 340, Out);
                    for (int j = 0; j < texts.Count; j++) texts[j].FontWeight = j == previous ? FontWeights.SemiBold : FontWeights.Normal;
                }
            };
            labels.Children.Add(cell);
        }
        root.Children.Add(labels);
        return root;
    }

    // ---------------- Animation ----------------

    public static readonly IEasingFunction Out = new CubicEase { EasingMode = EasingMode.EaseOut };
    public static readonly IEasingFunction Back = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.35 };
    public static readonly IEasingFunction Spring = new ElasticEase { Oscillations = 1, Springiness = 5, EasingMode = EasingMode.EaseOut };

    public static bool AnimationsEnabled { get; set; } = true;

    public static void Animate(IAnimatable target, DependencyProperty prop, double to, double ms,
        IEasingFunction? ease = null, double delayMs = 0, double? from = null, Action? done = null)
    {
        if (!AnimationsEnabled) { ms = 1; delayMs = 0; }
        var a = new DoubleAnimation
        {
            To = to,
            Duration = TimeSpan.FromMilliseconds(ms),
            EasingFunction = ease ?? Out,
            BeginTime = TimeSpan.FromMilliseconds(delayMs),
        };
        if (from != null) a.From = from;
        if (done != null) a.Completed += (_, _) => done();
        target.BeginAnimation(prop, a);
    }

    /// <summary>Fade + slide up entrance.</summary>
    public static void Enter(FrameworkElement el, double delayMs = 0, double dy = 16, double ms = 380)
    {
        var tt = new TranslateTransform(0, dy);
        el.RenderTransform = tt;
        el.Opacity = 0;
        Animate(el, UIElement.OpacityProperty, 1, ms, Out, delayMs, 0);
        Animate(tt, TranslateTransform.YProperty, 0, ms, new QuinticEase { EasingMode = EasingMode.EaseOut }, delayMs, dy);
    }

    public static void Pop(FrameworkElement el, double scale = 1.1)
    {
        var st = new ScaleTransform(1, 1);
        el.RenderTransformOrigin = new Point(0.5, 0.5);
        el.RenderTransform = st;
        Animate(st, ScaleTransform.ScaleXProperty, 1, 520, Spring, 0, scale);
        Animate(st, ScaleTransform.ScaleYProperty, 1, 520, Spring, 0, scale);
    }

    /// <summary>Hover lift + press squish on any card.</summary>
    public static void Pressable(FrameworkElement el, Action onClick)
    {
        var st = new ScaleTransform(1, 1);
        el.RenderTransformOrigin = new Point(0.5, 0.5);
        el.RenderTransform = st;
        el.Cursor = Cursors.Hand;
        el.MouseEnter += (_, _) => { Animate(st, ScaleTransform.ScaleXProperty, 1.02, 220, Back); Animate(st, ScaleTransform.ScaleYProperty, 1.02, 220, Back); };
        el.MouseLeave += (_, _) => { Animate(st, ScaleTransform.ScaleXProperty, 1, 260); Animate(st, ScaleTransform.ScaleYProperty, 1, 260); };
        el.MouseLeftButtonDown += (_, _) => { Animate(st, ScaleTransform.ScaleXProperty, 0.97, 90); Animate(st, ScaleTransform.ScaleYProperty, 0.97, 90); };
        el.MouseLeftButtonUp += (_, _) =>
        {
            Animate(st, ScaleTransform.ScaleXProperty, 1.02, 420, Spring);
            Animate(st, ScaleTransform.ScaleYProperty, 1.02, 420, Spring);
            onClick();
        };
    }

    public static void After(int ms, Action a)
    {
        var t = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(Math.Max(1, ms)) };
        t.Tick += (_, _) => { t.Stop(); a(); };
        t.Start();
    }
}
