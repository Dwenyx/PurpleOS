using Microsoft.Win32;
using System.Windows.Media;

namespace PurpleOS;

/// <summary>Windows accent color (Start, taskbar, buttons, selection) set from any color.</summary>
public static class AccentColor
{
    private const string Explorer = @"Software\Microsoft\Windows\CurrentVersion\Explorer\Accent";

    public static readonly (string Name, string Hex)[] IosColors =
    {
        ("Bleu", "#0A84FF"), ("Indigo", "#5E5CE6"), ("Violet", "#BF5AF2"), ("Rose", "#FF375F"),
        ("Rouge", "#FF453A"), ("Orange", "#FF9F0A"), ("Jaune", "#FFD60A"), ("Vert", "#30D158"),
        ("Menthe", "#00C7BE"), ("Cyan", "#64D2FF"), ("Graphite", "#8E8E93"),
    };

    public static Color Current
    {
        get
        {
            // AccentColorMenu is stored as ABGR
            if (Reg.Get(Explorer, "AccentColorMenu") is int abgr)
                return Color.FromRgb((byte)(abgr & 0xFF), (byte)((abgr >> 8) & 0xFF), (byte)((abgr >> 16) & 0xFF));
            return Color.FromRgb(0x00, 0x78, 0xD4);
        }
    }

    private static Color Mix(Color a, Color b, double t) => Color.FromRgb(
        (byte)(a.R + (b.R - a.R) * t), (byte)(a.G + (b.G - a.G) * t), (byte)(a.B + (b.B - a.B) * t));

    private static int Abgr(Color c) => unchecked((int)(0xFF000000u | ((uint)c.B << 16) | ((uint)c.G << 8) | c.R));
    private static int Argb(byte a, Color c) => unchecked((int)(((uint)a << 24) | ((uint)c.R << 16) | ((uint)c.G << 8) | c.B));

    public static void Apply(Color c)
    {
        // 8 shades, light to dark, the way Windows builds its own palette
        var shades = new[]
        {
            Mix(c, Colors.White, 0.60), Mix(c, Colors.White, 0.40), Mix(c, Colors.White, 0.20), c,
            Mix(c, Colors.Black, 0.20), Mix(c, Colors.Black, 0.40), Mix(c, Colors.Black, 0.60), Color.FromRgb(0x88, 0x17, 0x98),
        };
        var palette = new byte[32];
        for (int i = 0; i < 8; i++)
        {
            palette[i * 4] = shades[i].R;
            palette[i * 4 + 1] = shades[i].G;
            palette[i * 4 + 2] = shades[i].B;
            palette[i * 4 + 3] = 0xFF;
        }
        Reg.Set(Explorer, "AccentPalette", palette, RegistryValueKind.Binary);
        Reg.SetInt(Explorer, "AccentColorMenu", Abgr(c));
        Reg.SetInt(Explorer, "StartColorMenu", Abgr(shades[4]));
        Reg.SetInt(@"Software\Microsoft\Windows\DWM", "AccentColor", Abgr(c));
        Reg.SetInt(@"Software\Microsoft\Windows\DWM", "ColorizationColor", Argb(0xC4, c));
        Reg.SetInt(@"Software\Microsoft\Windows\DWM", "ColorizationAfterglow", Argb(0xC4, c));
        Reg.SetInt(@"Control Panel\Desktop", "AutoColorization", 0);
        Native.Broadcast("ImmersiveColorSet");
    }
}
