using RocketLeagueQuickChat.Infrastructure.Windows.Input;

namespace RocketLeagueQuickChat.Infrastructure.Windows.Tests.Support;

/// <summary>A desktop with no real windows. Set <see cref="Foreground"/> from any thread.</summary>
internal sealed class FakeWindows : IWindowReader, IProcessDirectory
{
    public const uint OwnPid = 100;
    public const nint Game = 10;
    public const nint Browser = 20;
    public const nint Own = 30;

    private readonly Dictionary<nint, Window> windows = new()
    {
        [Game] = new(1, 200, "RocketLeague.exe", "Rocket League (64-bit, DX11, Cooked)"),
        [Browser] = new(2, 300, "browser.exe", "A web page"),
        [Own] = new(3, OwnPid, "RLQC.exe", "Never read"),
    };

    private long foreground;
    private int snapshots;

    /// <summary>When set, runs first whenever the window in front is read, on the reading thread.</summary>
    public Action? OnRead { get; set; }

    public nint Foreground
    {
        get
        {
            OnRead?.Invoke();
            return (nint)Volatile.Read(ref foreground);
        }
        set => Volatile.Write(ref foreground, value);
    }

    public uint OwnProcessId => OwnPid;

    /// <summary>How many times the process list was read.</summary>
    public int Snapshots => Volatile.Read(ref snapshots);

    public Window this[nint window]
    {
        get => windows[window];
        set => windows[window] = value;
    }

    public (uint ThreadId, uint ProcessId) OwnerOf(nint window) =>
        windows.TryGetValue(window, out var found) ? (found.ThreadId, found.ProcessId) : (0, 0);

    public bool IsMinimized(nint window) => windows.TryGetValue(window, out var found) && found.IsMinimized;

    public string TitleOf(nint window)
    {
        Assert.NotEqual(OwnPid, OwnerOf(window).ProcessId);
        return windows[window].Title;
    }

    public string ClassNameOf(nint window)
    {
        Assert.NotEqual(OwnPid, OwnerOf(window).ProcessId);
        return "Class" + window;
    }

    public string ExeNameOf(uint processId)
    {
        _ = Interlocked.Increment(ref snapshots);
        return windows.Values.FirstOrDefault(w => w.ProcessId == processId)?.ExeName ?? "";
    }

    public sealed record Window(uint ThreadId, uint ProcessId, string ExeName, string Title, bool IsMinimized = false);
}
