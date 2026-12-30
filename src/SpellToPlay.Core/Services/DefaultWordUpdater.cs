using System.IO;
using System.Text.Json;
using SpellToPlay.Models;

namespace SpellToPlay.Services;

/// <summary>
/// Adds words that are new in the app's own list (Data/words.json) to the saved word list.
/// Saved words are never changed, and each app word is only ever offered once,
/// so words the parent deletes or renames do not come back.
/// </summary>
public static class DefaultWordUpdater
{
    /// <summary>Kept beside the saved word list: every app word that has already been offered.</summary>
    public const string OfferedFile = "offered-words.json";

    // Words shipped before this file existed. A parent may have deleted some, so do not add them again.
    private static readonly string[] OfferedBeforeTracking =
        ["shoulder", "vehicle", "temperature", "vegetable", "neighbour", "calendar", "decide", "different"];

    /// <returns>The words that were added.</returns>
    /// <exception cref="IOException">A file is missing or could not be read or saved.</exception>
    /// <exception cref="UnauthorizedAccessException">A file could not be read or saved.</exception>
    /// <exception cref="JsonException">A file is not valid JSON. Nothing is changed.</exception>
    public static IReadOnlyList<string> AddNewWords(string defaultWordsPath, string savedWordsPath)
    {
        var defaults = JsonWordRepository.Load(defaultWordsPath);
        var saved = JsonWordRepository.Load(savedWordsPath).ToList();

        var offeredPath = Path.Combine(Path.GetDirectoryName(savedWordsPath)!, OfferedFile);
        var hasOfferedFile = File.Exists(offeredPath);
        var offered = new HashSet<string>(
            hasOfferedFile
                ? JsonSerializer.Deserialize<List<string>>(File.ReadAllText(offeredPath), JsonStorage.Options) ?? []
                : OfferedBeforeTracking,
            StringComparer.OrdinalIgnoreCase);

        var present = saved.Select(w => w.Word).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var nextId = saved.Concat(defaults).Select(w => w.Id).DefaultIfEmpty(0).Max() + 1;
        var usedIds = saved.Select(w => w.Id).ToHashSet();
        var added = new List<string>();
        var newlyOffered = false;

        foreach (var word in defaults)
        {
            if (!offered.Add(word.Word))
            {
                continue;
            }

            newlyOffered = true;
            if (!present.Add(word.Word))
            {
                continue;
            }

            // The parent may already have used this id for a word of their own.
            var id = usedIds.Add(word.Id) ? word.Id : nextId++;
            saved.Add(new SpellingWord
            {
                Id = id,
                Word = word.Word,
                ImagePath = word.ImagePath,
                Emoji = word.Emoji,
                Clue = word.Clue,
                Level = word.Level,
                Category = word.Category,
            });
            added.Add(word.Word);
        }

        // Words first: if saving stops halfway, the next start sees they are already there.
        if (added.Count > 0)
        {
            JsonStorage.Save(savedWordsPath, saved);
        }

        if (newlyOffered || !hasOfferedFile)
        {
            JsonStorage.Save(offeredPath, offered.ToList());
        }

        return added;
    }
}
