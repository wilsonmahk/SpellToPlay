using System.ComponentModel;
using System.Windows;
using System.Windows.Threading;
using SpellToPlay.ViewModels;

namespace SpellToPlay.Views;

/// <summary>
/// Full-screen rest break with a countdown. Like the locked challenge it stays on top and ignores Alt+F4,
/// but it is not a system lock: Ctrl+Alt+Delete, Task Manager and sign-out still work.
/// It closes itself when the rest is over (or a parent ends it), and the spelling challenge follows.
/// </summary>
public partial class RestWindow : Window
{
    private readonly Action<Window> _showParentOptions;
    private readonly DispatcherTimer _keepInFront = new() { Interval = TimeSpan.FromMilliseconds(750) };

    /// <param name="showParentOptions">Asks for the PIN and opens Parent options, owned by the given window.</param>
    public RestWindow(MainViewModel viewModel, Action<Window> showParentOptions)
    {
        InitializeComponent();
        DataContext = viewModel;
        _showParentOptions = showParentOptions;
        viewModel.PropertyChanged += OnViewModelPropertyChanged;
        _keepInFront.Tick += (_, _) => KeepInFront();
        Deactivated += (_, _) => Dispatcher.BeginInvoke(KeepInFront, DispatcherPriority.Background);
        Loaded += (_, _) => _keepInFront.Start();
    }

    private MainViewModel ViewModel => (MainViewModel)DataContext;

    private void OnParent(object sender, RoutedEventArgs e)
    {
        _showParentOptions(this);
        CloseIfRestOver();
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (string.IsNullOrEmpty(e.PropertyName) || e.PropertyName == nameof(MainViewModel.IsResting))
        {
            CloseIfRestOver();
        }
    }

    private void CloseIfRestOver()
    {
        // Wait while the PIN box or Parent options is open; this runs again when they close.
        if (!ViewModel.IsResting && OwnedWindows.Count == 0 && IsLoaded)
        {
            Close();
        }
    }

    private void KeepInFront()
    {
        if (!IsLoaded || OwnedWindows.Count > 0 || App.AllowClose)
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
        if (ViewModel.IsResting && !App.AllowClose)
        {
            e.Cancel = true; // Alt+F4 and similar
        }

        base.OnClosing(e);
    }

    protected override void OnClosed(EventArgs e)
    {
        _keepInFront.Stop();
        ViewModel.PropertyChanged -= OnViewModelPropertyChanged;
        ViewModel.NotifyRestClosed();
        base.OnClosed(e);
    }
}
