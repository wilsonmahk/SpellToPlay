using SpellToPlay.Models;

namespace SpellToPlay.Services;

public enum WordStatus
{
    New,
    Difficult,
    Learning,
    Known,
}

/// <summary>
/// Records spelling results and decides how often each word should come up.
/// </summary>
public sealed class ProgressService
{
    /// <summary>Right first time this many times in a row means the word is known.</summary>
    public const int KnownStreak = 3;

    private readonly Dictionary<int, WordProgress> _byWordId = [];

    public ProgressService(IEnumerable<WordProgress>? items = null)
    {
        foreach (var item in items ?? [])
        {
            _byWordId[item.WordId] = item;
        }
    }

    public IReadOnlyCollection<WordProgress> All => _byWordId.Values;

    public WordProgress? Get(int wordId) => _byWordId.GetValueOrDefault(wordId);

    /// <summary>
    /// Records one word spelled correctly, after <paramref name="wrongTries"/> wrong tries.
    /// <paramref name="helped"/> means the child watched the word being fingerspelled, so it is not "right first time".
    /// </summary>
    public void Record(SpellingWord word, int wrongTries, DateTime utcNow, bool helped = false)
    {
        if (!_byWordId.TryGetValue(word.Id, out var progress))
        {
            progress = new WordProgress { WordId = word.Id };
            _byWordId[word.Id] = progress;
        }

        var rightFirstTime = wrongTries <= 0 && !helped;
        progress.Word = word.Word;
        progress.TimesPractised++;
        progress.IncorrectCount += Math.Max(0, wrongTries);
        progress.LastCorrectFirstTry = rightFirstTime;
        progress.CorrectStreak = rightFirstTime ? progress.CorrectStreak + 1 : 0;
        if (rightFirstTime)
        {
            progress.FirstTryCorrect++;
        }

        progress.LastPractisedUtc = utcNow;
    }

    public void Remove(int wordId) => _byWordId.Remove(wordId);

    public void Reset() => _byWordId.Clear();

    public static WordStatus StatusOf(WordProgress? progress)
    {
        if (progress is null || progress.TimesPractised == 0)
        {
            return WordStatus.New;
        }

        if (progress.CorrectStreak >= KnownStreak)
        {
            return WordStatus.Known;
        }

        return progress.LastCorrectFirstTry ? WordStatus.Learning : WordStatus.Difficult;
    }

    /// <summary>
    /// How likely a word is to be picked: difficult words most, then new, then learning.
    /// Known words still come up now and then so they are not forgotten.
    /// </summary>
    public static double Weight(WordProgress? progress) => StatusOf(progress) switch
    {
        WordStatus.Difficult => 4 + Math.Min(progress!.IncorrectCount, 6) * 0.5,
        WordStatus.New => 3,
        WordStatus.Learning => 2,
        _ => 0.3,
    };

    public double WeightFor(SpellingWord word) => Weight(Get(word.Id));
}
