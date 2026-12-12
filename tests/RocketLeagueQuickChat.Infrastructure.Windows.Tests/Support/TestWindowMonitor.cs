using RocketLeagueQuickChat.Application.Input;
using RocketLeagueQuickChat.Domain.Settings;

namespace RocketLeagueQuickChat.Infrastructure.Windows.Tests.Support;

/// <summary>
/// Says the test window is the target. The real monitor never would: the window belongs to the process that's typing, which
/// the app always refuses to type into.
/// </summary>
internal sealed class TestWindowMonitor(InputTestWindow window) : IForegroundMonitor
{
    public event EventHandler<ForegroundWindow>? Changed
    {
        add { }
        remove { }
    }

    public ForegroundWindow Current { get; } =
        new(window.Handle, window.ThreadId, 1, "test.exe", "", "", IsMinimized: false, IsSelf: false, IsGame: true);

    public ForegroundWindow LastOtherWindow => Current;

    public bool IsInFront(ForegroundWindow target) => window.IsInFront;

    public void SetGameDetection(GameDetection detection)
    {
    }
}
