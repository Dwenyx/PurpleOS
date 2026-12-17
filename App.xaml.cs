using System.Windows;
using PurpleOS.Shell;
using PurpleOS.UI;

namespace PurpleOS;

public partial class App : Application
{
    private Mutex? _mutex;
    private EventWaitHandle? _showSignal;
    private MainWindow? _window;
    private AppSettings _settings = new();
    private ShellService? _shell;

    /// <summary>The PurpleOS desktop (Dock, menu bar). Exists once the installed app is running.</summary>
    public ShellService Shell => _shell ??= new ShellService(_settings);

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
        AppDomain.CurrentDomain.UnhandledException += (_, ex) =>
        {
            Log.Write("Unhandled: " + ex.ExceptionObject);
            Taskbar.Restore(_settings); // never leave Windows without its taskbar
        };
        AppDomain.CurrentDomain.ProcessExit += (_, _) => { if (_shell != null) Taskbar.Restore(_settings); };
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
                Dispatcher.BeginInvoke(() => ShowMain());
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
        bool quiet = args.Contains("--shell");
        if (quiet && !_settings.ShellActive) quiet = false; // desktop switched off since: open normally
        if (_settings.ShellActive) Shell.Apply();
        else if (_settings.TaskbarPrevState >= 0) Taskbar.Restore(_settings); // PurpleOS was stopped abruptly while it hid the taskbar
        if (quiet) Log.Write("Started with Windows: PurpleOS desktop only");
        else SplashWindow.Run(() => { Open(-1); OfferDesktop(); });
        _ = CheckUpdateQuietly();
    }

    /// <summary>Opens the main window, or brings it to the front, optionally on a page.</summary>
    public void ShowMain(int page = -1)
    {
        if (_window == null) { Open(page); return; }
        if (_window.WindowState == WindowState.Minimized) _window.WindowState = WindowState.Normal;
        _window.Activate();
        if (page >= 0) _window.Navigate(page);
    }

    /// <summary>Closes everything: the Dock and menu bar go away and the Windows taskbar comes back.</summary>
    public void Quit()
    {
        StopShell();
        Shutdown();
    }

    public void StopShell()
    {
        try { _shell?.Stop(); } catch (Exception ex) { Log.Write("Stop shell: " + ex.Message); }
        Taskbar.Restore(_settings);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        if (_shell != null) StopShell();
        base.OnExit(e);
    }

    /// <summary>First launch of 0.2: suggest the new Dock and menu bar once.</summary>
    private void OfferDesktop()
    {
        if (_settings.ShellOffered || _settings.ShellActive) return;
        Ui.After(3500, () =>
        {
            if (_window == null || _pendingUpdate != null) return; // the update offer comes first
            _settings.ShellOffered = true;
            _settings.Save();
            _window.Confirm("Essayer le bureau PurpleOS ?",
                "Un Dock en verre dont les icônes grandissent sous la souris, et une barre de menus avec un Centre de contrôle. La barre des tâches Windows revient dès que vous le désactivez (rubrique Bureau).",
                "Activer", () =>
                {
                    _settings.DockEnabled = true;
                    _settings.MenuBarEnabled = true;
                    _settings.Save();
                    Shell.Apply();
                });
        });
    }

    private void Open(int page)
    {
        _window = new MainWindow(_settings, page);
        var w = _window;
        w.Closed += (_, _) =>
        {
            if (_reopening) return;
            if (_window == w) _window = null;
            // the Dock and menu bar keep running when the window is closed
            if (_settings.ShellActive) return;
            Shutdown();
        };
        _window.Show();
        _window.Activate();
        OfferPendingUpdate();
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

    private Updater.Release? _pendingUpdate;
    private bool _updateOffered;

    /// <summary>At launch, a new version on GitHub is offered right away (one click to install), like Clipr.</summary>
    private async Task CheckUpdateQuietly()
    {
        await Task.Delay(1500);
        try { _pendingUpdate = await Updater.CheckAsync(); }
        catch (Exception ex) { Log.Write("Update check: " + ex.Message); }
        if (_pendingUpdate != null) Log.Write($"Update available: {_pendingUpdate.Version}");
        OfferPendingUpdate();
    }

    /// <summary>Shows the update offer once the main window is on screen (after a quiet start, when it is opened).</summary>
    private void OfferPendingUpdate()
    {
        if (_pendingUpdate == null || _updateOffered || _window == null) return;
        _updateOffered = true;
        var w = _window;
        Ui.After(w.IsLoaded ? 200 : 900, () => Pages.OfferUpdate(w, _pendingUpdate));
    }
}
