using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace PurpleOS;

/// <summary>
/// Soft, colorful gradient wallpapers in the spirit of recent iPhone wallpapers.
/// They are drawn by PurpleOS itself at the exact size of the screen, so they are always sharp.
/// </summary>
public static class Wallpapers
{
    public sealed record Blob(double X, double Y, double R, string Hex);
    public sealed record Def(string Name, string Top, string Bottom, Blob[] Blobs, bool Dark);

    public static readonly Def[] All =
    {
        new("Purple", "#2A0B4A", "#0B0418", new Blob[] { new(0.15, 0.2, 0.6, "#8B3DFF"), new(0.85, 0.3, 0.55, "#FF4FA3"), new(0.6, 0.95, 0.7, "#4B1FD1"), new(0.2, 0.85, 0.4, "#C04BFF") }, true),
        new("Lilas", "#F1E6FF", "#B693FF", new Blob[] { new(0.2, 0.2, 0.6, "#FFD9F3"), new(0.85, 0.3, 0.55, "#C9B5FF"), new(0.5, 0.9, 0.7, "#9D6BFF"), new(0.15, 0.85, 0.45, "#F3A6FF") }, false),
        new("Aube", "#FFB199", "#FF4E7A", new Blob[] { new(0.15, 0.2, 0.65, "#FFD27A"), new(0.85, 0.25, 0.55, "#FF6FB5"), new(0.6, 0.9, 0.7, "#9B6BFF"), new(0.25, 0.85, 0.45, "#FF7A59") }, false),
        new("Lagon", "#5EE7FF", "#0049C6", new Blob[] { new(0.2, 0.15, 0.6, "#8CFFF0"), new(0.85, 0.35, 0.6, "#2E8BFF"), new(0.3, 0.85, 0.7, "#1A2CFF"), new(0.8, 0.9, 0.45, "#22D3C5") }, false),
        new("Lavande", "#E9D9FF", "#7B6CF6", new Blob[] { new(0.2, 0.25, 0.6, "#FFD6F5"), new(0.8, 0.2, 0.5, "#B7C9FF"), new(0.5, 0.85, 0.7, "#8C5CF6"), new(0.1, 0.8, 0.45, "#C79BFF") }, false),
        new("Menthe", "#D6FFE9", "#1CB59A", new Blob[] { new(0.2, 0.2, 0.6, "#F4FFB8"), new(0.85, 0.3, 0.55, "#7AF2C8"), new(0.5, 0.95, 0.7, "#0E9E8E"), new(0.15, 0.85, 0.4, "#5BE3A4") }, false),
        new("Corail", "#FFD86F", "#FC6262", new Blob[] { new(0.8, 0.15, 0.6, "#FFF1A8"), new(0.15, 0.4, 0.55, "#FF9A62"), new(0.7, 0.9, 0.7, "#F2416B"), new(0.2, 0.95, 0.4, "#FF7E5F") }, false),
        new("Nuit", "#14112E", "#05040D", new Blob[] { new(0.2, 0.25, 0.55, "#4B2DBF"), new(0.85, 0.75, 0.6, "#B3247E"), new(0.55, 0.45, 0.4, "#1E3FA8") }, true),
        new("Aurore", "#061528", "#02060F", new Blob[] { new(0.25, 0.3, 0.6, "#13C98A"), new(0.7, 0.2, 0.5, "#0A8FD9"), new(0.8, 0.8, 0.55, "#7A2BD9") }, true),
        new("Graphite", "#3A3A40", "#121214", new Blob[] { new(0.2, 0.2, 0.6, "#5C5C66"), new(0.85, 0.85, 0.6, "#26262B") }, true),
    };

    private static Color C(string hex) => (Color)ColorConverter.ConvertFromString(hex);

    /// <summary>The wallpaper as a vector drawing (used for thumbnails and for the full-size render).</summary>
    public static Drawing Draw(Def d, double w, double h)
    {
        var g = new DrawingGroup();
        using (var dc = g.Open())
        {
            var rect = new Rect(0, 0, w, h);
            dc.DrawRectangle(new LinearGradientBrush(C(d.Top), C(d.Bottom), new Point(0.3, 0), new Point(0.7, 1)), null, rect);
            double size = Math.Max(w, h);
            foreach (var b in d.Blobs)
            {
                var col = C(b.Hex);
                var brush = new RadialGradientBrush();
                brush.GradientStops.Add(new GradientStop(Color.FromArgb(0xE6, col.R, col.G, col.B), 0));
                brush.GradientStops.Add(new GradientStop(Color.FromArgb(0x70, col.R, col.G, col.B), 0.45));
                brush.GradientStops.Add(new GradientStop(Color.FromArgb(0x00, col.R, col.G, col.B), 1));
                double r = b.R * size;
                dc.DrawEllipse(brush, null, new Point(b.X * w, b.Y * h), r, r);
            }
            // a hint of light from the top, like glass
            var sheen = new LinearGradientBrush(Color.FromArgb(d.Dark ? (byte)0x10 : (byte)0x30, 255, 255, 255), Color.FromArgb(0, 255, 255, 255), 90);
            dc.DrawRectangle(sheen, null, new Rect(0, 0, w, h * 0.5));
        }
        return g;
    }

    private static readonly Dictionary<string, BitmapSource> Cache = new();

    /// <summary>The wallpaper rendered once as a bitmap: scaling and animating it costs nothing (a DrawingBrush is redrawn every frame).</summary>
    public static BitmapSource Bitmap(Def d, int w, int h)
    {
        string key = $"{d.Name}|{w}|{h}";
        if (Cache.TryGetValue(key, out var b)) return b;
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen()) dc.DrawDrawing(Draw(d, w, h));
        var bmp = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
        bmp.Render(visual);
        bmp.Freeze();
        Cache[key] = bmp;
        return bmp;
    }

    public static ImageBrush Brush(Def d, int w, int h)
    {
        var b = new ImageBrush(Bitmap(d, w, h)) { Stretch = Stretch.UniformToFill };
        b.Freeze();
        return b;
    }

    public static ImageSource Thumbnail(Def d, double w = 320, double h = 200)
    {
        var img = new DrawingImage(Draw(d, w, h));
        img.Freeze();
        return img;
    }

    public static string Folder => Path.Combine(Log.Dir, "Fonds d'écran");

    /// <summary>Renders at the size of the main screen, saves a PNG and sets it as the desktop wallpaper.</summary>
    public static string Apply(Def d)
    {
        var screen = System.Windows.Forms.Screen.PrimaryScreen?.Bounds ?? new System.Drawing.Rectangle(0, 0, 2560, 1440);
        int w = Math.Max(1280, screen.Width), h = Math.Max(720, screen.Height);
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen()) dc.DrawDrawing(Draw(d, w, h));
        var bmp = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
        bmp.Render(visual);
        Directory.CreateDirectory(Folder);
        string path = Path.Combine(Folder, $"PurpleOS - {d.Name} {w}x{h}.png");
        var enc = new PngBitmapEncoder();
        enc.Frames.Add(BitmapFrame.Create(bmp));
        using (var fs = File.Create(path)) enc.Save(fs);
        SetFile(path);
        return path;
    }

    /// <summary>Any image as wallpaper, filling the screen.</summary>
    public static void SetFile(string path)
    {
        Reg.RememberExtra("wallpaper", Native.GetWallpaper());
        Reg.SetString(@"Control Panel\Desktop", "WallpaperStyle", "10"); // fill
        Reg.SetString(@"Control Panel\Desktop", "TileWallpaper", "0");
        Native.SetWallpaper(path);
    }
}
