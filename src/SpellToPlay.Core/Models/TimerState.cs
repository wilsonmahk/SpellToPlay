namespace SpellToPlay.Models;

/// <summary>
/// Timer progress, saved to timer.json so restarting the app or the computer does not reset it.
/// </summary>
public sealed class TimerState
{
    /// <summary>Computer time left before the next challenge. Null on first run.</summary>
    public double? RemainingSeconds { get; set; }

    /// <summary>
    /// While resting: when the rest ends (real clock time, so time away from the computer counts).
    /// Null when not resting.
    /// </summary>
    public DateTime? RestEndsUtc { get; set; }

    /// <summary>A challenge is due and has not been completed yet. It reopens after a restart.</summary>
    public bool ChallengePending { get; set; }

    /// <summary>True while the app is running. Still true at start-up means it did not close cleanly.</summary>
    public bool IsRunning { get; set; }

    public DateTime? LastSavedUtc { get; set; }

    /// <summary>How many times the app was closed without the parent PIN (for example from Task Manager).</summary>
    public int UnexpectedExitCount { get; set; }

    public DateTime? LastUnexpectedExitUtc { get; set; }
}
