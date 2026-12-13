namespace SpellToPlay.Models;

/// <summary>
/// One letter box in the visual hint. <see cref="Letter"/> is empty while the letter is still hidden.
/// <see cref="Highlight"/> marks a revealed double letter (for example the "cc" and "mm" in "accommodation").
/// </summary>
public sealed record LetterTile(string Letter, bool Highlight);
