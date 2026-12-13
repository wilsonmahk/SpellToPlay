using System.ComponentModel;
using System.Windows;
using System.Windows.Threading;
using SpellToPlay.Models;
using SpellToPlay.ViewModels;

namespace SpellToPlay.Views;

/// <summary>
/// Full-screen challenge. When locked it stays on top, comes back to the front if the child switches away,
/// and ignores Esc and Alt+F4. Only finishing the spelling or the parent PIN closes it.
/// This is deliberately not a system lock: Ctrl+Alt+Delete, Task Manager and sign-out still work,
/// and Windows Family Safety is the backstop for screen time.
/// </summary>
public partial class ChallengeWindow : Window
{
    private readonly ParentSecret _parentSecret;
    private readonly DispatcherTimer _keepInFront = new() { Interval = TimeSpan.FromMilliseconds(750) };

    public ChallengeWindow(ParentSecret parentSecret)
    {
        InitializeComponent();
        _parentSecret = parentSecret;
        _keepInFront.Tick += (_, _) => KeepInFront();
        Loaded += (_, _) => AnswerBox.Focus();
        Deactivated += (_, _) => Dispatcher.BeginInvoke(KeepInFront, DispatcherPriority.Background);
        DataContextChanged += OnDataContextChanged;
    }

    private ChallengeViewModel? ViewModel => DataContext as ChallengeViewModel;

    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (e.OldValue is ChallengeViewModel oldVm)
        {
            oldVm.CloseRequested -= OnCloseRequested;
            oldVm.AnswerRejected -= OnAnswerRejected;
            oldVm.PropertyChanged -= OnViewModelPropertyChanged;
            oldVm.ParentUnlockRequested -= OnParentUnlockRequested;
        }

        if (e.NewValue is ChallengeViewModel newVm)
        {
            newVm.CloseRequested += OnCloseRequested;
            newVm.AnswerRejected += OnAnswerRejected;
            newVm.PropertyChanged += OnViewModelPropertyChanged;
            newVm.ParentUnlockRequested += OnParentUnlockRequested;

            Topmost = newVm.IsLocked;
            if (newVm.IsLocked)
            {
                _keepInFront.Start();
            }
            else
            {
                _keepInFront.Stop();
            }
        }
    }

    private void KeepInFront()
    {
        // Leave the parent PIN box alone, and do nothing once closing.
        if (ViewModel is not { IsLocked: true } || !IsLoaded || OwnedWindows.Count > 0 || App.AllowClose)
        {
            return;
        }

        if (WindowState != WindowState.Maximized)
        {
            WindowState = WindowState.Maximized;
        }

        Topmost = true;
        if (!IsActive)
        {
            Activate();
        }
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        if (ViewModel is { CanClose: false } && !App.AllowClose)
        {
            e.Cancel = true; // Alt+F4 and similar
        }

        base.OnClosing(e);
    }

    protected override void OnClosed(EventArgs e)
    {
        _keepInFront.Stop();
        ViewModel?.NotifyClosed();
        base.OnClosed(e);
    }

    private void OnCloseRequested(object? sender, EventArgs e) => Close();

    private void OnParentUnlockRequested(object? sender, EventArgs e)
    {
        if (PinWindow.Verify(this, _parentSecret))
        {
            ViewModel?.UnlockByParent();
        }
        else
        {
            AnswerBox.Focus();
        }
    }

    // Select the wrong answer so the child can simply retype it, or fix one letter.
    private void OnAnswerRejected(object? sender, EventArgs e) =>
        Dispatcher.BeginInvoke(() =>
        {
            AnswerBox.Focus();
            AnswerBox.SelectAll();
        }, DispatcherPriority.Input);

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (ViewModel is { IsComplete: true })
        {
            Dispatcher.BeginInvoke(() => FinishButton.Focus(), DispatcherPriority.Input);
        }
    }
}
