namespace PurpleOS;

/// <summary>Apps that PurpleOS can download and install in one click (through winget, Windows' own installer).</summary>
public static class Catalog
{
    public sealed record App(string Id, string Name, string Category, string Tagline, string Description, string From, string To, string Glyph);

    public static readonly string[] Categories = { "Tout", "Style", "Productivité", "Essentiels" };

    public static readonly App[] All =
    {
        // ---- Style: make Windows look like your own OS ----
        new("CharlesMilette.TranslucentTB", "TranslucentTB", "Style", "Barre des tâches transparente",
            "Rend la barre des tâches transparente ou floutée, pour un bureau aussi épuré qu'un écran d'iPhone.", "#5AC8FA", "#007AFF", "M4,17 L20,17 M6,13 L18,13"),
        new("RamenSoftware.Windhawk", "Windhawk", "Style", "Des centaines de mods pour Windows",
            "Arrondis, Dock flottant, menu Démarrer revu… Le magasin de mods le plus complet, sans risque et réversible.", "#FF9F0A", "#FF375F", "M12,3 C16,7 18,10 18,14 A6,6 0 0 1 6,14 C6,10 8,7 12,3 Z"),
        new("rocksdanister.LivelyWallpaper", "Lively Wallpaper", "Style", "Fonds d'écran animés",
            "Vidéos, pages web et effets animés en fond d'écran, en pause automatique quand tu joues.", "#BF5AF2", "#5E5CE6", "M4,6 L20,6 L20,18 L4,18 Z M10,9.5 L14.5,12 L10,14.5 Z"),
        new("MicaForEveryone.MicaForEveryone", "Mica For Everyone", "Style", "L'effet verre partout",
            "Applique l'effet de verre dépoli de Windows 11 aux barres de titre de toutes les applications.", "#64D2FF", "#30B0C7", "M5,5 L19,5 L19,19 L5,19 Z M5,9 L19,9"),
        new("Seelen.SeelenUI", "Seelen UI", "Style", "Un nouveau bureau complet",
            "Dock, barre du haut et fenêtres en tuiles : transforme Windows en environnement façon macOS / iPadOS.", "#30D158", "#00C7BE", "M4,5 L20,5 M7,19 L17,19 M4,9 L11,9 L11,15 L4,15 Z M13,9 L20,9 L20,15 L13,15 Z"),
        new("Rainmeter.Rainmeter", "Rainmeter", "Style", "Widgets sur le bureau",
            "Horloge, météo, musique, stats du PC : des widgets façon iOS posés directement sur ton bureau.", "#8E8E93", "#3A3A3C", "M5,5 L11,5 L11,11 L5,11 Z M13,5 L19,5 L19,11 L13,11 Z M5,13 L19,13 L19,19 L5,19 Z"),
        new("Nilesoft.Shell", "Nilesoft Shell", "Style", "Menu clic droit sur mesure",
            "Un menu contextuel plus beau et plus rapide, avec icônes, couleurs et effets.", "#FF453A", "#FF9F0A", "M6,4 L18,4 L18,20 L6,20 Z M9,8 L15,8 M9,12 L15,12 M9,16 L13,16"),
        new("ModernFlyouts.ModernFlyouts", "ModernFlyouts", "Style", "Volume et luminosité façon iOS",
            "Remplace les pop-ups de volume et de luminosité par des fenêtres modernes et arrondies.", "#0A84FF", "#5E5CE6", "M5,10 L8,10 L12,6 L12,18 L8,14 L5,14 Z M15,9 C16.5,10.5 16.5,13.5 15,15"),

        // ---- Productivity ----
        new("Flow-Launcher.Flow-Launcher", "Flow Launcher", "Productivité", "Une recherche façon Spotlight",
            "Alt + Espace pour lancer une app, chercher un fichier ou faire un calcul, instantanément.", "#5E5CE6", "#BF5AF2", "M10.5,4 A6.5,6.5 0 1 1 10.49,4 Z M15.5,15.5 L20,20"),
        new("Microsoft.PowerToys", "PowerToys", "Productivité", "Les outils cachés de Microsoft",
            "Fenêtres en grille, sélecteur de couleur, renommage en masse, texte depuis une image et bien plus.", "#FFD60A", "#FF9F0A", "M12,3 L14,9 L20,9 L15,13 L17,19 L12,15 L7,19 L9,13 L4,9 L10,9 Z"),
        new("QL-Win.QuickLook", "QuickLook", "Productivité", "Aperçu instantané avec Espace",
            "Sélectionne un fichier et appuie sur Espace pour le voir, comme sur Mac.", "#30D158", "#34C759", "M2.5,12 C6,6 18,6 21.5,12 C18,18 6,18 2.5,12 Z M12,9.5 A2.5,2.5 0 1 1 11.99,9.5 Z"),
        new("FilesCommunity.Files", "Files", "Productivité", "Un Explorateur moderne",
            "Onglets, panneaux côte à côte, aperçu et un design soigné : l'explorateur de fichiers réinventé.", "#64D2FF", "#0A84FF", "M3,7 L9,7 L11,9 L21,9 L21,19 L3,19 Z"),
        new("Microsoft.WindowsTerminal", "Terminal", "Productivité", "Le terminal moderne",
            "Onglets, thèmes et effet verre pour PowerShell et l'invite de commandes.", "#3A3A3C", "#1C1C1E", "M5,8 L9,12 L5,16 M12,16 L19,16"),
        new("Notion.Notion", "Notion", "Productivité", "Notes, tâches et projets",
            "Ton espace pour prendre des notes, organiser tes projets et tes idées.", "#E5E5EA", "#8E8E93", "M7,5 L17,5 L17,19 L7,19 Z M10,9 L14,15 M10,15 L10,9 M14,9 L14,15"),

        // ---- Essentials ----
        new("File-New-Project.EarTrumpet", "EarTrumpet", "Essentiels", "Volume par application",
            "Règle le son de chaque app séparément depuis la barre des tâches.", "#FF375F", "#BF5AF2", "M9,18 A2,2 0 1 1 8.99,18 Z M11,18 L11,6 L18,4 L18,16 M18,16 A2,2 0 1 1 17.99,16 Z"),
        new("Discord.Discord", "Discord", "Essentiels", "Discute avec tes potes",
            "Vocal, vidéo et salons texte pour jouer et discuter.", "#5865F2", "#404EED", "M6,8 C9,6 15,6 18,8 L19,16 C17,17.5 15,18 15,18 L14,16 M6,8 L5,16 C7,17.5 9,18 9,18 L10,16 M9.5,12 L9.6,12 M14.5,12 L14.6,12"),
        new("Valve.Steam", "Steam", "Essentiels", "Tes jeux PC",
            "La plus grande boutique de jeux PC.", "#1B2838", "#2A475E", "M15.5,8.5 A3,3 0 1 1 15.49,8.5 Z M4,13 L10,15.5 M10,15.5 A2.2,2.2 0 1 0 10.01,15.5 Z"),
        new("Spotify.Spotify", "Spotify", "Essentiels", "Ta musique partout",
            "Des millions de titres et de podcasts.", "#1ED760", "#1DB954", "M6,9 C10,7.5 14,8 18,10 M7,12.5 C10,11.5 13.5,12 16.5,13.5 M8,16 C10,15.3 12.5,15.6 15,16.8"),
        new("Brave.Brave", "Brave", "Essentiels", "Navigateur rapide sans pubs",
            "Bloque les publicités et les traqueurs, et charge les pages plus vite.", "#FB542B", "#FF9F0A", "M12,3 L19,6 L18,15 L12,21 L6,15 L5,6 Z"),
        new("Mozilla.Firefox", "Firefox", "Essentiels", "Navigateur libre",
            "Rapide, privé et personnalisable.", "#FF9F0A", "#FF453A", "M12,3 A9,9 0 1 1 11.99,3 Z M8,8 C10,6 14,6.5 15.5,9"),
        new("VideoLAN.VLC", "VLC", "Essentiels", "Lit toutes les vidéos",
            "Le lecteur qui ouvre tous les formats, sans codec à installer.", "#FF9F0A", "#FF6A00", "M12,4 L19,19 L5,19 Z M8,14 L16,14"),
        new("7zip.7zip", "7-Zip", "Essentiels", "Ouvre les .zip, .rar, .7z",
            "Compresse et décompresse tous les formats d'archives, gratuitement.", "#3A3A3C", "#000000", "M5,5 L19,5 L11,19 M8,12 L16,12"),
        new("Microsoft.VisualStudioCode", "VS Code", "Essentiels", "Éditeur de code",
            "L'éditeur de code le plus utilisé, léger et extensible.", "#0A84FF", "#0060DF", "M16,4 L20,6 L20,18 L16,20 L7,12 Z M4,9 L7,12 L4,15"),
    };
}
