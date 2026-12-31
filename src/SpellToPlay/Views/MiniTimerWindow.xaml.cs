using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using SpellToPlay.ViewModels;

namespace SpellToPlay.Views;

/// <summary>
/// The small time-left label at the top of the main screen, shown over games and other programs.
/// Mouse clicks pass through it and it never takes the keyboard, so it cannot interrupt a game.
/// It is an ordinary window: it does not touch or read any other program.
/// </summary>
public partial class MiniTimerWindow : Window
{
    private const int GwlExStyle = -20;
    private const long WsExTransparent = 0x20;      // clicks go to whatever is underneath
    private const long WsExToolWindow = 0x80;       // not in Alt+Tab
    private const long WsExNoActivate = 0x08000000; // never takes the keyboard
    private const uint SwpNoSize = 0x1;
    private const uint SwpNoMove = 0x2;
    private const uint SwpNoActivate = 0x10;
    private static readonly IntPtr HwndTopmost = new(-1);

    private readonly MainViewModel _viewModel;
    private readonly IntPtr _handle;

    public MiniTimerWindow(MainViewModel viewModel)
    {
        InitializeComponent();
        DataContext = _viewModel = viewModel;

        _handle = new WindowInteropHelper(this).EnsureHandle();
        var style = GetWindowLongPtr(_handle, GwlExStyle).ToInt64();
        SetWindowLongPtr(_handle, GwlExStyle, new IntPtr(style | WsExTransparent | WsExToolWindow | WsExNoActivate));

        SizeChanged += (_, _) => PlaceAtTopCentre();
        viewModel.PropertyChanged += OnViewModelPropertyChanged;
        Refresh();
    }

    // The view model reports the time every second, which also keeps the label in place and on top.
    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (string.IsNullOrEmpty(e.PropertyName) || e.PropertyName == nameof(MainViewModel.ShowMiniTimer))
        {
            Refresh();
        }
    }

    private void Refresh()
    {
        if (App.AllowClose)
        {
            return;
        }

        if (!_viewModel.ShowMiniTimer)
        {
            Hide();
            return;
        }

        if (!IsVisible)
        {
            Show();
        }

        // Games can change the screen size, or put themselves on top.
        PlaceAtTopCentre();
        SetWindowPos(_handle, HwndTopmost, 0, 0, 0, 0, SwpNoSize | SwpNoMove | SwpNoActivate);
    }

    private void PlaceAtTopCentre()
    {
        Left = (SystemParameters.PrimaryScreenWidth - ActualWidth) / 2;
        Top = 0;
    }

    // Only closes with the app.
    protected override void OnClosing(CancelEventArgs e)
    {
        e.Cancel = !App.AllowClose;
        base.OnClosing(e);
    }

    protected override void OnClosed(EventArgs e)
    {
        _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
        base.OnClosed(e);
    }

    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
    private static extern IntPtr GetWindowLongPtr(IntPtr window, int index);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
    private static extern IntPtr SetWindowLongPtr(IntPtr window, int index, IntPtr value);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int width, int height, uint flags);
}
