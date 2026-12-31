using System.IO;
using System.Text.Json;
using System.Windows;
using SpellToPlay.Models;
using SpellToPlay.Services;
using SpellToPlay.ViewModels;
using SpellToPlay.Views;

namespace SpellToPlay;

public partial class App : Application
{
    private const string SingleInstanceName = @"Local\SpellToPlay.SingleInstance";
    private Mutex? _singleInstance;
    private MainViewModel? _main;

    /// <summary>True once the parent has chosen to exit or Windows is shutting down. Windows may then close.</summary>
    public static bool AllowClose { get; private set; }

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // Windows are hidden or minimised rather than closed, so only an explicit exit ends the app.
        ShutdownMode = ShutdownMode.OnExplicitShutdown;

        // Only one copy may run, otherwise two timers would fight over the same file.
        _singleInstance = new Mutex(initiallyOwned: true, SingleInstanceName, out var isFirstInstance);
        if (!isFirstInstance)
        {
            _singleInstance.Dispose();
            _singleInstance = null;
            MessageBox.Show("Spell to Play is already running.", "Spell to Play",
                MessageBoxButton.OK, MessageBoxImage.Information);
            Shutdown();
            return;
        }

        DispatcherUnhandledException += (_, args) =>
        {
            MessageBox.Show(
                $"Something went wrong, but your work is safe.\n\n{args.Exception.Message}",
                "Spell to Play", MessageBoxButton.OK, MessageBoxImage.Warning);
            args.Handled = true;
        };

        // Installed: protected data, saved through the watchdog service. Not installed: per-user files.
        IDataWriter writer = AppPaths.IsProtected
            ? new ServiceDataWriter(new WatchdogClient(ProtectedPaths.PipeName))
            : new LocalDataWriter(AppPaths.SharedDataFolder, AppPaths.TimerStatePath, AppPaths.ParentSecretPath);

        // Words, settings, pictures and progress. When not installed, first run copies the app's defaults.
        DataStore store;
        try
        {
            store = DataStore.Open(AppPaths.SharedDataFolder, AppPaths.ProgressFolder, AppContext.BaseDirectory,
                writer, seedDefaults: !AppPaths.IsProtected);
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            MessageBox.Show(
                $"The word list or settings could not be loaded.\n\n{ex.Message}",
                "Spell to Play", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(1);
            return;
        }

        var secret = PinService.Load(AppPaths.ParentSecretPath);
        if (secret is null && AppPaths.IsProtected)
        {
            // The installer always sets the PIN. Never let the child's account create one.
            MessageBox.Show(
                "Spell to Play has not been fully set up. Please ask a parent to run the installer again.",
                "Spell to Play", MessageBoxButton.OK, MessageBoxImage.Warning);
            Shutdown(1);
            return;
        }

        if (secret is null)
        {
            // Not installed, first run: the parent chooses a PIN before anything else.
            if (PinWindow.CreatePin(owner: null) is not { } created)
            {
                Shutdown();
                return;
            }

            secret = created.Secret;
            writer.SetPin("", secret);
        }

        var state = JsonStorage.LoadOrDefault<TimerState>(AppPaths.TimerStatePath);
        if (state.IsRunning)
        {
            // Last time the app did not close properly (Task Manager, crash or power loss).
            state.UnexpectedExitCount++;
            state.LastUnexpectedExitUtc = state.LastSavedUtc ?? DateTime.UtcNow;
        }

        state.IsRunning = true;

        _main = new MainViewModel(store, new TimerService(state, store.Settings), secret, writer, AppPaths.IsProtected);
        _main.Save();

        var window = new MainWindow { DataContext = _main };
        if (e.Args.Contains(StartupService.BackgroundArgument))
        {
            window.WindowState = WindowState.Minimized;
        }

        window.Show();
        _ = new MiniTimerWindow(_main); // shows and hides itself
        _main.Start();
    }

    /// <summary>Parent chose "Exit" after entering the PIN.</summary>
    public void ExitCleanly()
    {
        AllowClose = true;
        _main?.PrepareForExit();
        Shutdown();
    }

    protected override void OnSessionEnding(SessionEndingCancelEventArgs e)
    {
        // Never block Windows from signing out or shutting down.
        AllowClose = true;
        _main?.PrepareForExit();
        base.OnSessionEnding(e);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _main?.SaveOnExit();
        if (_singleInstance is not null)
        {
            _singleInstance.ReleaseMutex();
            _singleInstance.Dispose();
        }

        base.OnExit(e);
    }
}
