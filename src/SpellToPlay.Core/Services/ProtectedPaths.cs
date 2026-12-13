namespace SpellToPlay.Services;

/// <summary>
/// The protected data folder used once Spell to Play is installed (C:\ProgramData\SpellToPlay).
/// Administrators and the watchdog service can change it; everyone else can only read it.
/// </summary>
public static class ProtectedPaths
{
    /// <summary>Set this environment variable to use a different folder, for example when testing.</summary>
    public const string OverrideVariable = "SPELLTOPLAY_PROTECTED_DIR";

    public const string PipeName = "SpellToPlay.Watchdog";

    public const string ServiceName = "SpellToPlayWatchdog";

    public const string AppProcessName = "SpellToPlay";

    public static string DefaultRoot =>
        Environment.GetEnvironmentVariable(OverrideVariable) is { Length: > 0 } custom
            ? custom
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "SpellToPlay");

    /// <summary>Written by the installer. Its presence switches the app into protected mode.</summary>
    public static string ConfigPath(string root) => Path.Combine(root, "protected.json");

    public static string ParentSecretPath(string root) => Path.Combine(root, "parent.json");

    public static string SettingsPath(string root) => Path.Combine(root, "settings.json");

    public static string WordsPath(string root) => Path.Combine(root, "words.json");

    public static string TimerPathFor(string root, string userName) =>
        Path.Combine(root, "timers", SafeFileName(userName) + ".json");

    public static string SafeFileName(string userName) =>
        new string(userName.Trim().ToLowerInvariant()
            .Select(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or '.' ? c : '_')
            .ToArray());
}

/// <summary>Installer settings (protected.json): which Windows users the watchdog looks after.</summary>
public sealed class ProtectedConfig
{
    public List<string> WatchedUsers { get; set; } = [];

    /// <summary>Full path to SpellToPlay.exe. Defaults to the folder above the watchdog.</summary>
    public string? AppPath { get; set; }

    public static ProtectedConfig? Load(string root)
    {
        var path = ProtectedPaths.ConfigPath(root);
        return File.Exists(path) ? JsonStorage.LoadOrDefault<ProtectedConfig>(path) : null;
    }

    public bool IsWatched(string userName) =>
        WatchedUsers.Any(u => string.Equals(u.Trim(), userName.Trim(), StringComparison.OrdinalIgnoreCase));
}
