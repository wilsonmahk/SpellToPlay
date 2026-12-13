using System.Windows;
using SpellToPlay.Models;
using SpellToPlay.Services;

namespace SpellToPlay.Views;

/// <summary>
/// Asks for the parent PIN, or creates one on first run. After 5 wrong tries it pauses for a minute,
/// so guessing a PIN is slow.
/// </summary>
public partial class PinWindow : Window
{
    private const int MaxFailures = 5;
    private static readonly TimeSpan LockoutTime = TimeSpan.FromMinutes(1);
    private static int _failures;
    private static DateTime _lockedUntilUtc;

    private readonly ParentSecret? _secretToCheck;

    private PinWindow(ParentSecret? secretToCheck, Window? owner, bool isChange = false)
    {
        InitializeComponent();
        _secretToCheck = secretToCheck;

        if (owner is not null)
        {
            Owner = owner;
        }
        else
        {
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
        }

        if (secretToCheck is null)
        {
            HeadingText.Text = isChange ? "Choose a new parent PIN" : "Welcome! Choose a parent PIN";
            MessageText.Text = $"You will need this PIN to unlock a spelling challenge, change options or close the app. " +
                               $"Use {PinService.MinLength} to {PinService.MaxLength} digits, and keep it secret.";
        }
        else
        {
            HeadingText.Text = "Parent PIN";
            MessageText.Text = "Grown-ups only: enter the parent PIN.";
            ConfirmPanel.Visibility = Visibility.Collapsed;
        }

        Loaded += (_, _) => PinBox.Focus();
    }

    /// <summary>The new PIN's hash, after a successful setup.</summary>
    public ParentSecret? CreatedSecret { get; private set; }

    /// <summary>The PIN that was typed, once it has been accepted.</summary>
    public string? AcceptedPin { get; private set; }

    /// <summary>Returns true if the parent entered the correct PIN.</summary>
    public static bool Verify(Window? owner, ParentSecret secret) => AskForPin(owner, secret) is not null;

    /// <summary>Returns the PIN if the parent entered it correctly, or null if they cancelled.</summary>
    public static string? AskForPin(Window? owner, ParentSecret secret)
    {
        var window = new PinWindow(secret, owner);
        return window.ShowDialog() == true ? window.AcceptedPin : null;
    }

    /// <summary>Asks the parent to choose a PIN. Returns null if they cancel.</summary>
    public static (ParentSecret Secret, string Pin)? CreatePin(Window? owner, bool isChange = false)
    {
        var window = new PinWindow(null, owner, isChange);
        return window.ShowDialog() == true && window.CreatedSecret is not null && window.AcceptedPin is not null
            ? (window.CreatedSecret, window.AcceptedPin)
            : null;
    }

    private void OnOk(object sender, RoutedEventArgs e)
    {
        if (_secretToCheck is null)
        {
            CreateNewPin();
        }
        else
        {
            CheckPin(_secretToCheck);
        }
    }

    private void CreateNewPin()
    {
        if (!PinService.IsValidFormat(PinBox.Password))
        {
            ShowError($"Please use {PinService.MinLength} to {PinService.MaxLength} digits (numbers only).");
            return;
        }

        if (PinBox.Password != ConfirmBox.Password)
        {
            ShowError("The two PINs do not match. Please type them again.");
            ConfirmBox.Clear();
            ConfirmBox.Focus();
            return;
        }

        CreatedSecret = PinService.Create(PinBox.Password);
        AcceptedPin = PinBox.Password;
        DialogResult = true;
    }

    private void CheckPin(ParentSecret secret)
    {
        var wait = _lockedUntilUtc - DateTime.UtcNow;
        if (wait > TimeSpan.Zero)
        {
            ShowError($"Too many tries. Please wait {Math.Ceiling(wait.TotalSeconds)} seconds.");
            return;
        }

        if (PinService.Verify(PinBox.Password, secret))
        {
            _failures = 0;
            AcceptedPin = PinBox.Password;
            DialogResult = true;
            return;
        }

        _failures++;
        if (_failures >= MaxFailures)
        {
            _failures = 0;
            _lockedUntilUtc = DateTime.UtcNow + LockoutTime;
            ShowError($"Too many tries. Please wait {LockoutTime.TotalSeconds} seconds.");
        }
        else
        {
            ShowError("That PIN is not right.");
        }

        PinBox.Clear();
        PinBox.Focus();
    }

    private void ShowError(string message) => ErrorText.Text = message;
}
