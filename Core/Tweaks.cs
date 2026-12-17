using Microsoft.Win32;

namespace PurpleOS;

public enum Restart { None, Explorer }

/// <summary>One Windows setting shown as a row: a switch or a segmented choice.</summary>
public abstract class Setting
{
    public string Title { get; init; } = "";
    public string? Subtitle { get; init; }
    public Restart Restart { get; init; }
    /// <summary>Only shown on Windows 11.</summary>
    public bool Win11Only { get; init; }
}

public sealed class Toggle : Setting
{
    public required Func<bool> Get { get; init; }
    public required Action<bool> Set { get; init; }
}

public sealed class Choice : Setting
{
    public required string[] Options { get; init; }
    public required Func<int> Get { get; init; }
    public required Action<int> Set { get; init; }
}

public sealed record Section(string Header, string? Footer, params Setting[] Items);

/// <summary>All the Windows settings PurpleOS knows. Everything is per-user (HKCU) and can be restored.</summary>
public static class Tweaks
{
    public const string Personalize = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
    public const string Adv = @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced";
    public const string Cdm = @"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager";
    public const string Search = @"Software\Microsoft\Windows\CurrentVersion\Search";
    public const string Dwm = @"Software\Microsoft\Windows\DWM";
    public const string ClassicMenuKey = @"Software\Classes\CLSID\{86ca1aa0-34aa-4e8b-a509-50c905bae2a2}\InprocServer32";
    private const string StuckRects = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StuckRects3";

    // ---------------- helpers ----------------

    /// <summary>A DWORD switch. on/off = values written; missing = what Windows does when the value is absent.</summary>
    private static Toggle Dword(string title, string? sub, string path, string name, int on, int off, int missing,
        Restart restart = Restart.None, string broadcast = "TraySettings", bool win11 = false) => new()
    {
        Title = title, Subtitle = sub, Restart = restart, Win11Only = win11,
        Get = () => Reg.GetInt(path, name, missing) == on,
        Set = v => { Reg.SetInt(path, name, v ? on : off); Native.Broadcast(broadcast); },
    };

    /// <summary>Several DWORDs that go together (all on / all off). The first one decides the state.</summary>
    private static Toggle Group(string title, string? sub, (string path, string name, int on, int off, int missing)[] values, Restart restart = Restart.None) => new()
    {
        Title = title, Subtitle = sub, Restart = restart,
        Get = () => Reg.GetInt(values[0].path, values[0].name, values[0].missing) == values[0].on,
        Set = v =>
        {
            foreach (var x in values) Reg.SetInt(x.path, x.name, v ? x.on : x.off);
            Native.BroadcastAll();
        },
    };

    // ---------------- Appearance ----------------

    public static bool IsDark => Reg.GetInt(Personalize, "AppsUseLightTheme", 1) == 0;

    public static void SetDark(bool dark)
    {
        Reg.SetInt(Personalize, "AppsUseLightTheme", dark ? 0 : 1);
        Reg.SetInt(Personalize, "SystemUsesLightTheme", dark ? 0 : 1);
        Native.Broadcast("ImmersiveColorSet");
    }

    public static readonly Choice Mode = new()
    {
        Title = "Apparence", Subtitle = "Comme sur iPhone : clair le jour, sombre le soir.",
        Options = new[] { "Clair", "Sombre" },
        Get = () => IsDark ? 1 : 0,
        Set = i => SetDark(i == 1),
    };

    public static readonly Toggle Transparency = Dword("Effets de transparence", "Barre des tâches, menu Démarrer et fenêtres en verre dépoli.",
        Personalize, "EnableTransparency", 1, 0, 1, broadcast: "ImmersiveColorSet");

    public static readonly Toggle AccentOnTaskbar = Dword("Couleur sur Démarrer et la barre des tâches", "Fonctionne en mode sombre.",
        Personalize, "ColorPrevalence", 1, 0, 0, broadcast: "ImmersiveColorSet");

    public static readonly Toggle AccentOnTitleBars = Dword("Couleur sur les barres de titre", null,
        Dwm, "ColorPrevalence", 1, 0, 0, broadcast: "ImmersiveColorSet");

    // ---------------- Taskbar ----------------

    public static readonly Choice TaskbarAlign = new()
    {
        Title = "Position des icônes", Subtitle = "Au centre, comme un Dock.", Win11Only = true,
        Options = new[] { "À gauche", "Au centre" },
        Get = () => Reg.GetInt(Adv, "TaskbarAl", 1) == 1 ? 1 : 0,
        Set = i => { Reg.SetInt(Adv, "TaskbarAl", i); Native.Broadcast("TraySettings"); },
    };

    public static readonly Choice SearchBox = new()
    {
        Title = "Recherche",
        Options = new[] { "Masquée", "Icône", "Zone" },
        Get = () => Math.Clamp(Reg.GetInt(Search, "SearchboxTaskbarMode", 2), 0, 2),
        Set = i => { Reg.SetInt(Search, "SearchboxTaskbarMode", i); Native.Broadcast("TraySettings"); },
    };

    public static readonly Toggle TaskView = Dword("Bouton Vue des tâches", null, Adv, "ShowTaskViewButton", 1, 0, 1);
    public static readonly Toggle Widgets = Dword("Widgets", "Météo et actualités à gauche.", Adv, "TaskbarDa", 1, 0, 1, win11: true);
    public static readonly Toggle Copilot = Dword("Bouton Copilot", null, Adv, "ShowCopilotButton", 1, 0, 1, win11: true);
    public static readonly Toggle Seconds = Dword("Afficher les secondes", "Dans l'horloge.", Adv, "ShowSecondsInSystemClock", 1, 0, 0, win11: true);
    public static readonly Toggle EndTask = Dword("« Fin de tâche » au clic droit", "Ferme une app bloquée depuis la barre des tâches.",
        Adv + @"\TaskbarDeveloperSettings", "TaskbarEndTask", 1, 0, 0, win11: true);

    /// <summary>Auto-hide lives in a binary blob (byte 8: 3 = hide, 2 = show). Explorer must restart.</summary>
    public static readonly Toggle AutoHide = new()
    {
        Title = "Masquer automatiquement", Subtitle = "La barre apparaît quand la souris touche le bas, comme le Dock.",
        Restart = Restart.Explorer,
        Get = () => Reg.Get(StuckRects, "Settings") is byte[] b && b.Length > 8 && (b[8] & 0x01) == 1,
        Set = v =>
        {
            if (Reg.Get(StuckRects, "Settings") is not byte[] b || b.Length <= 8)
                throw new InvalidOperationException("Réglage introuvable sur ce PC.");
            var copy = (byte[])b.Clone();
            copy[8] = (byte)(v ? (copy[8] | 0x01) : (copy[8] & ~0x01));
            Reg.Set(StuckRects, "Settings", copy, RegistryValueKind.Binary);
        },
    };

    // ---------------- Start menu & search ----------------

    public static readonly Choice StartLayout = new()
    {
        Title = "Disposition", Win11Only = true,
        Options = new[] { "Par défaut", "Plus d'épingles", "Plus de suggestions" },
        Get = () => Math.Clamp(Reg.GetInt(Adv, "Start_Layout", 0), 0, 2),
        Set = i => Reg.SetInt(Adv, "Start_Layout", i),
    };

    public static readonly Toggle RecentFiles = Dword("Fichiers récents et recommandations", null, Adv, "Start_TrackDocs", 1, 0, 1);
    public static readonly Toggle StartTips = Dword("Astuces et nouveautés dans Démarrer", null, Adv, "Start_IrisRecommendations", 1, 0, 1, win11: true);
    public static readonly Toggle AccountNotifs = Dword("Notifications liées au compte", "Les rappels « Terminer la configuration ».", Adv, "Start_AccountNotifications", 1, 0, 1, win11: true);
    public static readonly Toggle Bing = Dword("Résultats Bing dans la recherche", "Désactivé, la recherche reste sur ton PC : plus rapide.", Search, "BingSearchEnabled", 1, 0, 1);

    // ---------------- Explorer ----------------

    public static readonly Toggle Extensions = Dword("Afficher les extensions", ".jpg, .mp4, .exe…", Adv, "HideFileExt", 0, 1, 1);
    public static readonly Toggle Hidden = Dword("Afficher les fichiers cachés", null, Adv, "Hidden", 1, 2, 2);
    public static readonly Toggle Compact = Dword("Mode compact", "Moins d'espace entre les fichiers.", Adv, "UseCompactMode", 1, 0, 0);
    public static readonly Choice LaunchTo = new()
    {
        Title = "Ouvrir l'Explorateur sur",
        Options = new[] { "Accueil", "Ce PC" },
        Get = () => Reg.GetInt(Adv, "LaunchTo", 2) == 1 ? 1 : 0,
        Set = i => Reg.SetInt(Adv, "LaunchTo", i == 1 ? 1 : 2),
    };
    public static readonly Toggle SyncAds = Dword("Pubs OneDrive dans l'Explorateur", null, Adv, "ShowSyncProviderNotifications", 1, 0, 1);

    public static readonly Toggle ClassicMenu = new()
    {
        Title = "Menu clic droit complet", Subtitle = "Toutes les options d'un coup, sans « Afficher plus d'options ».",
        Restart = Restart.Explorer, Win11Only = true,
        Get = () => Reg.KeyExists(ClassicMenuKey),
        Set = v => { if (v) Reg.CreateKey(ClassicMenuKey); else Reg.DeleteKey(ClassicMenuKey.Replace(@"\InprocServer32", "")); },
    };

    // ---------------- Performance ----------------

    public static readonly Toggle GameMode = Dword("Mode Jeu", "Windows donne la priorité au jeu en cours.", @"Software\Microsoft\GameBar", "AutoGameModeEnabled", 1, 0, 1);

    public static readonly Toggle NoGameDvr = Group("Couper l'enregistrement Xbox en fond", "Gagne des images par seconde en jeu (Clipr fait mieux).", new[]
    {
        (@"System\GameConfigStore", "GameDVR_Enabled", 0, 1, 1),
        (@"Software\Microsoft\Windows\CurrentVersion\GameDVR", "AppCaptureEnabled", 0, 1, 1),
    });

    public static readonly Toggle FastMenus = new()
    {
        Title = "Menus instantanés", Subtitle = "Supprime le délai d'ouverture des sous-menus.",
        Get = () => Reg.GetInt(@"Control Panel\Desktop", "MenuShowDelay", 400) < 100,
        Set = v =>
        {
            Reg.SetString(@"Control Panel\Desktop", "MenuShowDelay", v ? "0" : "400");
            Native.SetMenuShowDelay(v ? 0 : 400);
        },
    };

    public static readonly Toggle NoStartupDelay = Dword("Démarrage sans attente", "Les apps au démarrage se lancent tout de suite.",
        @"Software\Microsoft\Windows\CurrentVersion\Explorer\Serialize", "StartupDelayInMSec", 0, 1, 1);

    public static readonly Toggle NoBackgroundApps = Group("Limiter les apps en arrière-plan", "Moins de processus inutiles, plus de batterie.", new[]
    {
        (@"Software\Microsoft\Windows\CurrentVersion\BackgroundAccessApplications", "GlobalUserDisabled", 1, 0, 0),
        (Search, "BackgroundAppGlobalToggle", 0, 1, 1),
    });

    public static readonly Toggle RawMouse = new()
    {
        Title = "Souris précise (sans accélération)", Subtitle = "Idéal pour jouer : la souris va exactement où ta main va.",
        Get = () => Reg.GetString(@"Control Panel\Mouse", "MouseSpeed") == "0",
        Set = v =>
        {
            Reg.SetString(@"Control Panel\Mouse", "MouseSpeed", v ? "0" : "1");
            Reg.SetString(@"Control Panel\Mouse", "MouseThreshold1", v ? "0" : "6");
            Reg.SetString(@"Control Panel\Mouse", "MouseThreshold2", v ? "0" : "10");
            Native.ApplyMouseFromRegistry();
        },
    };

    public static readonly Choice PowerPlan = new()
    {
        Title = "Mode d'alimentation",
        Options = new[] { "Économie", "Équilibré", "Performances" },
        Get = () => Power.ActiveCached() switch { Power.Saver => 0, Power.High => 2, _ => 1 },
        Set = i => Power.SetActive(i switch { 0 => Power.Saver, 2 => Power.High, _ => Power.Balanced }),
    };

    // ---------------- Privacy ----------------

    public static readonly Toggle NoAdId = Dword("Identifiant de publicité", "Désactivé, les apps ne peuvent plus te suivre pour la pub.",
        @"Software\Microsoft\Windows\CurrentVersion\AdvertisingInfo", "Enabled", 1, 0, 1);

    public static readonly Toggle Tailored = Dword("Expériences personnalisées", "Suggestions basées sur tes données de diagnostic.",
        @"Software\Microsoft\Windows\CurrentVersion\Privacy", "TailoredExperiencesWithDiagnosticDataEnabled", 1, 0, 1);

    public static readonly Toggle NoSuggestions = Group("Bloquer les pubs et suggestions de Windows", "Dans Démarrer, Paramètres, l'écran de verrouillage et les notifications.", new[]
    {
        (Cdm, "SystemPaneSuggestionsEnabled", 0, 1, 1),
        (Cdm, "SubscribedContent-338388Enabled", 0, 1, 1),
        (Cdm, "SubscribedContent-338389Enabled", 0, 1, 1),
        (Cdm, "SubscribedContent-338393Enabled", 0, 1, 1),
        (Cdm, "SubscribedContent-353694Enabled", 0, 1, 1),
        (Cdm, "SubscribedContent-353696Enabled", 0, 1, 1),
        (Cdm, "SubscribedContent-338387Enabled", 0, 1, 1),
        (Cdm, "RotatingLockScreenOverlayEnabled", 0, 1, 1),
        (Cdm, "SoftLandingEnabled", 0, 1, 1),
    });

    public static readonly Toggle NoSilentApps = Group("Empêcher l'installation d'apps suggérées", "Candy Crush & co ne s'installent plus tout seuls.", new[]
    {
        (Cdm, "SilentInstalledAppsEnabled", 0, 1, 1),
        (Cdm, "OemPreInstalledAppsEnabled", 0, 1, 1),
        (Cdm, "PreInstalledAppsEnabled", 0, 1, 1),
        (Cdm, "ContentDeliveryAllowed", 0, 1, 1),
    });

    public static readonly Toggle NoLangAccess = Dword("Les sites voient ma liste de langues", null,
        @"Control Panel\International\User Profile", "HttpAcceptLanguageOptOut", 0, 1, 0);

    // ---------------- Pages ----------------

    public static Section[] TaskbarSections => new[]
    {
        new Section("BARRE DES TÂCHES", "Les icônes au centre et une barre épurée donnent un vrai effet Dock.",
            TaskbarAlign, SearchBox, TaskView, Widgets, Copilot),
        new Section("COMPORTEMENT", null, AutoHide, Seconds, EndTask),
        new Section("MENU DÉMARRER", "Masquer les recommandations rend le menu Démarrer aussi propre qu'un écran d'accueil d'iPhone.",
            StartLayout, RecentFiles, StartTips, AccountNotifs, Bing),
    };

    public static Section[] ExplorerSections => new[]
    {
        new Section("EXPLORATEUR DE FICHIERS", null, LaunchTo, Extensions, Hidden, Compact, ClassicMenu, SyncAds),
    };

    public static Section[] PerformanceSections => new[]
    {
        new Section("ÉNERGIE", "Performances = processeur toujours au maximum. Sur un portable, garde Équilibré sur batterie.", PowerPlan),
        new Section("RÉACTIVITÉ", null, FastMenus, NoStartupDelay, NoBackgroundApps),
        new Section("JEU", null, GameMode, NoGameDvr, RawMouse),
    };

    public static Section[] PrivacySections => new[]
    {
        new Section("PUBLICITÉS", "Windows affiche beaucoup de « suggestions » : ce sont des publicités.", NoSuggestions, NoSilentApps, NoAdId),
        new Section("DONNÉES", null, Tailored, NoLangAccess),
    };
}
