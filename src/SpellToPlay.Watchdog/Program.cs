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
builder.Build().Run();
return 0;
