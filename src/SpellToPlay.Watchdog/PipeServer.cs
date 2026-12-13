using System.IO.Pipes;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using System.Text.Json;
using SpellToPlay.Services;

namespace SpellToPlay.Watchdog;

/// <summary>
/// Listens for requests from the app on a local named pipe. Signed-in users may connect;
/// the PIN check in <see cref="ProtectedDataService"/> decides what they may change.
/// </summary>
internal sealed class PipeServer(RequestHandler handler, ILogger<PipeServer> log) : BackgroundService
{
    private const int MaxRequestLength = 1_000_000;
    private static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(5);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await using var pipe = NamedPipeServerStreamAcl.Create(
                    ProtectedPaths.PipeName, PipeDirection.InOut, 1, PipeTransmissionMode.Byte,
                    PipeOptions.Asynchronous, 0, 0, CreateSecurity());
                await pipe.WaitForConnectionAsync(stoppingToken);
                await HandleAsync(pipe, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or OperationCanceledException or JsonException)
            {
                log.LogWarning(ex, "A request from Spell to Play could not be handled.");
            }
        }
    }

    private async Task HandleAsync(NamedPipeServerStream pipe, CancellationToken stoppingToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
        timeout.CancelAfter(RequestTimeout);

        using var reader = new StreamReader(pipe, Encoding.UTF8, false, 4096, leaveOpen: true);
        await using var writer = new StreamWriter(pipe, new UTF8Encoding(false), 4096, leaveOpen: true) { AutoFlush = true };

        var line = await reader.ReadLineAsync(timeout.Token);
        if (line is null)
        {
            return;
        }

        WatchdogResponse response;
        if (line.Length > MaxRequestLength)
        {
            response = WatchdogResponse.Fail("The request was too large.");
        }
        else
        {
            // Who is asking comes from Windows, not from the message.
            var caller = pipe.GetImpersonationUserName();
            var callerSession = Native.GetPipeClientSessionId(pipe.SafePipeHandle);
            var request = JsonSerializer.Deserialize<WatchdogRequest>(line, JsonStorage.Options);
            response = request is null
                ? WatchdogResponse.Fail("The request could not be read.")
                : handler.Handle(request, caller, callerSession);
        }

        await writer.WriteLineAsync(JsonSerializer.Serialize(response, JsonStorage.CompactOptions).AsMemory(), timeout.Token);
    }

    private static PipeSecurity CreateSecurity()
    {
        var security = new PipeSecurity();
        security.AddAccessRule(new PipeAccessRule(
            new SecurityIdentifier(WellKnownSidType.AuthenticatedUserSid, null), PipeAccessRights.ReadWrite, AccessControlType.Allow));
        security.AddAccessRule(new PipeAccessRule(
            new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null), PipeAccessRights.FullControl, AccessControlType.Allow));
        security.AddAccessRule(new PipeAccessRule(
            new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null), PipeAccessRights.FullControl, AccessControlType.Allow));
        security.AddAccessRule(new PipeAccessRule(
            WindowsIdentity.GetCurrent().User!, PipeAccessRights.FullControl, AccessControlType.Allow));
        return security;
    }
}
