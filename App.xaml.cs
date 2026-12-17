using System.Windows;
using PurpleOS.UI;

namespace PurpleOS;

public partial class App : Application
{
    private Mutex? _mutex;
    private EventWaitHandle? _showSignal;
    private MainWindow? _window;
    private AppSettings _settings = new();

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        try { StartupCore(e); }
        catch (Exception ex) { Fatal(ex); }
    }

    private void Fatal(Exception ex)
    {
        Log.Write("Startup failed: " + ex);
        try { MessageBox.Show("PurpleOS n'a pas pu démarrer.\n\n" + ex.Message + "\n\nDétails dans " + Log.FilePath, "PurpleOS", MessageBoxButton.OK, MessageBoxImage.Error); } catch { }
        Shutdown(1);
    }

    private void StartupCore(StartupEventArgs e)
    {
        DispatcherUnhandledException += (_, ex) => { Log.Write("UI exception: " + ex.Exception); ex.Handled = true; };
        AppDomain.CurrentDomain.UnhandledException += (_, ex) => Log.Write("Unhandled: " + ex.ExceptionObject);
        var args = e.Args.Select(a => a.ToLowerInvariant()).ToHashSet();
        _settings = AppSettings.Load();
        Ui.AnimationsEnabled = _settings.Animations;
        Theme.Apply(_settings);

        if (args.Contains("--uninstall"))
        {
            new UninstallWindow().Show();
            return;
        }

        // PurpleOS-Setup.exe, or PurpleOS.exe outside its install folder: show the installer.
#if SETUP
        bool installer = true;
#else
        bool installer = !args.Contains("--portable") && !Installer.IsRunningInstalled;
#endif
        if (installer)
        {
            bool update = args.Contains("--update");
            ShutdownMode = ShutdownMode.OnExplicitShutdown;
            void ShowSetup()
            {
                var w = new SetupWindow(update);
                w.Closed += (_, _) => Shutdown();
                w.Show();
            }
            if (update) ShowSetup(); else SplashWindow.Run(ShowSetup);
            return;
        }

        _mutex = new Mutex(true, "PurpleOS.SingleInstance", out bool first);
        _showSignal = new EventWaitHandle(false, EventResetMode.AutoReset, "PurpleOS.ShowWindow");
        if (!first)
        {
            _showSignal.Set(); // ask the running PurpleOS to come to the front
            Shutdown();
            return;
        }
        new Thread(() =>
        {
            while (_showSignal.WaitOne())
                Dispatcher.BeginInvoke(() =>
                {
                    if (_window == null) return;
                    if (_window.WindowState == WindowState.Minimized) _window.WindowState = WindowState.Normal;
                    _window.Activate();
                });
        }) { IsBackground = true, Name = "PurpleOS show signal" }.Start();

        // follow Windows' light/dark mode live when PurpleOS's theme is on Auto
        Microsoft.Win32.SystemEvents.UserPreferenceChanged += (_, ev) =>
        {
            if (ev.Category == Microsoft.Win32.UserPreferenceCategory.General && _settings.Mode == "Auto")
                Dispatcher.BeginInvoke(() =>
                {
                    if (Theme.ResolveDark(_settings) != Theme.Dark) Theme.Apply(_settings);
                });
        };

        ShutdownMode = ShutdownMode.OnExplicitShutdown;
        SplashWindow.Run(() => Open(-1));
        _ = CheckUpdateQuietly();
    }

    private void Open(int page)
    {
        _window = new MainWindow(_settings, page);
        _window.Closed += (_, _) =>
        {
            if (_reopening) return;
            Shutdown();
        };
        _window.Show();
        _window.Activate();
    }

    private bool _reopening;

    /// <summary>Recreates the main window (the glass effect can only change on a new window).</summary>
    public void Reopen(MainWindow old, int page)
    {
        _reopening = true;
        var bounds = new Rect(old.Left, old.Top, old.Width, old.Height);
        var state = old.WindowState;
        Open(page);
        _window!.WindowStartupLocation = WindowStartupLocation.Manual;
        _window.Left = bounds.Left; _window.Top = bounds.Top; _window.Width = bounds.Width; _window.Height = bounds.Height;
        _window.WindowState = state;
        old.Close();
        _reopening = false;
    }

    private async Task CheckUpdateQuietly()
    {
        await Task.Delay(6000);
        var r = await Updater.CheckAsync();
        if (r != null && _window != null)
            _window.Toast($"PurpleOS {r.Version} est disponible : Réglages de PurpleOS > Rechercher.");
    }
}
