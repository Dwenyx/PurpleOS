using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shell;

namespace PurpleOS.UI;

/// <summary>Shown by "Apps &amp; features" → Uninstall.</summary>
public sealed class UninstallWindow : Window
{
    public UninstallWindow()
    {
        Title = "Désinstaller PurpleOS";
        Width = 460; SizeToContent = SizeToContent.Height;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Background = Ui.Brush("Bg");
        FontFamily = Ui.Font("UiFont");
        WindowChrome.SetWindowChrome(this, new WindowChrome { CaptionHeight = 30, GlassFrameThickness = new Thickness(0), ResizeBorderThickness = new Thickness(0) });
        SourceInitialized += (_, _) =>
        {
            var h = new WindowInteropHelper(this).Handle;
            Native.SetDarkFrame(h, Theme.Dark);
            Native.SetRoundCorners(h);
        };

        bool restore = true;
        var sp = new StackPanel { Margin = new Thickness(34, 34, 34, 28) };
        sp.Children.Add(Ui.Text("Désinstaller PurpleOS ?", 24, "Text", FontWeights.Bold, true));
        var t = Ui.Text("L'app et ses réglages seront supprimés.", 14, "SubText");
        t.Margin = new Thickness(0, 10, 0, 16);
        sp.Children.Add(t);
        var row = new DockPanel();
        var sw = Ui.Switch(true, (v, _) => restore = v);
        DockPanel.SetDock(sw, Dock.Right);
        row.Children.Add(sw);
        var label = Ui.Text("Remettre Windows comme avant PurpleOS", 14);
        label.VerticalAlignment = VerticalAlignment.Center;
        row.Children.Add(label);
        sp.Children.Add(row);

        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 26, 0, 0) };
        var cancel = Ui.Button("Garder PurpleOS", "GrayButton", Close);
        var go = Ui.Button("Désinstaller", "PrimaryButton", () =>
        {
            Installer.Uninstall(restore);
            sp.Children.Clear();
            var done = Ui.Text("PurpleOS a été désinstallé. À bientôt !", 15);
            sp.Children.Add(done);
            Ui.Enter(done);
            Ui.After(1600, Close);
        });
        go.Margin = new Thickness(10, 0, 0, 0);
        buttons.Children.Add(cancel);
        buttons.Children.Add(go);
        sp.Children.Add(buttons);
        Content = sp;
        Ui.Enter(sp);
    }
}
