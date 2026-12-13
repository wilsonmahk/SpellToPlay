using System.Text.Json;

namespace SpellToPlay.Services;

/// <summary>
/// Messages between the app and the watchdog service. Each connection sends one request line and
/// gets one response line, both JSON.
/// </summary>
public static class WatchdogOps
{
    public const string Ping = "ping";
    public const string SaveTimer = "saveTimer";
    public const string SaveSettings = "saveSettings";
    public const string SaveWords = "saveWords";
    public const string ImportImage = "importImage";
    public const string SetPin = "setPin";
    public const string Pause = "pause";
}

public sealed class WatchdogRequest
{
    public string Op { get; set; } = "";

    /// <summary>The parent PIN, for anything that changes parent-controlled data.</summary>
    public string? Pin { get; set; }

    public JsonElement? Payload { get; set; }
}

public sealed class WatchdogResponse
{
    public bool Ok { get; set; }

    public string? Error { get; set; }

    public string? Result { get; set; }

    public static WatchdogResponse Success(string? result = null) => new() { Ok = true, Result = result };

    public static WatchdogResponse Fail(string error) => new() { Ok = false, Error = error };
}

public sealed class ImageImportRequest
{
    public string SourcePath { get; set; } = "";

    public string Word { get; set; } = "";
}
