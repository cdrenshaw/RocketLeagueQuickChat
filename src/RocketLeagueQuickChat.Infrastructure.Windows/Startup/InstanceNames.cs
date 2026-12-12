using System.ComponentModel;
using System.Runtime.InteropServices;
using Windows.Win32;

namespace RocketLeagueQuickChat.Infrastructure.Windows.Startup;

/// <summary>What one running RL Quick Chat is known by in a Windows session: its mutex and its pipe.</summary>
internal static class InstanceNames
{
    private const string AppId = "dccfda72-ca51-4d2b-a66a-57cda5374517";

    /// <summary>The Local prefix keeps a mutex to this Windows session, so each signed-in player has their own instance.</summary>
    public const string Mutex = @"Local\RLQC-" + AppId;

    /// <summary>Pipe names are shared by every session, so this one carries the session's number.</summary>
    public static string Pipe
    {
        get
        {
            if (!PInvoke.ProcessIdToSessionId((uint)Environment.ProcessId, out var sessionId))
            {
                throw new Win32Exception(Marshal.GetLastPInvokeError());
            }

            return $"RLQC-{sessionId}-{AppId}";
        }
    }
}
