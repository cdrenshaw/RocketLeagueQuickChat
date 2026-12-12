using RocketLeagueQuickChat.Infrastructure.Windows.Startup;
using RocketLeagueQuickChat.Infrastructure.Windows.Tests.Support;

namespace RocketLeagueQuickChat.Infrastructure.Windows.Tests.Startup;

public sealed class PowerThrottlingTests
{
    // Changes this test process only, and ends with it.
    [DesktopFact]
    public void Windows_accepts_the_request()
    {
        Assert.Equal(0, PowerThrottling.OptOut());

        // Controlled and not on, which is off. Asking Windows to throttle the app would also have returned 0.
        var (controlled, on) = Interop.CurrentProcessPowerThrottling();
        Assert.Equal(1u, controlled & 1);
        Assert.Equal(0u, on);
    }

    [Fact]
    public void A_Windows_that_refuses_the_pair_is_asked_for_full_speed_alone()
    {
        List<uint> asked = [];

        var error = PowerThrottling.OptOut(mechanisms =>
        {
            asked.Add(mechanisms);
            return asked.Count == 1 ? 87 : 0;
        });

        Assert.Equal(0, error);
        Assert.Equal([5u, 1u], asked);
    }
}
