namespace SpellToPlay.Models;

/// <summary>
/// One word in the vocabulary list (Data/words.json).
/// </summary>
public sealed class SpellingWord
{
    public int Id { get; init; }

    /// <summary>The correct spelling the child must type.</summary>
    public string Word { get; init; } = "";

    /// <summary>Optional picture, relative to the app folder (for example "Images/apple.jpg").</summary>
    public string? ImagePath { get; init; }

    /// <summary>Fallback picture shown when there is no image file yet.</summary>
    public string? Emoji { get; init; }

    /// <summary>
    /// Optional picture-story sentence with the word replaced by "___".
    /// Helps with words that cannot be shown by one picture (for example "because").
    /// </summary>
    public string? Clue { get; init; }

    public int Level { get; init; } = 1;

    public string Category { get; init; } = "";
}
