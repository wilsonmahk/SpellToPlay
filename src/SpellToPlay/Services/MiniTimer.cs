namespace SpellToPlay.Services;

public enum MiniTimerLevel
{
    Plenty,
    Soon,
    AlmostOver,
}

/// <summary>What the small on-screen timer says, and when it changes colour.</summary>
public static class MiniTimer
{
    public const int SoonMinutes = 10;
    public const int AlmostOverMinutes = 5;

    /// <summary>Whole minutes, rounded up, so it never says 0 while there is still time left.</summary>
    public static string TextFor(TimeSpan remaining)
    {
        var minutes = WholeMinutes(remaining);
        return minutes < 60 ? $"{minutes} min"
            : minutes % 60 == 0 ? $"{minutes / 60} h"
            : $"{minutes / 60} h {minutes % 60} min";
    }

    public static MiniTimerLevel LevelFor(TimeSpan remaining) => WholeMinutes(remaining) switch
    {
        <= AlmostOverMinutes => MiniTimerLevel.AlmostOver,
        <= SoonMinutes => MiniTimerLevel.Soon,
        _ => MiniTimerLevel.Plenty,
    };

    private static int WholeMinutes(TimeSpan remaining) => (int)Math.Ceiling(Math.Max(0, remaining.TotalMinutes));
}
