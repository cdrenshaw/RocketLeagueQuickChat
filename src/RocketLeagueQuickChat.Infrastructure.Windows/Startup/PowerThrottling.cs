using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Windows.Win32;
using Windows.Win32.System.Threading;

namespace RocketLeagueQuickChat.Infrastructure.Windows.Startup;

/// <summary>
/// Keeps Windows from slowing this process down while its window is hidden, which is nearly always. It affects this process
/// only and ends with it.
/// </summary>
public static class PowerThrottling
{
    private const int InvalidParameter = 87;

    /// <summary>
    /// Asks for full speed, and asks Windows to honor timer requests while the window is hidden. The app makes none of those
    /// requests; whether the second matters to its high-resolution timer isn't documented, and asking is harmless. A Windows
    /// that refuses the pair is asked for the first alone. Returns 0, or the Win32 error, which the host logs: without this
    /// the app still works, perhaps with less even timing.
    /// </summary>
    public static int OptOut()
    {
        // Always true where .NET 11 runs. The check is what tells the compiler so.
        if (!OperatingSystem.IsWindowsVersionAtLeast(10))
        {
            return 0;
        }

        return OptOut(TurnOff);
    }

    internal static int OptOut(Func<uint, int> turnOff)
    {
        var error = turnOff(PInvoke.PROCESS_POWER_THROTTLING_EXECUTION_SPEED | PInvoke.PROCESS_POWER_THROTTLING_IGNORE_TIMER_RESOLUTION);
        return error == InvalidParameter ? turnOff(PInvoke.PROCESS_POWER_THROTTLING_EXECUTION_SPEED) : error;
    }

    /// <summary>ControlMask names the mechanisms to control, and a StateMask without them turns them off.</summary>
    [SupportedOSPlatform("windows10.0")]
    private static unsafe int TurnOff(uint mechanisms)
    {
        var state = new PROCESS_POWER_THROTTLING_STATE
        {
            Version = PInvoke.PROCESS_POWER_THROTTLING_CURRENT_VERSION,
            ControlMask = mechanisms,
            StateMask = 0,
        };

        // GetCurrentProcess is a constant that means "this process", not a handle to open or close.
        var succeeded = PInvoke.SetProcessInformation(
            PInvoke.GetCurrentProcess(),
            PROCESS_INFORMATION_CLASS.ProcessPowerThrottling,
            &state,
            (uint)sizeof(PROCESS_POWER_THROTTLING_STATE));
        return succeeded ? 0 : Math.Max(1, Marshal.GetLastPInvokeError());
    }
}
