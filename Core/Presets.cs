namespace PurpleOS;

/// <summary>One-click looks: each preset changes a set of settings at once (all restorable).</summary>
public static class Presets
{
    public sealed record Preset(string Name, string Description, string Wallpaper, bool Dark, string AccentHex, Action Apply);

    private static void Try(Action a)
    {
        try { a(); } catch (Exception ex) { Log.Write("Preset step: " + ex.Message); }
    }

    private static void CleanTaskbar()
    {
        Try(() => Tweaks.TaskbarAlign.Set(1));
        Try(() => Tweaks.SearchBox.Set(1));
        Try(() => Tweaks.TaskView.Set(false));
        Try(() => Tweaks.Widgets.Set(false));
        Try(() => Tweaks.Copilot.Set(false));
        Try(() => Tweaks.StartTips.Set(false));
        Try(() => Tweaks.AccountNotifs.Set(false));
        Try(() => Tweaks.NoSuggestions.Set(true));
    }

    public static readonly Preset[] All =
    {
        new("PurpleOS", "La signature : mode sombre, fond Purple, accent violet, barre centrée façon Dock et zéro pub.", "Purple", true, "#BF5AF2", () =>
        {
            Try(() => Tweaks.SetDark(true));
            Try(() => Tweaks.Transparency.Set(true));
            CleanTaskbar();
            Try(() => AccentColor.Apply(Theme("#BF5AF2")));
        }),
        new("iOS Clair", "Lumineux et coloré : barre centrée façon Dock, fond Aube, accent bleu, verre partout.", "Aube", false, "#0A84FF", () =>
        {
            Try(() => Tweaks.SetDark(false));
            Try(() => Tweaks.Transparency.Set(true));
            CleanTaskbar();
            Try(() => AccentColor.Apply(Theme("#0A84FF")));
        }),
        new("iOS Sombre", "Le mode sombre d'iPhone : noir profond, fond Nuit, accent bleu.", "Nuit", true, "#0A84FF", () =>
        {
            Try(() => Tweaks.SetDark(true));
            Try(() => Tweaks.Transparency.Set(true));
            CleanTaskbar();
            Try(() => AccentColor.Apply(Theme("#0A84FF")));
        }),
        new("Minimal", "Rien qui dépasse : barre masquée automatiquement, recherche cachée, fond Graphite.", "Graphite", true, "#8E8E93", () =>
        {
            Try(() => Tweaks.SetDark(true));
            CleanTaskbar();
            Try(() => Tweaks.SearchBox.Set(0));
            Try(() => Tweaks.RecentFiles.Set(false));
            Try(() => Tweaks.AutoHide.Set(true));
            Try(() => AccentColor.Apply(Theme("#8E8E93")));
        }),
        new("Performance", "Pour jouer et travailler vite : alimentation max, mode Jeu, menus instantanés, pubs coupées.", "Aurore", true, "#30D158", () =>
        {
            Try(() => Tweaks.PowerPlan.Set(2));
            Try(() => Tweaks.GameMode.Set(true));
            Try(() => Tweaks.NoGameDvr.Set(true));
            Try(() => Tweaks.FastMenus.Set(true));
            Try(() => Tweaks.NoStartupDelay.Set(true));
            Try(() => Tweaks.NoBackgroundApps.Set(true));
            Try(() => Tweaks.NoSuggestions.Set(true));
            Try(() => Tweaks.NoSilentApps.Set(true));
            Try(() => Tweaks.Bing.Set(false));
        }),
    };

    private static System.Windows.Media.Color Theme(string hex) => (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(hex);
}
