using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Controls.Primitives;

namespace Purple.UI;

/// <summary>Every page of the main window. Pages are rebuilt on each visit, so they always show the real state of Windows.</summary>
public static partial class Pages
{
    private static readonly CultureInfo Fr = new("fr-FR");

    private static StackPanel PageRoot(string title, string? subtitle)
    {
        var sp = new StackPanel();
        sp.Children.Add(Ui.LargeTitle(title));
        if (subtitle != null)
        {
            var s = Ui.Text(subtitle, 15, "SubText");
            s.Margin = new Thickness(0, 6, 0, 26);
            sp.Children.Add(s);
        }
        else sp.Children.Add(new Border { Height = 22 });
        return sp;
    }

    private static T Safe<T>(Func<T> get, T fallback)
    {
        try { return get(); } catch { return fallback; }
    }

    /// <summary>A row for a Windows setting: a switch or a segmented control.</summary>
    public static FrameworkElement SettingRow(MainWindow mw, Setting s)
    {
        switch (s)
        {
            case Toggle t:
                bool reverting = false;
                var sw = Ui.Switch(Safe(t.Get, false), (v, box) =>
                {
                    if (reverting) return;
                    if (!mw.Try(() => t.Set(v), t.Restart))
                    {
                        reverting = true;
                        box.IsChecked = !v;
                        reverting = false;
                    }
                });
                return Ui.Row(t.Title, t.Subtitle, sw);
            case Choice c:
                var seg = Ui.Segmented(c.Options, Safe(c.Get, 0), i => mw.Try(() => c.Set(i), c.Restart));
                if (c.Options.Length > 2 || c.Options.Sum(o => o.Length) > 16)
                {
                    // wide control: under the title, like iOS does in narrow rows
                    var sp = new StackPanel { Margin = new Thickness(18, 12, 16, 14) };
                    sp.Children.Add(Ui.Text(c.Title, 15));
                    if (c.Subtitle != null) { var sub = Ui.Text(c.Subtitle, 12.5, "SubText"); sub.Margin = new Thickness(0, 2, 0, 0); sp.Children.Add(sub); }
                    seg.HorizontalAlignment = HorizontalAlignment.Left;
                    seg.Margin = new Thickness(0, 10, 0, 0);
                    sp.Children.Add(seg);
                    return sp;
                }
                return Ui.Row(c.Title, c.Subtitle, seg);
        }
        return new Border();
    }

    private static FrameworkElement SectionsPage(MainWindow mw, string title, string subtitle, IEnumerable<Section> sections, IEnumerable<FrameworkElement>? extra = null)
    {
        var sp = PageRoot(title, subtitle);
        foreach (var sec in sections)
        {
            var rows = sec.Items.Where(i => !i.Win11Only || Native.IsWindows11).Select(i => SettingRow(mw, i)).ToList();
            if (rows.Count > 0) sp.Children.Add(Ui.Group(sec.Header, sec.Footer, rows));
        }
        if (extra != null) foreach (var e in extra) sp.Children.Add(e);
        return sp;
    }

    // ======================================================================
    // Accueil
    // ======================================================================

    public static FrameworkElement Home(MainWindow mw)
    {
        var sp = new StackPanel();

        // ---- lock-screen hero: big clock over a wallpaper ----
        var def = Wallpapers.All.First(w => w.Name == (Theme.Dark ? "Nuit" : "Aube"));
        var hero = new Grid { Height = 270 };
        hero.Children.Add(new Border
        {
            CornerRadius = new CornerRadius(30),
            Background = new DrawingBrush(Wallpapers.Draw(def, 900, 270)) { Stretch = Stretch.UniformToFill },
            Effect = new DropShadowEffect { BlurRadius = 34, ShadowDepth = 10, Direction = 270, Opacity = Theme.Dark ? 0.5 : 0.18, Color = Colors.Black },
        });
        var clock = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        var date = new TextBlock { FontSize = 18, FontWeight = FontWeights.SemiBold, Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center, FontFamily = Ui.Font("DisplayFont"), Opacity = 0.9 };
        var time = new TextBlock { FontSize = 96, FontWeight = FontWeights.Bold, Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center, FontFamily = Ui.Font("DisplayFont"), Margin = new Thickness(0, -10, 0, 0) };
        time.Effect = new DropShadowEffect { BlurRadius = 20, ShadowDepth = 0, Opacity = 0.25, Color = Colors.Black };
        void Tick()
        {
            var now = DateTime.Now;
            date.Text = Fr.TextInfo.ToTitleCase(now.ToString("dddd d MMMM", Fr));
            time.Text = now.ToString("HH:mm", Fr);
        }
        Tick();
        var timer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };
        timer.Tick += (_, _) => Tick();
        hero.Loaded += (_, _) => timer.Start();
        hero.Unloaded += (_, _) => timer.Stop();
        clock.Children.Add(date);
        clock.Children.Add(time);
        var hello = new TextBlock { Text = "Rends Windows aussi beau que ton iPhone.", Foreground = Brushes.White, FontSize = 14, Opacity = 0.85, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 6, 0, 0) };
        clock.Children.Add(hello);
        hero.Children.Add(clock);
        sp.Children.Add(hero);
        Ui.Enter(hero, 60);

        // ---- presets ----
        var h = Ui.Text("Styles en un clic", 22, "Text", FontWeights.Bold, true);
        h.Margin = new Thickness(4, 34, 0, 4);
        sp.Children.Add(h);
        var hs = Ui.Text("Applique un look complet d'un coup. Tout reste réversible depuis Réglages de Purple.", 14, "SubText");
        hs.Margin = new Thickness(4, 0, 0, 16);
        sp.Children.Add(hs);

        var grid = new UniformGrid { Columns = 2 };
        int n = 0;
        foreach (var p in Presets.All)
        {
            var card = PresetCard(mw, p);
            card.Margin = new Thickness(n % 2 == 0 ? 0 : 9, 0, n % 2 == 0 ? 9 : 0, 18);
            grid.Children.Add(card);
            Ui.Enter(card, 140 + n * 60);
            n++;
        }
        sp.Children.Add(grid);

        // ---- shortcuts ----
        var rows = new List<FrameworkElement>
        {
            Ui.Row("Bibliothèque d'apps", "Barre transparente, Dock, widgets, Spotlight…", Ui.Chevron(), () => mw.Navigate(7),
                Ui.Tile(MainWindow.PagesList[7].Glyph, MainWindow.PagesList[7].From, MainWindow.PagesList[7].To, 30)),
            Ui.Row("Fond d'écran", "8 fonds colorés façon iOS, à la taille de ton écran.", Ui.Chevron(), () => mw.Navigate(2),
                Ui.Tile(MainWindow.PagesList[2].Glyph, MainWindow.PagesList[2].From, MainWindow.PagesList[2].To, 30)),
            Ui.Row("Booster les performances", "Alimentation, mode Jeu, nettoyage.", Ui.Chevron(), () => mw.Navigate(5),
                Ui.Tile(MainWindow.PagesList[5].Glyph, MainWindow.PagesList[5].From, MainWindow.PagesList[5].To, 30)),
        };
        if (Reg.HasBackup)
            rows.Add(Ui.Row("Tout restaurer", $"{Reg.ChangeCount} réglage(s) modifié(s) par Purple.", null, () => RestoreAll(mw), null, "Red"));
        var g = Ui.Group("RACCOURCIS", null, rows);
        sp.Children.Add(g);
        return sp;
    }

    private static FrameworkElement PresetCard(MainWindow mw, Presets.Preset p)
    {
        var def = Wallpapers.All.First(w => w.Name == p.Wallpaper);
        var inner = new StackPanel();
        // preview: wallpaper + a glass dock
        var preview = new Grid { Height = 150 };
        preview.Children.Add(new Border
        {
            CornerRadius = new CornerRadius(18, 18, 0, 0),
            Background = new DrawingBrush(Wallpapers.Draw(def, 400, 150)) { Stretch = Stretch.UniformToFill },
        });
        var dock = new Border
        {
            CornerRadius = new CornerRadius(14), Height = 34, Padding = new Thickness(8, 0, 8, 0),
            Background = new SolidColorBrush(p.Dark ? Color.FromArgb(0x66, 0x1C, 0x1C, 0x1E) : Color.FromArgb(0x80, 0xFF, 0xFF, 0xFF)),
            BorderBrush = new SolidColorBrush(Color.FromArgb(0x55, 0xFF, 0xFF, 0xFF)), BorderThickness = new Thickness(1),
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 0, 12),
        };
        var icons = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        foreach (var (a, b) in new[] { (p.AccentHex, p.AccentHex), ("#FF9F0A", "#FF375F"), ("#30D158", "#00C7BE"), ("#8E8E93", "#48484A"), ("#5E5CE6", "#BF5AF2") })
        {
            icons.Children.Add(new Border
            {
                Width = 20, Height = 20, CornerRadius = new CornerRadius(5.5), Margin = new Thickness(3, 0, 3, 0),
                Background = new LinearGradientBrush(Theme.Parse(a), Theme.Lerp(Theme.Parse(b), Colors.Black, 0.15), 45),
            });
        }
        dock.Child = icons;
        preview.Children.Add(dock);
        inner.Children.Add(preview);

        var text = new StackPanel { Margin = new Thickness(18, 14, 18, 16) };
        var top = new DockPanel();
        var apply = Ui.Button("Appliquer", "TintedButton", () => ApplyPreset(mw, p));
        apply.Padding = new Thickness(16, 6, 16, 6);
        apply.FontSize = 13;
        DockPanel.SetDock(apply, Dock.Right);
        top.Children.Add(apply);
        var name = Ui.Text(p.Name, 17, "Text", FontWeights.SemiBold, true);
        name.VerticalAlignment = VerticalAlignment.Center;
        top.Children.Add(name);
        text.Children.Add(top);
        var d = Ui.Text(p.Description, 13, "SubText");
        d.Margin = new Thickness(0, 6, 0, 0);
        text.Children.Add(d);
        inner.Children.Add(text);
        var card = Ui.Card(inner, 18);
        return card;
    }

    private static void ApplyPreset(MainWindow mw, Presets.Preset p)
    {
        mw.Confirm($"Appliquer « {p.Name} » ?",
            "Le mode, la couleur, le fond d'écran et la barre des tâches vont changer. Tu pourras tout annuler dans Réglages de Purple.",
            "Appliquer", () =>
            {
                bool restart = p.Name == "Minimal";
                mw.Try(() =>
                {
                    p.Apply();
                    var def = Wallpapers.All.First(w => w.Name == p.Wallpaper);
                    Wallpapers.Apply(def);
                }, restart ? Restart.Explorer : Restart.None, $"Style « {p.Name} » appliqué");
                if (p.Name != "Performance")
                {
                    // Purple follows the new look too
                    mw.Settings.AccentHex = p.AccentHex;
                    mw.Settings.Save();
                }
                Theme.Apply(mw.Settings);
            });
    }

    public static void RestoreAll(MainWindow mw)
    {
        mw.Confirm("Tout restaurer ?",
            "Windows retrouve exactement les réglages qu'il avait avant Purple : thème, barre des tâches, fond d'écran, alimentation…",
            "Restaurer", () =>
            {
                int errors = Reg.RestoreAll();
                Theme.Apply(mw.Settings);
                mw.ShowRestartBanner();
                mw.Toast(errors == 0 ? "Windows est revenu comme avant" : $"Restauré, sauf {errors} réglage(s) (voir le journal)", errors == 0);
            }, destructive: true);
    }

    // ======================================================================
    // Apparence
    // ======================================================================

    public static FrameworkElement Appearance(MainWindow mw)
    {
        var sp = PageRoot("Apparence", "Le mode, la couleur et les effets de verre de tout Windows.");

        // ---- light / dark previews, like "Display & Brightness" on iPhone ----
        bool dark = Tweaks.IsDark;
        var modes = new UniformGrid { Columns = 2, Margin = new Thickness(10, 22, 10, 18) };
        modes.Children.Add(ModePreview(mw, false, !dark));
        modes.Children.Add(ModePreview(mw, true, dark));
        sp.Children.Add(Ui.Group("MODE", "Purple suit ce choix si son propre thème est sur Auto.", new FrameworkElement[] { modes }));

        // ---- accent colors ----
        var current = AccentColor.Current;
        var wrap = new WrapPanel { Margin = new Thickness(14, 16, 14, 14) };
        foreach (var (nameColor, hex) in AccentColor.IosColors)
        {
            var c = Theme.Parse(hex);
            bool sel = Math.Abs(c.R - current.R) + Math.Abs(c.G - current.G) + Math.Abs(c.B - current.B) < 12;
            var dot = new Grid { Width = 44, Height = 44, Margin = new Thickness(4), ToolTip = nameColor, Background = Brushes.Transparent };
            if (sel) dot.Children.Add(new System.Windows.Shapes.Ellipse { Stroke = new SolidColorBrush(c), StrokeThickness = 2.5 });
            dot.Children.Add(new System.Windows.Shapes.Ellipse
            {
                Width = sel ? 30 : 34, Height = sel ? 30 : 34,
                Fill = new LinearGradientBrush(Theme.Lerp(c, Colors.White, 0.2), c, 90),
            });
            Ui.Pressable(dot, () =>
            {
                if (mw.Try(() => AccentColor.Apply(c), Restart.None, $"Couleur {nameColor.ToLower(Fr)} appliquée"))
                {
                    mw.Settings.AccentHex = hex;
                    mw.Settings.Save();
                    Theme.Apply(mw.Settings);
                }
            });
            wrap.Children.Add(dot);
        }
        sp.Children.Add(Ui.Group("COULEUR D'ACCENT", "Boutons, sélection, menu Démarrer… et Purple prend la même couleur.", new FrameworkElement[] { wrap }));

        sp.Children.Add(Ui.Group("EFFETS", null, new[]
        {
            SettingRow(mw, Tweaks.Transparency),
            SettingRow(mw, Tweaks.AccentOnTaskbar),
            SettingRow(mw, Tweaks.AccentOnTitleBars),
        }));
        return sp;
    }

    private static FrameworkElement ModePreview(MainWindow mw, bool dark, bool selected)
    {
        var sp = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, Background = Brushes.Transparent };
        var phone = new Grid { Width = 150, Height = 100 };
        var def = Wallpapers.All.First(w => w.Name == (dark ? "Nuit" : "Aube"));
        phone.Children.Add(new Border
        {
            CornerRadius = new CornerRadius(14),
            Background = new DrawingBrush(Wallpapers.Draw(def, 150, 100)) { Stretch = Stretch.UniformToFill },
            BorderBrush = selected ? Ui.Brush("Accent") : Ui.Brush("Separator"),
            BorderThickness = new Thickness(selected ? 3 : 1),
        });
        // mini window
        var win = new Border
        {
            Width = 92, Height = 52, CornerRadius = new CornerRadius(8), Margin = new Thickness(0, 0, 0, 14),
            Background = new SolidColorBrush(dark ? Color.FromArgb(0xD0, 0x1C, 0x1C, 0x1E) : Color.FromArgb(0xE0, 0xFF, 0xFF, 0xFF)),
            VerticalAlignment = VerticalAlignment.Center,
        };
        var lines = new StackPanel { Margin = new Thickness(9, 9, 9, 0) };
        foreach (var w in new[] { 50.0, 66, 40 })
            lines.Children.Add(new Border { Width = w, Height = 6, CornerRadius = new CornerRadius(3), HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 0, 0, 5), Background = new SolidColorBrush(dark ? Color.FromArgb(0x60, 255, 255, 255) : Color.FromArgb(0x30, 0, 0, 0)) });
        win.Child = lines;
        phone.Children.Add(win);
        // mini taskbar
        phone.Children.Add(new Border
        {
            Width = 70, Height = 10, CornerRadius = new CornerRadius(5), VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 0, 8),
            Background = new SolidColorBrush(dark ? Color.FromArgb(0xB0, 0x1C, 0x1C, 0x1E) : Color.FromArgb(0xC0, 0xFF, 0xFF, 0xFF)),
        });
        sp.Children.Add(phone);
        var label = Ui.Text(dark ? "Sombre" : "Clair", 14, "Text", FontWeights.SemiBold);
        label.HorizontalAlignment = HorizontalAlignment.Center;
        label.Margin = new Thickness(0, 10, 0, 6);
        sp.Children.Add(label);
        var radio = new Grid { Width = 24, Height = 24 };
        radio.Children.Add(new System.Windows.Shapes.Ellipse { Fill = selected ? Ui.Brush("Accent") : Brushes.Transparent, Stroke = selected ? null : Ui.Brush("Tertiary"), StrokeThickness = 1.5 });
        if (selected)
        {
            var check = Ui.Icon("M6,12.5 L10,16 L18,8", 13, Brushes.White, 2.5);
            check.HorizontalAlignment = HorizontalAlignment.Center;
            radio.Children.Add(check);
        }
        sp.Children.Add(radio);
        if (!selected)
            Ui.Pressable(sp, () =>
            {
                if (mw.Try(() => Tweaks.SetDark(dark), Restart.None, dark ? "Mode sombre activé" : "Mode clair activé"))
                {
                    if (mw.Settings.Mode == "Auto") Theme.Apply(mw.Settings);
                    else mw.Refresh();
                }
            });
        return sp;
    }

    // ======================================================================
    // Fond d'écran
    // ======================================================================

    public static FrameworkElement Wallpaper(MainWindow mw)
    {
        var sp = PageRoot("Fond d'écran", "Des dégradés doux et lumineux, créés à la taille exacte de ton écran.");
        var grid = new UniformGrid { Columns = 4 };
        int i = 0;
        foreach (var def in Wallpapers.All)
        {
            var cell = new StackPanel { Margin = new Thickness(0, 0, 14, 20), Background = Brushes.Transparent };
            var thumb = new Border
            {
                Height = 128, CornerRadius = new CornerRadius(18),
                Background = new ImageBrush(Wallpapers.Thumbnail(def, 300, 190)) { Stretch = Stretch.UniformToFill },
                BorderBrush = Ui.Brush("Edge"), BorderThickness = new Thickness(1),
                Effect = new DropShadowEffect { BlurRadius = 18, ShadowDepth = 5, Direction = 270, Opacity = Theme.Dark ? 0.5 : 0.15, Color = Colors.Black },
            };
            // a tiny clock, like an iPhone lock screen
            thumb.Child = new TextBlock { Text = DateTime.Now.ToString("HH:mm"), Foreground = Brushes.White, FontSize = 24, FontWeight = FontWeights.Bold, FontFamily = Ui.Font("DisplayFont"), HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 16, 0, 0), Opacity = 0.92 };
            cell.Children.Add(thumb);
            var name = Ui.Text(def.Name, 13.5, "Text", FontWeights.SemiBold);
            name.HorizontalAlignment = HorizontalAlignment.Center;
            name.Margin = new Thickness(0, 9, 0, 0);
            cell.Children.Add(name);
            grid.Children.Add(cell);
            Ui.Enter(cell, 60 + i++ * 40);
            Ui.Pressable(thumb, () => mw.Try(() => Wallpapers.Apply(def), Restart.None, $"Fond « {def.Name} » appliqué"));
        }
        sp.Children.Add(grid);

        var pick = Ui.Button("Choisir une image…", "TintedButton", () =>
        {
            var dlg = new Microsoft.Win32.OpenFileDialog { Title = "Choisis un fond d'écran", Filter = "Images|*.jpg;*.jpeg;*.png;*.bmp;*.webp" };
            if (dlg.ShowDialog(mw) == true) mw.Try(() => Wallpapers.SetFile(dlg.FileName), Restart.None, "Fond d'écran appliqué");
        }, "M4,5 L20,5 L20,19 L4,19 Z M4,15 L9,10 L14,15 M13,14 L16,11 L20,15");
        pick.HorizontalAlignment = HorizontalAlignment.Left;
        pick.Margin = new Thickness(0, 4, 0, 0);
        sp.Children.Add(pick);
        return sp;
    }

    // ======================================================================
    // Barre des tâches, Explorateur, Performances, Confidentialité
    // ======================================================================

    public static FrameworkElement Taskbar(MainWindow mw) => SectionsPage(mw, "Barre des tâches",
        "Une barre épurée et centrée, comme le Dock d'un iPhone, et un menu Démarrer sans pubs.", Tweaks.TaskbarSections);

    public static FrameworkElement Explorer(MainWindow mw) => SectionsPage(mw, "Explorateur",
        "Des fichiers mieux rangés et un clic droit plus pratique.", Tweaks.ExplorerSections);

    public static FrameworkElement Privacy(MainWindow mw) => SectionsPage(mw, "Confidentialité",
        "Moins de pubs, moins de pistage. Windows reste propre.", Tweaks.PrivacySections);

    public static FrameworkElement Performance(MainWindow mw)
    {
        // ---- cleanup ----
        var tempSub = Ui.Text("Calcul…", 12.5, "SubText");
        var binSub = Ui.Text("Calcul…", 12.5, "SubText");
        Button? cleanTemp = null, emptyBin = null;
        cleanTemp = Ui.Button("Nettoyer", "TintedButton", async () =>
        {
            cleanTemp!.IsEnabled = false;
            tempSub.Text = "Nettoyage…";
            long freed = await Cleaner.CleanAsync();
            tempSub.Text = "Propre !";
            mw.Toast($"{Cleaner.Size(freed)} libérés");
        });
        emptyBin = Ui.Button("Vider", "TintedButton", () =>
            mw.Confirm("Vider la corbeille ?", "Les fichiers seront supprimés définitivement.", "Vider", () =>
            {
                if (mw.Try(Native.EmptyRecycleBin, Restart.None, "Corbeille vidée"))
                {
                    binSub.Text = "Vide";
                    emptyBin!.IsEnabled = false;
                }
            }, destructive: true));
        cleanTemp.IsEnabled = false;
        foreach (var b in new[] { cleanTemp, emptyBin }) { b.Padding = new Thickness(16, 6, 16, 6); b.FontSize = 13; }

        FrameworkElement CleanRow(string title, TextBlock sub, Button b, string glyph, string from, string to)
        {
            var row = (Grid)Ui.Row(title, " ", b, null, Ui.Tile(glyph, from, to, 30));
            var texts = row.Children.OfType<StackPanel>().First();
            texts.Children.RemoveAt(1);
            sub.Margin = new Thickness(0, 2, 0, 0);
            texts.Children.Add(sub);
            return row;
        }

        var clean = Ui.Group("NETTOYAGE", "Seuls les fichiers temporaires de plus d'un jour sont supprimés ; ceux encore utilisés sont ignorés.", new[]
        {
            CleanRow("Fichiers temporaires", tempSub, cleanTemp, "M5,7 L19,7 M9,7 L9,4.5 L15,4.5 L15,7 M7,7 L8,20 L16,20 L17,7", "#FF9F0A", "#FF6A00"),
            CleanRow("Corbeille", binSub, emptyBin, "M5,7 L19,7 M7,7 L8,20 L16,20 L17,7 M10,11 L10,16 M14,11 L14,16", "#8E8E93", "#48484A"),
        });

        var page = SectionsPage(mw, "Performances", "Un Windows plus rapide et plus réactif, en particulier pour jouer.",
            Tweaks.PerformanceSections, new[] { clean });

        page.Loaded += async (_, _) =>
        {
            long temp = await Cleaner.MeasureAsync();
            tempSub.Text = temp > 0 ? Cleaner.Size(temp) + " à libérer" : "Rien à nettoyer";
            cleanTemp.IsEnabled = temp > 0;
            var (bytes, items) = Native.RecycleBinSize();
            binSub.Text = items > 0 ? $"{items} élément(s) · {Cleaner.Size(bytes)}" : "Vide";
            emptyBin.IsEnabled = items > 0;
        };
        return page;
    }

    // ======================================================================
    // Réglages de Purple
    // ======================================================================

    public static FrameworkElement PurpleSettings(MainWindow mw)
    {
        var s = mw.Settings;
        var sp = PageRoot("Réglages de Purple", null);

        var modes = new[] { "Auto", "Clair", "Sombre" };
        var theme = Ui.Segmented(modes, Math.Max(0, Array.IndexOf(modes, s.Mode)), i =>
        {
            s.Mode = modes[i];
            s.Save();
            Theme.Apply(s);
            return true;
        });
        var glass = Ui.Switch(s.Glass && Native.SupportsBackdrop, (v, _) =>
        {
            s.Glass = v;
            s.Save();
            ((App)Application.Current).Reopen(mw, 8);
        });
        glass.IsEnabled = Native.SupportsBackdrop;
        var anim = Ui.Switch(s.Animations, (v, _) => { s.Animations = v; Ui.AnimationsEnabled = v; s.Save(); });
        sp.Children.Add(Ui.Group("PURPLE", Native.SupportsBackdrop ? null : "L'effet verre demande Windows 11 (version 22H2 ou plus récente).", new[]
        {
            Ui.Row("Thème", "Auto suit le mode de Windows.", theme),
            Ui.Row("Effet verre", "La fenêtre laisse deviner ton fond d'écran, flouté.", glass),
            Ui.Row("Animations", null, anim),
        }));

        int count = Reg.ChangeCount;
        sp.Children.Add(Ui.Group("SAUVEGARDE",
            "Avant de toucher à un réglage, Purple note sa valeur d'origine. « Tout restaurer » remet Windows exactement comme avant.",
            new[]
            {
                Ui.Row("Réglages modifiés par Purple", null, Ui.Text(count.ToString(), 15, "SubText")),
                Ui.Row("Tout restaurer", null, null, count > 0 ? () => RestoreAll(mw) : null, null, count > 0 ? "Red" : "Tertiary"),
            }));

        var updateLabel = Ui.Text("", 15, "SubText");
        sp.Children.Add(Ui.Group("MISES À JOUR", null, new[]
        {
            Ui.Row("Version " + Installer.Version, "Les nouvelles versions s'installent comme celles de Clipr.",
                Ui.Button("Rechercher", "TintedButton", () => CheckUpdate(mw))),
        }));

        var help = new List<FrameworkElement>
        {
            Ui.Row("Ouvrir le journal", null, Ui.Chevron(), () =>
            {
                try { Process.Start(new ProcessStartInfo("notepad.exe", $"\"{Log.FilePath}\"") { UseShellExecute = true }); } catch { }
            }),
            Ui.Row("Dossier des fonds d'écran", null, Ui.Chevron(), () =>
            {
                Directory.CreateDirectory(Wallpapers.Folder);
                Process.Start(new ProcessStartInfo("explorer.exe", $"\"{Wallpapers.Folder}\"") { UseShellExecute = true });
            }),
        };
        if (Installer.IsRunningInstalled)
            help.Add(Ui.Row("Désinstaller Purple", null, null, () =>
                mw.Confirm("Désinstaller Purple ?", "Windows retrouve d'abord ses réglages d'origine, puis Purple est supprimé.", "Désinstaller", () =>
                {
                    Installer.Uninstall(restoreWindows: true);
                    Application.Current.Shutdown();
                }, destructive: true), null, "Red"));
        sp.Children.Add(Ui.Group("AIDE", null, help));
        return sp;
    }

    public static async void CheckUpdate(MainWindow mw)
    {
        mw.Toast("Recherche d'une mise à jour…");
        var r = await Updater.CheckAsync();
        if (r == null) { mw.Toast("Purple est à jour"); return; }
        mw.Confirm($"Purple {r.Version} est disponible", string.IsNullOrWhiteSpace(r.Notes) ? "Une nouvelle version est prête." : r.Notes, "Mettre à jour", async () =>
        {
            try
            {
                mw.Toast("Téléchargement de la mise à jour…");
                var path = await Updater.DownloadAsync(r, new Progress<double>(_ => { }), CancellationToken.None);
                Updater.Launch(path);
                Application.Current.Shutdown();
            }
            catch (Exception ex) { mw.Toast(ex.Message, false); }
        });
    }
}
