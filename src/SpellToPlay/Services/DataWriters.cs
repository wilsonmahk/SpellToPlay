using System.IO;
using System.IO.Pipes;
using System.Security.Principal;
using System.Text;
using System.Text.Json;
using SpellToPlay.Models;

namespace SpellToPlay.Services;

/// <summary>A save that did not work. Derives from IOException so existing error handling catches it.</summary>
public sealed class DataWriteException(string message) : IOException(message);

/// <summary>
/// How changes are saved. Not installed: straight to files. Installed: through the watchdog service,
/// which checks the parent PIN, because the child's account cannot change the protected folder.
/// </summary>
public interface IDataWriter
{
    void SaveSettings(AppSettings settings, string pin);

    void SaveWords(IReadOnlyList<SpellingWord> words, string pin);

    /// <returns>The picture's path relative to the data folder.</returns>
    string ImportImage(string sourceFile, string word, string pin);

    /// <param name="waitForCompletion">False for routine saves, so the screen never waits on the service.</param>
    void SaveTimer(TimerState state, bool waitForCompletion);

    void SetPin(string currentPin, ParentSecret newSecret);

    /// <summary>Tell the watchdog not to restart the app until this user next signs in.</summary>
    void PauseWatchdog(string pin);
}

/// <summary>Saves straight to files (not installed). The PIN has already been checked by the app.</summary>
public sealed class LocalDataWriter(string sharedFolder, string timerPath, string parentSecretPath) : IDataWriter
{
    public void SaveSettings(AppSettings settings, string pin) =>
        JsonStorage.Save(Path.Combine(sharedFolder, DataStore.SettingsFile), settings);

    public void SaveWords(IReadOnlyList<SpellingWord> words, string pin) =>
        JsonStorage.Save(Path.Combine(sharedFolder, DataStore.WordsFile), words);

    public string ImportImage(string sourceFile, string word, string pin) =>
        ImageImport.Copy(sourceFile, word, sharedFolder);

    public void SaveTimer(TimerState state, bool waitForCompletion) => JsonStorage.Save(timerPath, state);

    public void SetPin(string currentPin, ParentSecret newSecret) => JsonStorage.Save(parentSecretPath, newSecret);

    public void PauseWatchdog(string pin)
    {
        // No watchdog when not installed.
    }
}

/// <summary>Saves through the watchdog service (installed).</summary>
public sealed class ServiceDataWriter(WatchdogClient client) : IDataWriter
{
    public void SaveSettings(AppSettings settings, string pin) => Send(WatchdogOps.SaveSettings, pin, settings);

    public void SaveWords(IReadOnlyList<SpellingWord> words, string pin) => Send(WatchdogOps.SaveWords, pin, words);

    public string ImportImage(string sourceFile, string word, string pin) =>
        Send(WatchdogOps.ImportImage, pin, new ImageImportRequest { SourcePath = Path.GetFullPath(sourceFile), Word = word }).Result
        ?? throw new DataWriteException("The picture could not be added.");

    public void SaveTimer(TimerState state, bool waitForCompletion)
    {
        var request = Request(WatchdogOps.SaveTimer, null, state); // snapshot now, send later
        if (waitForCompletion)
        {
            client.Send(request, timeoutMilliseconds: 1500);
        }
        else
        {
            _ = Task.Run(() => client.Send(request));
        }
    }

    public void SetPin(string currentPin, ParentSecret newSecret) => Send(WatchdogOps.SetPin, currentPin, newSecret);

    public void PauseWatchdog(string pin) => Send(WatchdogOps.Pause, pin, null);

    private WatchdogResponse Send(string op, string? pin, object? payload)
    {
        var response = client.Send(Request(op, pin, payload));
        return response.Ok ? response : throw new DataWriteException(response.Error ?? "The change could not be saved.");
    }

    private static WatchdogRequest Request(string op, string? pin, object? payload) => new()
    {
        Op = op,
        Pin = pin,
        Payload = payload is null ? null : JsonSerializer.SerializeToElement(payload, JsonStorage.Options),
    };
}

/// <summary>Talks to the watchdog service over a local named pipe.</summary>
public sealed class WatchdogClient(string pipeName)
{
    public const string NotRunningMessage =
        "The Spell to Play watchdog service is not running, so this change could not be saved. " +
        "A parent can restart it from an administrator account (Services > Spell to Play watchdog).";

    public WatchdogResponse Send(WatchdogRequest request, int timeoutMilliseconds = 3000)
    {
        try
        {
            using var pipe = new NamedPipeClientStream(".", pipeName, PipeDirection.InOut, PipeOptions.None, TokenImpersonationLevel.Identification);
            pipe.Connect(timeoutMilliseconds);
            pipe.ReadMode = PipeTransmissionMode.Byte;

            using var writer = new StreamWriter(pipe, new UTF8Encoding(false), 4096, leaveOpen: true) { AutoFlush = true };
            using var reader = new StreamReader(pipe, Encoding.UTF8, false, 4096, leaveOpen: true);
            writer.WriteLine(JsonSerializer.Serialize(request, JsonStorage.CompactOptions));

            var line = reader.ReadLine();
            return line is null
                ? WatchdogResponse.Fail(NotRunningMessage)
                : JsonSerializer.Deserialize<WatchdogResponse>(line, JsonStorage.Options) ?? WatchdogResponse.Fail(NotRunningMessage);
        }
        catch (Exception ex) when (ex is TimeoutException or IOException or UnauthorizedAccessException or JsonException)
        {
            return WatchdogResponse.Fail(NotRunningMessage);
        }
    }
}
