namespace SpellToPlay.Models;

/// <summary>
/// How the child is getting on with one word (progress.json).
/// </summary>
public sealed class WordProgress
{
    public int WordId { get; set; }

    /// <summary>The spelling at the time it was practised, for reference.</summary>
    public string Word { get; set; } = "";

    /// <summary>How many times the word has been spelled in a challenge or practice.</summary>
    public int TimesPractised { get; set; }

    /// <summary>How many of those were right first time.</summary>
    public int FirstTryCorrect { get; set; }

    /// <summary>Total wrong tries across all practice.</summary>
    public int IncorrectCount { get; set; }

    /// <summary>Whether the most recent attempt was right first time.</summary>
    public bool LastCorrectFirstTry { get; set; }

    /// <summary>Right-first-time answers in a row.</summary>
    public int CorrectStreak { get; set; }

    public DateTime? LastPractisedUtc { get; set; }
}
