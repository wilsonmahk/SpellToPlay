namespace SpellToPlay.Models;

/// <summary>
/// The parent PIN, stored as a salted PBKDF2 hash (never as plain text) in parent.json.
/// </summary>
public sealed class ParentSecret
{
    public string Salt { get; set; } = "";

    public string Hash { get; set; } = "";

    public int Iterations { get; set; }
}
