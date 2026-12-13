using System.ComponentModel;
using System.Windows;
using SpellToPlay.ViewModels;

namespace SpellToPlay.Views;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        DataContextChanged += (_, e) =>
        {
            if (e.OldValue is MainViewModel oldVm)
            {
                oldVm.ChallengeRequested -= OnChallengeRequested;
                oldVm.RestRequested -= OnRestRequested;
                oldVm.ParentAccessRequested -= OnParentAccessRequested;
            }

            if (e.NewValue is MainViewModel newVm)
            {
                newVm.ChallengeRequested += OnChallengeRequested;
                newVm.RestRequested += OnRestRequested;
                newVm.ParentAccessRequested += OnParentAccessRequested;
            }
        };
    }

    private MainViewModel ViewModel => (MainViewModel)DataContext;

    // Closing the window only minimises it: the timer must keep running.
    // The app really closes only through Parent options > Exit, or when Windows shuts down.
    protected override void OnClosing(CancelEventArgs e)
    {
        if (!App.AllowClose)
        {
            e.Cancel = true;
            WindowState = WindowState.Minimized;
        }

        base.OnClosing(e);
    }

    private void OnChallengeRequested(object? sender, ChallengeViewModel challenge)
    {
        // Not owned by this window: if this window is minimised, the challenge must still show.
        new ChallengeWindow(ViewModel.ParentSecret) { DataContext = challenge }.Show();
    }

    private void OnRestRequested(object? sender, EventArgs e) =>
        new RestWindow(ViewModel, ShowParentOptions).Show();

    private void OnParentAccessRequested(object? sender, EventArgs e)
    {
        if (WindowState == WindowState.Minimized)
        {
            WindowState = WindowState.Normal;
        }

        ShowParentOptions(this);
    }

    /// <summary>Asks for the PIN, then opens Parent options above <paramref name="owner"/>.</summary>
    private void ShowParentOptions(Window owner)
    {
        if (PinWindow.AskForPin(owner, ViewModel.ParentSecret) is { } pin)
        {
            new ParentWindow { DataContext = new SettingsViewModel(ViewModel.Store, ViewModel, pin), Owner = owner }.ShowDialog();
        }
    }
}
