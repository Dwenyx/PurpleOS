using System.Windows;
using System.Windows.Media;
using WpfApp = System.Windows.Application;

namespace PurpleOS.UI;

/// <summary>
/// iOS-like palette (light and dark system colors). Applying a theme replaces the brushes in the
/// application resources; the main window then rebuilds its pages so everything follows.
/// </summary>
public static class Theme
{
    public static bool Dark { get; private set; }
    public static Color Accent { get; private set; }
    public static bool GlassActive { get; set; }
    public static event Action? Changed;

    public static bool ResolveDark(AppSettings s) => s.Mode switch
    {
        "Clair" => false,
        "Sombre" => true,
        _ => Tweaks.IsDark,
    };

    public static void Apply(AppSettings s)
    {
        Dark = ResolveDark(s);
        Accent = Parse(s.AccentHex, "#0A84FF");
        var res = WpfApp.Current.Resources;

        var p = Dark
            ? new Dictionary<string, string>
            {
                ["Bg"] = "#000000", ["Bg2"] = "#0B0B0F",
                ["Card"] = "#1C1C1E", ["CardGlass"] = "#B81C1C1E", ["Sidebar"] = "#8C141416",
                ["Elevated"] = "#2C2C2E", ["Fill"] = "#3D767680", ["FillStrong"] = "#5C767680",
                ["Separator"] = "#40545458", ["Edge"] = "#26FFFFFF",
                ["Text"] = "#FFFFFF", ["SubText"] = "#99EBEBF5", ["Tertiary"] = "#4DEBEBF5",
                ["Green"] = "#30D158", ["Red"] = "#FF453A", ["Orange"] = "#FF9F0A",
                ["Thumb"] = "#636366", ["Island"] = "#000000",
            }
            : new Dictionary<string, string>
            {
                ["Bg"] = "#F2F2F7", ["Bg2"] = "#E9E9F0",
                ["Card"] = "#FFFFFF", ["CardGlass"] = "#C8FFFFFF", ["Sidebar"] = "#80F7F7FA",
                ["Elevated"] = "#FFFFFF", ["Fill"] = "#1F767680", ["FillStrong"] = "#33767680",
                ["Separator"] = "#333C3C43", ["Edge"] = "#B3FFFFFF",
                ["Text"] = "#000000", ["SubText"] = "#993C3C43", ["Tertiary"] = "#4D3C3C43",
                ["Green"] = "#34C759", ["Red"] = "#FF3B30", ["Orange"] = "#FF9500",
                ["Thumb"] = "#FFFFFF", ["Island"] = "#000000",
            };

        foreach (var (key, hex) in p) Set(res, key, Parse(hex));
        Set(res, "Accent", Accent);
        Set(res, "AccentHover", Lerp(Accent, Colors.White, 0.15));
        Set(res, "AccentSoft", Color.FromArgb(Dark ? (byte)0x33 : (byte)0x22, Accent.R, Accent.G, Accent.B));
        Set(res, "OnAccent", Luminance(Accent) > 0.7 ? Colors.Black : Colors.White);
        // Liquid Glass buttons
        var grad = new LinearGradientBrush(Lerp(Accent, Colors.White, 0.14), Lerp(Accent, Colors.Black, 0.22), 90);
        grad.Freeze();
        res["AccentGlass"] = grad;
        var edge = new LinearGradientBrush(Color.FromArgb(0x90, 255, 255, 255), Color.FromArgb(0x10, 255, 255, 255), 90);
        edge.Freeze();
        res["GlassEdge"] = edge;
        var glassFill = new LinearGradientBrush(
            Dark ? Color.FromArgb(0x38, 255, 255, 255) : Color.FromArgb(0xB0, 255, 255, 255),
            Dark ? Color.FromArgb(0x14, 255, 255, 255) : Color.FromArgb(0x70, 255, 255, 255), 90);
        glassFill.Freeze();
        res["GlassFill"] = glassFill;
        var tint = new LinearGradientBrush(Color.FromArgb(Dark ? (byte)0x55 : (byte)0x38, Accent.R, Accent.G, Accent.B), Color.FromArgb(Dark ? (byte)0x22 : (byte)0x18, Accent.R, Accent.G, Accent.B), 90);
        tint.Freeze();
        res["AccentTintGlass"] = tint;

        res["UiFont"] = new FontFamily("Segoe UI Variable Text, Segoe UI");
        res["DisplayFont"] = new FontFamily("Segoe UI Variable Display, Segoe UI");
        if (!_stylesLoaded)
        {
            res.MergedDictionaries.Add((ResourceDictionary)WpfApp.LoadComponent(new Uri("/PurpleOS;component/UI/Styles.xaml", UriKind.Relative)));
            _stylesLoaded = true;
        }
        Changed?.Invoke();
    }

    private static bool _stylesLoaded;

    private static void Set(ResourceDictionary res, string key, Color c)
    {
        res[key + "Color"] = c;
        var b = new SolidColorBrush(c);
        b.Freeze();
        res[key] = b;
    }

    public static Color Parse(string? hex, string fallback = "#000000")
    {
        try { return (Color)ColorConverter.ConvertFromString(hex ?? fallback); }
        catch { return (Color)ColorConverter.ConvertFromString(fallback); }
    }

    public static Color Lerp(Color a, Color b, double t) => Color.FromArgb(
        (byte)(a.A + (b.A - a.A) * t), (byte)(a.R + (b.R - a.R) * t), (byte)(a.G + (b.G - a.G) * t), (byte)(a.B + (b.B - a.B) * t));

    public static double Luminance(Color c) => (0.2126 * c.R + 0.7152 * c.G + 0.0722 * c.B) / 255.0;
}
