using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;

namespace SpellToPlay.Watchdog;

/// <summary>
/// Windows calls for finding the signed-in user and starting the app on their screen.
/// Starting a program in another user's session needs the service to run as LocalSystem.
/// </summary>
internal static class Native
{
    public const uint NoSession = 0xFFFFFFFF;

    private const int WtsUserName = 5;
    private const int WtsConnectState = 8;
    private const int WtsActive = 0;
    private const uint CreateUnicodeEnvironment = 0x00000400;

    [DllImport("kernel32.dll")]
    public static extern uint WTSGetActiveConsoleSessionId();

    public static string? GetSessionUserName(uint sessionId) =>
        QuerySession(sessionId, WtsUserName, buffer => Marshal.PtrToStringUni(buffer));

    public static bool IsSessionActive(uint sessionId) =>
        QuerySession(sessionId, WtsConnectState, buffer => Marshal.ReadInt32(buffer) == WtsActive);

    /// <summary>
    /// Every signed-in, active session (at the screen, through fast user switching or Remote Desktop),
    /// with its user name.
    /// </summary>
    public static Dictionary<uint, string> GetActiveUserSessions()
    {
        var result = new Dictionary<uint, string>();
        if (!WTSEnumerateSessions(IntPtr.Zero, 0, 1, out var buffer, out var count))
        {
            return result;
        }

        try
        {
            var size = Marshal.SizeOf<WtsSessionInfo>();
            for (var i = 0; i < count; i++)
            {
                var info = Marshal.PtrToStructure<WtsSessionInfo>(buffer + i * size);
                if (info.SessionId == 0 || info.State != WtsActive)
                {
                    continue;
                }

                var user = GetSessionUserName(info.SessionId);
                if (!string.IsNullOrEmpty(user))
                {
                    result[info.SessionId] = user;
                }
            }
        }
        finally
        {
            WTSFreeMemory(buffer);
        }

        return result;
    }

    /// <summary>The Windows session of the program on the other end of a named pipe.</summary>
    public static uint? GetPipeClientSessionId(Microsoft.Win32.SafeHandles.SafePipeHandle pipe) =>
        GetNamedPipeClientSessionId(pipe, out var sessionId) ? sessionId : null;

    /// <summary>Starts a program as the user signed in to <paramref name="sessionId"/>, on their desktop.</summary>
    /// <exception cref="Win32Exception">Windows refused (for example, not running as LocalSystem).</exception>
    public static int StartInSession(uint sessionId, string exePath, string arguments)
    {
        if (!WTSQueryUserToken(sessionId, out var token))
        {
            throw new Win32Exception(Marshal.GetLastWin32Error(), "Could not get the signed-in user's token.");
        }

        var environment = IntPtr.Zero;
        try
        {
            if (!CreateEnvironmentBlock(out environment, token, false))
            {
                environment = IntPtr.Zero;
            }

            var startup = new StartupInfo
            {
                cb = Marshal.SizeOf<StartupInfo>(),
                lpDesktop = @"winsta0\default",
            };
            var commandLine = new StringBuilder($"\"{exePath}\" {arguments}");

            if (!CreateProcessAsUser(token, exePath, commandLine, IntPtr.Zero, IntPtr.Zero, false,
                    CreateUnicodeEnvironment, environment, Path.GetDirectoryName(exePath), ref startup, out var process))
            {
                throw new Win32Exception(Marshal.GetLastWin32Error(), "Could not start Spell to Play for the user.");
            }

            CloseHandle(process.hThread);
            CloseHandle(process.hProcess);
            return process.dwProcessId;
        }
        finally
        {
            if (environment != IntPtr.Zero)
            {
                DestroyEnvironmentBlock(environment);
            }

            CloseHandle(token);
        }
    }

    private static T? QuerySession<T>(uint sessionId, int infoClass, Func<IntPtr, T> read)
    {
        if (!WTSQuerySessionInformation(IntPtr.Zero, sessionId, infoClass, out var buffer, out _))
        {
            return default;
        }

        try
        {
            return read(buffer);
        }
        finally
        {
            WTSFreeMemory(buffer);
        }
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct StartupInfo
    {
        public int cb;
        public string? lpReserved;
        public string? lpDesktop;
        public string? lpTitle;
        public int dwX;
        public int dwY;
        public int dwXSize;
        public int dwYSize;
        public int dwXCountChars;
        public int dwYCountChars;
        public int dwFillAttribute;
        public int dwFlags;
        public short wShowWindow;
        public short cbReserved2;
        public IntPtr lpReserved2;
        public IntPtr hStdInput;
        public IntPtr hStdOutput;
        public IntPtr hStdError;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct WtsSessionInfo
    {
        public uint SessionId;
        public string? WinStationName;
        public int State;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ProcessInformation
    {
        public IntPtr hProcess;
        public IntPtr hThread;
        public int dwProcessId;
        public int dwThreadId;
    }

    [DllImport("wtsapi32.dll", SetLastError = true)]
    private static extern bool WTSQueryUserToken(uint sessionId, out IntPtr token);

    [DllImport("wtsapi32.dll", EntryPoint = "WTSQuerySessionInformationW", SetLastError = true)]
    private static extern bool WTSQuerySessionInformation(IntPtr server, uint sessionId, int infoClass, out IntPtr buffer, out uint bytes);

    [DllImport("wtsapi32.dll")]
    private static extern void WTSFreeMemory(IntPtr memory);

    [DllImport("wtsapi32.dll", EntryPoint = "WTSEnumerateSessionsW", SetLastError = true)]
    private static extern bool WTSEnumerateSessions(IntPtr server, int reserved, int version, out IntPtr sessionInfo, out int count);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetNamedPipeClientSessionId(Microsoft.Win32.SafeHandles.SafePipeHandle pipe, out uint clientSessionId);

    [DllImport("userenv.dll", SetLastError = true)]
    private static extern bool CreateEnvironmentBlock(out IntPtr environment, IntPtr token, bool inherit);

    [DllImport("userenv.dll", SetLastError = true)]
    private static extern bool DestroyEnvironmentBlock(IntPtr environment);

    [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool CreateProcessAsUser(
        IntPtr token, string? applicationName, StringBuilder commandLine, IntPtr processAttributes, IntPtr threadAttributes,
        bool inheritHandles, uint creationFlags, IntPtr environment, string? currentDirectory,
        ref StartupInfo startupInfo, out ProcessInformation processInformation);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool CloseHandle(IntPtr handle);
}
