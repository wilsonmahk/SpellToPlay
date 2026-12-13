using System.ComponentModel;
using System.Diagnostics;
using System.Security.Principal;
using SpellToPlay.Services;

namespace SpellToPlay.Watchdog;

/// <summary>
/// Every few seconds: for each signed-in user the parent chose to watch, if Spell to Play is not running
/// in their session, start it on their screen. It never blocks keys, hides Task Manager or changes Windows settings.
/// </summary>
internal sealed class AppGuardian(PauseState pause, ILogger<AppGuardian> log) : BackgroundService
{
    private static readonly TimeSpan CheckEvery = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan MinRelaunchGap = TimeSpan.FromSeconds(10);

    private readonly bool _runningAsSystem = WindowsIdentity.GetCurrent().IsSystem;
    private readonly uint _ownSessionId = (uint)Process.GetCurrentProcess().SessionId;
    private readonly Dictionary<uint, DateTime> _lastLaunchUtc = [];

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(CheckEvery);
        do
        {
            try
            {
                Check();
            }
            catch (Exception ex) when (ex is Win32Exception or IOException or InvalidOperationException or UnauthorizedAccessException)
            {
                log.LogWarning(ex, "Could not check or start Spell to Play.");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    private void Check()
    {
        var config = ProtectedConfig.Load(ProtectedPaths.DefaultRoot);
        if (config is null)
        {
            return;
        }

        var sessions = Native.GetActiveUserSessions();
        pause.KeepOnly(sessions);

        var appPath = config.AppPath ?? Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "SpellToPlay.exe"));
        var running = RunningSessions();

        foreach (var (sessionId, user) in sessions)
        {
            if (!config.IsWatched(user) || pause.IsPaused(sessionId, user) || running.Contains(sessionId)
                || (_lastLaunchUtc.TryGetValue(sessionId, out var last) && DateTime.UtcNow - last < MinRelaunchGap))
            {
                continue;
            }

            if (!File.Exists(appPath))
            {
                log.LogWarning("Spell to Play was not found at {Path}.", appPath);
                return;
            }

            _lastLaunchUtc[sessionId] = DateTime.UtcNow;
            if (_runningAsSystem)
            {
                Native.StartInSession(sessionId, appPath, "--background");
            }
            else if (sessionId == _ownSessionId)
            {
                // Testing: running as a normal program, so it can only start the app in its own session.
                Process.Start(new ProcessStartInfo(appPath, "--background")
                {
                    UseShellExecute = false,
                    WorkingDirectory = Path.GetDirectoryName(appPath),
                });
            }
            else
            {
                continue;
            }

            log.LogInformation("Started Spell to Play for {User} (session {Session}).", user, sessionId);
        }
    }

    private static HashSet<uint> RunningSessions()
    {
        var processes = Process.GetProcessesByName(ProtectedPaths.AppProcessName);
        try
        {
            return processes.Select(p => (uint)p.SessionId).ToHashSet();
        }
        finally
        {
            foreach (var process in processes)
            {
                process.Dispose();
            }
        }
    }
}
