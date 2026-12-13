using System.Text.Json;
using SpellToPlay.Models;

namespace SpellToPlay.Services;

/// <summary>
/// Used by the watchdog service to change protected data on the app's behalf.
/// Parent-controlled changes need the correct PIN; repeated wrong PINs are paused for a minute.
/// The timer can be saved without a PIN, but never with more time than the settings allow.
/// </summary>
public sealed class ProtectedDataService
{
    private const int MaxFailures = 5;
    private const int MaxWords = 5000;
    private static readonly TimeSpan LockoutTime = TimeSpan.FromMinutes(1);

    private readonly Func<DateTime> _utcNow;
    private readonly Lock _gate = new();
    private int _failures;
    private DateTime _lockedUntilUtc;

    public ProtectedDataService(string root, Func<DateTime>? utcNow = null)
    {
        Root = root;
        _utcNow = utcNow ?? (() => DateTime.UtcNow);
    }

    public string Root { get; }

    public bool CheckPin(string? pin, out string error)
    {
        lock (_gate)
        {
            var wait = _lockedUntilUtc - _utcNow();
            if (wait > TimeSpan.Zero)
            {
                error = $"Too many wrong PINs. Please wait {Math.Ceiling(wait.TotalSeconds)} seconds.";
                return false;
            }

            var secret = PinService.Load(ProtectedPaths.ParentSecretPath(Root));
            if (secret is not null && PinService.Verify(pin, secret))
            {
                _failures = 0;
                error = "";
                return true;
            }

            _failures++;
            if (_failures >= MaxFailures)
            {
                _failures = 0;
                _lockedUntilUtc = _utcNow() + LockoutTime;
            }

            error = secret is null ? "No parent PIN has been set up. Please run the installer again." : "The parent PIN is not right.";
            return false;
        }
    }

    public WatchdogResponse SaveTimer(string userName, TimerState? state)
    {
        if (state is null || string.IsNullOrWhiteSpace(userName))
        {
            return WatchdogResponse.Fail("The timer could not be read.");
        }

        var settings = JsonStorage.LoadOrDefault<AppSettings>(ProtectedPaths.SettingsPath(Root)).Normalised();
        var maxSeconds = Math.Max(settings.ChallengeIntervalMinutes, settings.RewardMinutes) * 60.0;
        state.RemainingSeconds = Math.Clamp(state.RemainingSeconds ?? maxSeconds, 0, maxSeconds);

        var latestRestEnd = _utcNow().AddMinutes(settings.RestMinutes);
        if (state.RestEndsUtc > latestRestEnd)
        {
            state.RestEndsUtc = latestRestEnd;
        }

        return Try(() => JsonStorage.Save(ProtectedPaths.TimerPathFor(Root, userName), state));
    }

    public WatchdogResponse SaveSettings(string? pin, AppSettings? settings) =>
        WithPin(pin, () => settings is null
            ? WatchdogResponse.Fail("The settings could not be read.")
            : Try(() => JsonStorage.Save(ProtectedPaths.SettingsPath(Root), settings.Normalised())));

    public WatchdogResponse SaveWords(string? pin, List<SpellingWord>? words) =>
        WithPin(pin, () =>
        {
            if (words is null || words.Count > MaxWords || words.Any(w => string.IsNullOrWhiteSpace(w.Word)))
            {
                return WatchdogResponse.Fail("The word list could not be read.");
            }

            if (words.Select(w => w.Id).Distinct().Count() != words.Count)
            {
                return WatchdogResponse.Fail("Two words have the same id.");
            }

            return Try(() => JsonStorage.Save(ProtectedPaths.WordsPath(Root), words));
        });

    public WatchdogResponse ImportImage(string? pin, ImageImportRequest? request) =>
        WithPin(pin, () => request is null
            ? WatchdogResponse.Fail("The picture request could not be read.")
            : Try(() => WatchdogResponse.Success(ImageImport.Copy(request.SourcePath, request.Word, Root))));

    public WatchdogResponse SetPin(string? currentPin, ParentSecret? newSecret) =>
        WithPin(currentPin, () => newSecret is null || string.IsNullOrEmpty(newSecret.Hash) || newSecret.Iterations <= 0
            ? WatchdogResponse.Fail("The new PIN could not be read.")
            : Try(() => JsonStorage.Save(ProtectedPaths.ParentSecretPath(Root), newSecret)));

    private WatchdogResponse WithPin(string? pin, Func<WatchdogResponse> action) =>
        CheckPin(pin, out var error) ? action() : WatchdogResponse.Fail(error);

    private static WatchdogResponse Try(Action action) => Try(() =>
    {
        action();
        return WatchdogResponse.Success();
    });

    private static WatchdogResponse Try(Func<WatchdogResponse> action)
    {
        try
        {
            return action();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or JsonException)
        {
            return WatchdogResponse.Fail(ex.Message);
        }
    }
}
