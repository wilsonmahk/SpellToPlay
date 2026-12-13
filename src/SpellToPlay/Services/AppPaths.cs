using System.IO;

namespace SpellToPlay.Services;

/// <summary>
/// Where the app keeps its data.
/// <list type="bullet">
/// <item><b>Installed (protected mode)</b>: words, settings, pictures, PIN and timer live in C:\ProgramData\SpellToPlay,
/// which only administrators and the watchdog service can change.</item>
/// <item><b>Not installed</b> (for example running from Rider): everything lives in %LocalAppData%\SpellToPlay.</item>
/// </list>
/// Spelling progress is always per user in %LocalAppData%\SpellToPlay.
/// </summary>
public static class AppPaths
{
    /// <summary>Set this environment variable to use a different per-user folder, for example when testing.</summary>
    public const string OverrideVariable = "SPELLTOPLAY_DATA_DIR";

    public static string UserFolder { get; } =
        Environment.GetEnvironmentVariable(OverrideVariable) is { Length: > 0 } custom
            ? custom
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SpellToPlay");

    public static string ProtectedRoot { get; } = ProtectedPaths.DefaultRoot;

    /// <summary>True once the installer has set up the protected folder and the watchdog service.</summary>
    public static bool IsProtected { get; } = File.Exists(ProtectedPaths.ConfigPath(ProtectedRoot));

    public static string SharedDataFolder => IsProtected ? ProtectedRoot : UserFolder;

    public static string ProgressFolder => UserFolder;

    public static string TimerStatePath => IsProtected
        ? ProtectedPaths.TimerPathFor(ProtectedRoot, Environment.UserName)
        : Path.Combine(UserFolder, "timer.json");

    public static string ParentSecretPath => IsProtected
        ? ProtectedPaths.ParentSecretPath(ProtectedRoot)
        : Path.Combine(UserFolder, "parent.json");
}
