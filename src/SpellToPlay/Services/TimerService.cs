using SpellToPlay.Models;

namespace SpellToPlay.Services;

/// <summary>Where the child is in the cycle: using the computer, then a rest, then the spelling challenge.</summary>
public enum TimerPhase
{
    Using,
    Resting,
    ChallengeDue,
}

/// <summary>
/// The cycle: computer time counts down, then a rest (if set), then a spelling challenge, which earns more time.
/// Computer time is elapsed session time while the app runs; sleep and power-off are not counted.
/// Rest time is real clock time, so being away from the computer, or having it switched off, counts as rest.
/// </summary>
public sealed class TimerService
{
    /// <summary>
    /// A gap longer than this between ticks means the computer was asleep (or the app was frozen),
    /// so that gap is not counted.
    /// </summary>
    public static readonly TimeSpan MaxTickGap = TimeSpan.FromMinutes(1);

    private readonly Func<DateTime> _utcNow;
    private AppSettings _settings;
    private DateTime _lastTickUtc;

    public TimerService(TimerState state, AppSettings settings, Func<DateTime>? utcNow = null)
    {
        State = state;
        _settings = settings;
        _utcNow = utcNow ?? (() => DateTime.UtcNow);
        _lastTickUtc = _utcNow();

        // First run: start with a full interval.
        State.RemainingSeconds ??= settings.ChallengeIntervalMinutes * 60.0;
        ClampToSettings();
    }

    /// <summary>The parent saved new settings: use them from now on.</summary>
    public void UpdateSettings(AppSettings settings)
    {
        var old = _settings;
        _settings = settings;
        ClampToSettings();

        // A parent lowering a time expects the current countdown to get shorter straight away,
        // even if the other setting is still longer.
        var lowered = new List<double>();
        if (settings.ChallengeIntervalMinutes < old.ChallengeIntervalMinutes)
        {
            lowered.Add(settings.ChallengeIntervalMinutes * 60.0);
        }

        if (settings.RewardMinutes < old.RewardMinutes)
        {
            lowered.Add(settings.RewardMinutes * 60.0);
        }

        if (lowered.Count > 0)
        {
            State.RemainingSeconds = Math.Min(State.RemainingSeconds ?? 0, lowered.Max());
        }
    }

    // If the parent shortened the times, do not leave more time than the new settings allow.
    private void ClampToSettings()
    {
        var maxSeconds = Math.Max(_settings.ChallengeIntervalMinutes, _settings.RewardMinutes) * 60.0;
        State.RemainingSeconds = Math.Clamp(State.RemainingSeconds ?? 0, 0, maxSeconds);

        if (State.RestEndsUtc is { } restEnds)
        {
            if (_settings.RestMinutes <= 0)
            {
                // Rests were switched off: go straight to the spelling.
                State.RestEndsUtc = null;
                State.ChallengePending = true;
            }
            else
            {
                // Never longer than the rest setting (also covers the clock having been moved).
                var latest = _utcNow().AddMinutes(_settings.RestMinutes);
                if (restEnds > latest)
                {
                    State.RestEndsUtc = latest;
                }
            }
        }
    }

    public TimerState State { get; }

    public TimeSpan Remaining => TimeSpan.FromSeconds(Math.Ceiling(Math.Max(0, State.RemainingSeconds ?? 0)));

    public bool IsChallengeDue => State.ChallengePending;

    public TimerPhase Phase =>
        State.ChallengePending ? TimerPhase.ChallengeDue
        : State.RestEndsUtc is not null ? TimerPhase.Resting
        : TimerPhase.Using;

    /// <summary>Rest time left (zero when not resting).</summary>
    public TimeSpan RestRemaining => State.RestEndsUtc is { } end
        ? TimeSpan.FromSeconds(Math.Ceiling(Math.Max(0, (end - _utcNow()).TotalSeconds)))
        : TimeSpan.Zero;

    /// <summary>
    /// Counts the time since the last tick. Returns true when the phase changes
    /// (computer time ran out, or the rest finished).
    /// </summary>
    public bool Tick()
    {
        var now = _utcNow();
        var gap = now - _lastTickUtc;
        _lastTickUtc = now;

        if (State.ChallengePending)
        {
            return false;
        }

        if (State.RestEndsUtc is { } restEnds)
        {
            if (now < restEnds)
            {
                return false;
            }

            State.RestEndsUtc = null;
            State.ChallengePending = true;
            return true;
        }

        if (gap > TimeSpan.Zero && gap <= MaxTickGap)
        {
            State.RemainingSeconds = Math.Max(0, (State.RemainingSeconds ?? 0) - gap.TotalSeconds);
        }

        if (State.RemainingSeconds <= 0)
        {
            if (_settings.RestMinutes > 0)
            {
                State.RestEndsUtc = now.AddMinutes(_settings.RestMinutes);
            }
            else
            {
                State.ChallengePending = true;
            }

            return true;
        }

        return false;
    }

    /// <summary>The child completed the challenge (or a parent unlocked it): start a new reward period.</summary>
    public void GrantReward()
    {
        State.RemainingSeconds = _settings.RewardMinutes * 60.0;
        State.RestEndsUtc = null;
        State.ChallengePending = false;
        _lastTickUtc = _utcNow();
    }

    /// <summary>Parent override: add time and cancel any rest or due challenge.</summary>
    public void AddMinutes(int minutes)
    {
        State.RemainingSeconds = Math.Max(0, State.RemainingSeconds ?? 0) + minutes * 60.0;
        State.RestEndsUtc = null;
        State.ChallengePending = false;
        _lastTickUtc = _utcNow();
    }

    /// <summary>Parent option: skip any rest and make the challenge due straight away.</summary>
    public void MakeDueNow()
    {
        State.RemainingSeconds = 0;
        State.RestEndsUtc = null;
        State.ChallengePending = true;
    }

    public static string Format(TimeSpan time) =>
        time.TotalHours >= 1 ? time.ToString(@"h\:mm\:ss") : time.ToString(@"mm\:ss");
}
