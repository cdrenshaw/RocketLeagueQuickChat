using System.Runtime.InteropServices;

namespace RocketLeagueQuickChat.Infrastructure.Windows.Tests.Support;

/// <summary>Windows functions only the tests need, kept out of the app's own list.</summary>
internal static partial class Interop
{
    [LibraryImport("kernel32.dll", EntryPoint = "GetCurrentThreadId")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    public static partial uint CurrentThreadId();

    /// <summary>How long the calling thread has really run, in Windows' steps of 15.6 ms.</summary>
    public static TimeSpan CurrentThreadProcessorTime()
    {
        Assert.True(GetThreadTimes(GetCurrentThread(), out _, out _, out var kernel, out var user));
        return TimeSpan.FromTicks(kernel + user);
    }

    /// <summary>Which kinds of power throttling this process has decided for itself, and which of those it has on.</summary>
    public static (uint Controlled, uint On) CurrentProcessPowerThrottling()
    {
        const int processPowerThrottling = 4;
        var state = new PowerThrottlingState { Version = 1 };
        Assert.True(GetProcessInformation(GetCurrentProcess(), processPowerThrottling, ref state, (uint)Marshal.SizeOf<PowerThrottlingState>()));
        return (state.ControlMask, state.StateMask);
    }

    [LibraryImport("kernel32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial nint GetCurrentThread();

    [LibraryImport("kernel32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetThreadTimes(nint thread, out long created, out long exited, out long kernel, out long user);

    [LibraryImport("kernel32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial nint GetCurrentProcess();

    [LibraryImport("kernel32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetProcessInformation(nint process, int informationClass, ref PowerThrottlingState state, uint size);

    private struct PowerThrottlingState
    {
        public uint Version;
        public uint ControlMask;
        public uint StateMask;
    }
}
