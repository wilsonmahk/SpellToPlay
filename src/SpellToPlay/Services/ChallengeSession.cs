using SpellToPlay.Models;

namespace SpellToPlay.Services;

public enum AnswerResult
{
    /// <summary>Nothing was typed. Not counted as a try.</summary>
    Blank,
    Incorrect,
    Correct,
    /// <summary>Correct, and that was the last word in the challenge.</summary>
    Completed,
}

/// <summary>
/// The state of one spelling challenge (for example five words).
/// Each word must be spelled correctly before moving on; wrong tries never block the child,
/// they just reveal more hints.
/// </summary>
public sealed class ChallengeSession
{
    private readonly HashSet<int> _revealed = [];
    private readonly bool _hintsEnabled;

    public ChallengeSession(IReadOnlyList<SpellingWord> words, bool hintsEnabled)
    {
        if (words.Count == 0)
        {
            throw new ArgumentException("A challenge needs at least one word.", nameof(words));
        }

        Words = words;
        _hintsEnabled = hintsEnabled;
    }

    public IReadOnlyList<SpellingWord> Words { get; }

    public int CurrentIndex { get; private set; }

    public SpellingWord CurrentWord => Words[CurrentIndex];

    public int CorrectCount { get; private set; }

    /// <summary>Wrong tries on the current word.</summary>
    public int FailedAttempts { get; private set; }

    /// <summary>The current word has been spelled correctly and is waiting for "Next".</summary>
    public bool IsCurrentAnswered { get; private set; }

    public bool IsComplete => CorrectCount == Words.Count;

    public IReadOnlyList<LetterTile> Tiles => SpellingService.BuildTiles(CurrentWord.Word, _revealed);

    public bool HintsEnabled => _hintsEnabled;

    /// <summary>
    /// With hints on, empty letter boxes show from the start so the child knows how many letters
    /// to type; letters fill in after wrong tries. With hints off, the boxes only appear once the
    /// whole word is revealed so the child can still finish.
    /// </summary>
    public bool ShowTiles => _hintsEnabled || FailedAttempts >= SpellingService.FullRevealAttempts;

    public AnswerResult Submit(string? answer)
    {
        if (IsCurrentAnswered)
        {
            throw new InvalidOperationException("This word is already answered. Call MoveNext first.");
        }

        if (string.IsNullOrWhiteSpace(answer))
        {
            return AnswerResult.Blank;
        }

        if (SpellingService.IsCorrect(CurrentWord.Word, answer))
        {
            IsCurrentAnswered = true;
            CorrectCount++;
            SpellingService.RevealAll(CurrentWord.Word, _revealed);
            return IsComplete ? AnswerResult.Completed : AnswerResult.Correct;
        }

        FailedAttempts++;
        if (_hintsEnabled)
        {
            SpellingService.RevealLetters(CurrentWord.Word, answer, FailedAttempts, _revealed);
        }
        else if (FailedAttempts >= SpellingService.FullRevealAttempts)
        {
            SpellingService.RevealAll(CurrentWord.Word, _revealed);
        }

        return AnswerResult.Incorrect;
    }

    public void MoveNext()
    {
        if (!IsCurrentAnswered || IsComplete)
        {
            throw new InvalidOperationException("Cannot move on until the current word is spelled correctly.");
        }

        CurrentIndex++;
        FailedAttempts = 0;
        IsCurrentAnswered = false;
        _revealed.Clear();
    }
}
