using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using PurpleOS.Shell;

namespace PurpleOS.UI;

public static partial class Pages
{
    /// <summary>"Bureau": the PurpleOS desktop on Windows itself (Dock, menu bar, Control Center).</summary>
    public static FrameworkElement Desktop(MainWindow mw)
    {
        var s = mw.Settings;
        var app = (App)Application.Current;
        var sp = PageRoot("Bureau", "Un Dock et une barre de menus en verre, directement sur Windows. Tout se désactive en un geste et Windows revient comme avant.");

        void Apply()
        {
            s.Save();
            app.Shell.Apply();
        }

        var dock = Ui.Switch(s.DockEnabled, (v, _) => { s.DockEnabled = v; Apply(); mw.Refresh(); });
        var bar = Ui.Switch(s.MenuBarEnabled, (v, _) => { s.MenuBarEnabled = v; Apply(); });
        sp.Children.Add(Ui.Group("BUREAU PURPLEOS",
            "La barre de menus donne l'heure, la batterie, le réseau, le son et le Centre de contrôle. PurpleOS démarre avec Windows tant que l'un des deux est activé.",
            new[]
            {
                Ui.Row("Dock", "Remplace la barre des tâches, en bas de l'écran.", dock, null,
                    Ui.Tile("M3,16 L21,16 L21,20 L3,20 Z M7,18 L7.1,18 M12,18 L12.1,18 M17,18 L17.1,18", "#FF375F", "#BF5AF2", 30)),
                Ui.Row("Barre de menus et Centre de contrôle", "En haut de l'écran.", bar, null,
                    Ui.Tile("M3,4 L21,4 L21,8 L3,8 Z M15,12 L21,12 L21,20 L15,20 Z", "#0A84FF", "#5E5CE6", 30)),
            }));

        if (s.DockEnabled)
        {
            var magnify = Ui.Switch(s.DockMagnify, (v, _) => { s.DockMagnify = v; s.Save(); });
            var sizes = new[] { 40, 52, 64 };
            int idx = Array.IndexOf(sizes, s.DockSize);
            var size = Ui.Segmented(new[] { "Petit", "Moyen", "Grand" }, idx < 0 ? 1 : idx, i =>
            {
                s.DockSize = sizes[i];
                Apply();
                return true;
            });
            var hide = Ui.Switch(s.HideTaskbar, (v, _) => { s.HideTaskbar = v; Apply(); });
            sp.Children.Add(Ui.Group("DOCK", null, new[]
            {
                Ui.Row("Agrandissement", "Les icônes grandissent sous la souris.", magnify),
                Ui.Row("Taille des icônes", null, size),
                Ui.Row("Masquer la barre des tâches Windows", "Elle revient dès que le Dock est désactivé ou que PurpleOS se ferme.", hide),
            }));

            var rows = new List<FrameworkElement>();
            foreach (var path in app.Shell.DockApps())
            {
                var p = path;
                FrameworkElement icon;
                var src = ShellIcon.Get(p, 64);
                if (src != null)
                {
                    var img = new Image { Source = src, Width = 30, Height = 30 };
                    RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
                    icon = img;
                }
                else icon = Ui.Tile("M5,5 L19,5 L19,19 L5,19 Z", "#8E8E93", "#48484A", 30);
                rows.Add(Ui.Row(System.IO.Path.GetFileNameWithoutExtension(p), null,
                    Ui.Button("Retirer", "GrayButton", () => { app.Shell.Unpin(p); mw.Refresh(); }), null, icon));
            }
            rows.Add(Ui.Row("Ajouter une app…", null, Ui.Chevron(), () =>
            {
                var dlg = new Microsoft.Win32.OpenFileDialog
                {
                    Title = "Ajouter au Dock",
                    Filter = "Applications et raccourcis|*.exe;*.lnk",
                    InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.CommonStartMenu),
                    DereferenceLinks = false,
                };
                if (dlg.ShowDialog(mw) == true) { app.Shell.Pin(dlg.FileName); mw.Refresh(); }
            }, null, "Accent"));
            sp.Children.Add(Ui.Group("APPS DANS LE DOCK",
                "Clic droit sur une icône du Dock pour la déplacer ou la retirer. Les apps ouvertes s'ajoutent toutes seules à droite.", rows));
        }

        var anim = Ui.Switch(s.Animations, (v, _) => { s.Animations = v; Ui.AnimationsEnabled = v; s.Save(); });
        sp.Children.Add(Ui.Group("ANIMATIONS",
            "Désactivées, tout s'affiche instantanément : utile sur un PC peu puissant.",
            new[] { Ui.Row("Animations", null, anim) }));
        return sp;
    }
}
