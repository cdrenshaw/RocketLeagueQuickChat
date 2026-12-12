using RocketLeagueQuickChat.Presentation.Common;
using RocketLeagueQuickChat.Presentation.Tests.TestSupport;

namespace RocketLeagueQuickChat.Presentation.Tests.Common;

public sealed class CoalescedRefreshTests
{
    private readonly QueuedDispatcher ui = new();
    private int count;

    [Fact]
    public void Many_requests_make_one_refresh()
    {
        var refresh = new CoalescedRefresh(ui, () => count++);

        Parallel.For(0, 100, _ => refresh.Request());
        Assert.Equal(0, count);
        ui.Run();

        Assert.Equal(1, count);
    }

    [Fact]
    public void A_request_made_during_a_refresh_makes_another()
    {
        CoalescedRefresh? refresh = null;
        refresh = new CoalescedRefresh(ui, () =>
        {
            if (++count == 1)
            {
                refresh!.Request();
            }
        });

        refresh.Request();
        ui.Run();

        Assert.Equal(2, count);
    }
}
