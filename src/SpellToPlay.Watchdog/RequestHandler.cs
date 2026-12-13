using System.Text.Json;
using SpellToPlay.Models;
using SpellToPlay.Services;

namespace SpellToPlay.Watchdog;

/// <summary>Turns a request from the app into an action. The caller's Windows user name comes from the pipe, not the request.</summary>
internal sealed class RequestHandler(ProtectedDataService data, PauseState pause)
{
    /// <param name="callerSessionId">The caller's Windows session, from the pipe.</param>
    public WatchdogResponse Handle(WatchdogRequest request, string callerUser, uint? callerSessionId)
    {
        try
        {
            return request.Op switch
            {
                WatchdogOps.Ping => WatchdogResponse.Success("pong"),
                WatchdogOps.SaveTimer => data.SaveTimer(callerUser, Payload<TimerState>(request)),
                WatchdogOps.SaveSettings => data.SaveSettings(request.Pin, Payload<AppSettings>(request)),
                WatchdogOps.SaveWords => data.SaveWords(request.Pin, Payload<List<SpellingWord>>(request)),
                WatchdogOps.ImportImage => data.ImportImage(request.Pin, Payload<ImageImportRequest>(request)),
                WatchdogOps.SetPin => data.SetPin(request.Pin, Payload<ParentSecret>(request)),
                WatchdogOps.Pause => PauseCaller(request.Pin, callerUser, callerSessionId),
                _ => WatchdogResponse.Fail("Unknown request."),
            };
        }
        catch (JsonException)
        {
            return WatchdogResponse.Fail("The request could not be read.");
        }
    }

    private WatchdogResponse PauseCaller(string? pin, string callerUser, uint? callerSessionId)
    {
        if (callerSessionId is not uint sessionId)
        {
            return WatchdogResponse.Fail("Could not tell which sign-in to pause.");
        }

        if (!data.CheckPin(pin, out var error))
        {
            return WatchdogResponse.Fail(error);
        }

        pause.Pause(sessionId, callerUser);
        return WatchdogResponse.Success();
    }

    private static T? Payload<T>(WatchdogRequest request) =>
        request.Payload is { } payload ? payload.Deserialize<T>(JsonStorage.Options) : default;
}
