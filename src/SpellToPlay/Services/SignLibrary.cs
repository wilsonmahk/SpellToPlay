using System.IO;

namespace SpellToPlay.Services;

/// <summary>
/// The parent's BSL (British Sign Language) fingerspelling pictures: one per letter, named a.png to z.png
/// (.jpg also works). Looked for in two places, first match wins:
/// <list type="number">
/// <item>the Signs folder in the data folder, for changing a sign on one computer
/// (C:\ProgramData\SpellToPlay\Signs on a protected install, otherwise %LocalAppData%\SpellToPlay\Signs);</item>
/// <item>the Signs folder next to SpellToPlay.exe, built from installer\Signs in the project.</item>
/// </list>
/// </summary>
public sealed class SignLibrary
{
    private static readonly string[] Extensions = [".png", ".jpg", ".jpeg"];
    private readonly string[] _searchFolders;

    /// <param name="folder">The folder the parent can open and add to.</param>
    /// <param name="builtInFolders">Folders checked after it, such as the pictures that come with the app.</param>
    public SignLibrary(string folder, params string[] builtInFolders)
    {
        Folder = folder;
        _searchFolders = [folder, .. builtInFolders];
    }

    public static SignLibrary Default { get; } = new(
        Path.Combine(AppPaths.SharedDataFolder, "Signs"),
        Path.Combine(AppContext.BaseDirectory, "Signs"));

    public string Folder { get; }

    /// <summary>The picture for a letter, or null if there isn't one.</summary>
    public string? PathFor(char letter)
    {
        var lower = char.ToLowerInvariant(letter);
        if (lower is < 'a' or > 'z')
        {
            return null;
        }

        foreach (var folder in _searchFolders)
        {
            foreach (var extension in Extensions)
            {
                var path = Path.Combine(folder, lower + extension);
                if (File.Exists(path))
                {
                    return path;
                }
            }
        }

        return null;
    }

    /// <summary>The letters a to z that have a picture.</summary>
    public IReadOnlyList<char> AvailableLetters() =>
        Enumerable.Range('a', 26).Select(c => (char)c).Where(c => PathFor(c) is not null).ToList();

    /// <summary>The letters a to z that still need a picture.</summary>
    public IReadOnlyList<char> MissingLetters() =>
        Enumerable.Range('a', 26).Select(c => (char)c).Where(c => PathFor(c) is null).ToList();

    /// <summary>Creates the folder if it can (on a protected install only an administrator can).</summary>
    public bool TryCreateFolder()
    {
        try
        {
            Directory.CreateDirectory(Folder);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return Directory.Exists(Folder);
        }
    }
}
