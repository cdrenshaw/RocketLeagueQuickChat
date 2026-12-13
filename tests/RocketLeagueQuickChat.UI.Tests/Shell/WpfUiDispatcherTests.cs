using System.Windows.Threading;
using RocketLeagueQuickChat.UI.Shell;
using RocketLeagueQuickChat.UI.Tests.Support;

namespace RocketLeagueQuickChat.UI.Tests.Shell;

[Collection(WpfApp.Collection)]
public sealed class WpfUiDispatcherTests
{
    /// <summary>Even from the UI thread: whoever posts is in the middle of something.</summary>
    [Fact]
    public Task A_posted_action_runs_later_and_in_turn() => WpfApp.RunAsync(async () =>
    {
        var ui = new WpfUiDispatcher(Dispatcher.CurrentDispatcher);
        List<int> ran = [];

        ui.Post(() => ran.Add(1));
        ui.Post(() => ran.Add(2));
        Assert.Empty(ran);
        await Dispatcher.Yield(DispatcherPriority.Background);

        Assert.Equal([1, 2], ran);
    });
}
