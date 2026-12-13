using System.Text.RegularExpressions;
using SpellToPlay.Models;

namespace SpellToPlay.Services;

/// <summary>
/// Checks words and clues entered by a parent. Returns a friendly message, or null if all is well.
/// </summary>
public static partial class WordRules
{
    public const int MaxLength = 30;

    [GeneratedRegex(@"^[A-Za-z][A-Za-z' \-]*$")]
    private static partial Regex AllowedWord();

    public static string? ValidateWord(string? word, IEnumerable<SpellingWord> existing, int? editingId)
    {
        var trimmed = (word ?? "").Trim();
        if (trimmed.Length == 0)
        {
            return "Please type the word.";
        }

        if (trimmed.Length > MaxLength)
        {
            return $"Words can be up to {MaxLength} letters long.";
        }

        if (!AllowedWord().IsMatch(trimmed))
        {
            return "Please use letters only. Spaces, hyphens and apostrophes are fine.";
        }

        if (existing.Any(w => w.Id != editingId && string.Equals(w.Word.Trim(), trimmed, StringComparison.OrdinalIgnoreCase)))
        {
            return $"\"{trimmed}\" is already in the word list.";
        }

        return null;
    }

    public static string? ValidateClue(string? clue, string? word)
    {
        if (string.IsNullOrWhiteSpace(clue))
        {
            return null;
        }

        if (!clue.Contains("___"))
        {
            return "The clue needs ___ (three underscores) where the word goes.";
        }

        var answer = (word ?? "").Trim();
        if (answer.Length > 0 && Regex.IsMatch(clue, $@"\b{Regex.Escape(answer)}\b", RegexOptions.IgnoreCase))
        {
            return "The clue must not contain the answer.";
        }

        return null;
    }
}
