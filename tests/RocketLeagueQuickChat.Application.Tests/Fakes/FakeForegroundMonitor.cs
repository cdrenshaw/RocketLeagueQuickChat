using RocketLeagueQuickChat.Application.Input;
using RocketLeagueQuickChat.Domain.Settings;

namespace RocketLeagueQuickChat.Application.Tests.Fakes;

/// <summary>
/// The window in front. <see cref="Current"/> is what the monitor last reported; <see cref="Live"/> is what is really in
/// front, and follows <see cref="Current"/> unless set. <see cref="IsInFront"/> reads <see cref="Live"/>, like the real
/// live check, and is written to the call log. <see cref="CurrentRead"/> runs each time <see cref="Current"/> is read.
/// </summary>
internal sealed class FakeForegroundMonitor(CallLog? log = null) : IForegroundMonitor
{
    private readonly Lock gate = new();
    private readonly List<GameDetection> gameDetections = [];
    private ForegroundWindow current = ForegroundWindow.None;
    private ForegroundWindow? live;
    private ForegroundWindow lastOther = ForegroundWindow.None;

    public event EventHandler<ForegroundWindow>? Changed;

    /// <summary>
    /// Runs outside the lock each time <see cref="Current"/> is read. The engine reads it once per press, after its
    /// stopping check and before it claims the run, so this can make another thread's call land between the two.
    /// </summary>
    public Action? CurrentRead { get; set; }

    public ForegroundWindow Current
    {
        get
        {
            ForegroundWindow window;
            lock (gate)
            {
                window = current;
            }

            CurrentRead?.Invoke();
            return window;
        }

        set
        {
            lock (gate)
            {
                current = value;
            }
        }
    }

    /// <summary>What is really in front: <see cref="Current"/> unless set.</summary>
    public ForegroundWindow Live
    {
        get
        {
            lock (gate)
            {
                return live ?? current;
            }
        }

        set
        {
            lock (gate)
            {
                live = value;
            }
        }
    }

    public ForegroundWindow LastOtherWindow
    {
        get
        {
            lock (gate)
            {
                return lastOther;
            }
        }

        set
        {
            lock (gate)
            {
                lastOther = value;
            }
        }
    }

    public IReadOnlyList<GameDetection> GameDetections
    {
        get
        {
            lock (gate)
            {
                return [.. gameDetections];
            }
        }
    }

    public bool IsInFront(ForegroundWindow target)
    {
        ArgumentNullException.ThrowIfNull(target);
        log?.Add("IsInFront");
        var window = Live;
        return target.Handle != 0
            && !target.IsSelf
            && window.IsSameWindowAs(target)
            && window.ThreadId == target.ThreadId
            && !window.IsMinimized;
    }

    /// <summary>A window change the monitor has heard about: sets both views, then raises <see cref="Changed"/>.</summary>
    public void SwitchTo(ForegroundWindow window)
    {
        lock (gate)
        {
            current = window;
            live = null;
        }

        Changed?.Invoke(this, window);
    }

    /// <summary>A window change the monitor hasn't heard about yet: only <see cref="Live"/> changes.</summary>
    public void SwitchLiveOnly(ForegroundWindow window) => Live = window;

    public void SetGameDetection(GameDetection detection)
    {
        lock (gate)
        {
            gameDetections.Add(detection);
        }
    }
}
