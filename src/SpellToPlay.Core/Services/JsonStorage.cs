using System.IO;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace SpellToPlay.Services;

/// <summary>
/// Small helper for reading the app's local JSON files.
/// </summary>
public static class JsonStorage
{
    public static readonly JsonSerializerOptions Options = new()
    {
        PropertyNameCaseInsensitive = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping, // keep emoji and apostrophes readable in local files
    };

    /// <summary>Same as <see cref="Options"/> but on one line, for messages to the watchdog service.</summary>
    public static readonly JsonSerializerOptions CompactOptions = new(Options) { WriteIndented = false };

    /// <summary>
    /// Writes a JSON file safely: write to a temporary file first, then swap it in,
    /// so a crash or power cut mid-write never leaves a half-written file.
    /// </summary>
    public static void Save<T>(string path, T value)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temp = path + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(value, Options));
        File.Move(temp, path, overwrite: true);
    }

    /// <summary>Reads a JSON file, or returns a new default object if the file is missing or unreadable.</summary>
    public static T LoadOrDefault<T>(string path) where T : new()
    {
        try
        {
            if (!File.Exists(path))
            {
                return new T();
            }

            return JsonSerializer.Deserialize<T>(File.ReadAllText(path), Options) ?? new T();
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            return new T();
        }
    }
}
