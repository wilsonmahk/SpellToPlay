using System.Text.Json;
using SpellToPlay.Services;
using SpellToPlay.Watchdog;

// "set-pin": used once by the installer (as administrator) to save the parent PIN.
// The PIN is read from standard input so it never appears on the command line.
if (args is ["set-pin", ..])
{
    return SetPinCommand.Run(ProtectedPaths.DefaultRoot, Console.In, Console.Out);
}

// Otherwise run as the Windows service (or as a normal console program when testing).
var builder = Host.CreateApplicationBuilder(args);
builder.Services.AddWindowsService(options => options.ServiceName = ProtectedPaths.ServiceName);
builder.Services.AddSingleton<PauseState>();
builder.Services.AddSingleton(new ProtectedDataService(ProtectedPaths.DefaultRoot));
builder.Services.AddSingleton<RequestHandler>();
builder.Services.AddHostedService<AppGuardian>();
builder.Services.AddHostedService<PipeServer>();
var host = builder.Build();
AddNewDefaultWords(host.Services.GetRequiredService<ILogger<Program>>());
host.Run();
return 0;

// After an update, add the app's new words to the protected list before the app is started.
static void AddNewDefaultWords(ILogger log)
{
    var root = ProtectedPaths.DefaultRoot;
    if (!File.Exists(ProtectedPaths.ConfigPath(root)))
    {
        return;
    }

    try
    {
        var defaults = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "Data", "words.json"));
        var added = DefaultWordUpdater.AddNewWords(defaults, ProtectedPaths.WordsPath(root));
        if (added.Count > 0)
        {
            log.LogInformation("Added new words: {Words}.", string.Join(", ", added));
        }
    }
    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
    {
        log.LogWarning(ex, "Could not add new words. The saved word list is unchanged.");
    }
}
