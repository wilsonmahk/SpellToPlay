using System.IO;
using System.Text.Json;
using SpellToPlay.Models;

namespace SpellToPlay.Services;

/// <summary>
/// Loads the vocabulary list from Data/words.json.
/// </summary>
public static class JsonWordRepository
{
    /// <exception cref="FileNotFoundException">The vocabulary file does not exist.</exception>
    /// <exception cref="JsonException">The vocabulary file is not valid JSON.</exception>
    public static IReadOnlyList<SpellingWord> Load(string path)
    {
        if (!File.Exists(path))
        {
            throw new FileNotFoundException($"The word list could not be found at {path}.", path);
        }

        var words = JsonSerializer.Deserialize<List<SpellingWord>>(File.ReadAllText(path), JsonStorage.Options) ?? [];

        // Ignore blank entries, and tidy stray spaces so they never count as spelling mistakes.
        return words
            .Where(w => !string.IsNullOrWhiteSpace(w.Word))
            .Select(w => new SpellingWord
            {
                Id = w.Id,
                Word = w.Word.Trim(),
                ImagePath = w.ImagePath,
                Emoji = w.Emoji,
                Clue = w.Clue,
                Level = w.Level,
                Category = w.Category,
            })
            .ToList();
    }
}
