using SpellToPlay.Models;

namespace SpellToPlay.Services;

/// <summary>
/// Pure spelling rules: checking answers, choosing words and building visual hints.
/// No UI code here, so it is easy to unit test.
/// </summary>
public static class SpellingService
{
    /// <summary>After this many wrong tries the whole word is shown, so the child is never stuck.</summary>
    public const int FullRevealAttempts = 4;

    /// <summary>Correct if it matches ignoring letter case and leading/trailing spaces.</summary>
    public static bool IsCorrect(string expected, string? answer) =>
        string.Equals(expected.Trim(), (answer ?? "").Trim(), StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Picks up to <paramref name="count"/> different words in random order, optionally from one level only.
    /// With <paramref name="weight"/>, higher-weight words (for example difficult ones) are more likely to be
    /// picked and to come first. Returns fewer if not enough words are available.
    /// </summary>
    public static IReadOnlyList<SpellingWord> PickWords(
        IReadOnlyList<SpellingWord> words, int count, int? level, Random random, Func<SpellingWord, double>? weight = null)
    {
        // Weighted random sampling without replacement (Efraimidis–Spirakis "exponential race"):
        // each word draws a random time scaled by its weight; the fastest ones win.
        return words
            .Where(w => level is null || w.Level == level)
            .Select(w => (Word: w, Key: -Math.Log(1.0 - random.NextDouble()) / Math.Max(weight?.Invoke(w) ?? 1.0, 0.0001)))
            .OrderBy(x => x.Key)
            .Take(Math.Max(0, count))
            .Select(x => x.Word)
            .ToList();
    }

    /// <summary>
    /// Adds letter positions to reveal after a wrong answer. Hints build up gently:
    /// <list type="bullet">
    /// <item>every try: letters already in the right place stay shown (rewards progress);</item>
    /// <item>2nd wrong try: the first letter;</item>
    /// <item>3rd wrong try: every other letter;</item>
    /// <item>4th wrong try: the whole word, to copy.</item>
    /// </list>
    /// </summary>
    public static void RevealLetters(string expected, string? answer, int failedAttempts, ISet<int> revealed)
    {
        var typed = (answer ?? "").Trim();
        for (var i = 0; i < expected.Length && i < typed.Length; i++)
        {
            if (char.ToLowerInvariant(typed[i]) == char.ToLowerInvariant(expected[i]))
            {
                revealed.Add(i);
            }
        }

        if (failedAttempts >= 2)
        {
            revealed.Add(0);
        }

        if (failedAttempts >= 3)
        {
            for (var i = 0; i < expected.Length; i += 2)
            {
                revealed.Add(i);
            }
        }

        if (failedAttempts >= FullRevealAttempts)
        {
            RevealAll(expected, revealed);
        }
    }

    public static void RevealAll(string expected, ISet<int> revealed)
    {
        for (var i = 0; i < expected.Length; i++)
        {
            revealed.Add(i);
        }
    }

    /// <summary>Builds one tile per letter, highlighting revealed double letters.</summary>
    public static IReadOnlyList<LetterTile> BuildTiles(string expected, ISet<int> revealed) =>
        expected
            .Select((c, i) =>
            {
                var shown = revealed.Contains(i);
                return new LetterTile(shown ? c.ToString() : "", shown && IsDoubleLetter(expected, i));
            })
            .ToList();

    /// <summary>True when the letter at <paramref name="index"/> is part of a double letter such as "ll" or "pp".</summary>
    public static bool IsDoubleLetter(string word, int index)
    {
        var c = char.ToLowerInvariant(word[index]);
        if (!char.IsLetter(c))
        {
            return false;
        }

        return (index > 0 && char.ToLowerInvariant(word[index - 1]) == c)
            || (index < word.Length - 1 && char.ToLowerInvariant(word[index + 1]) == c);
    }
}
