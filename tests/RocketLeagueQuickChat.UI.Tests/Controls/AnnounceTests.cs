using System.Windows.Controls;
using System.Windows.Threading;
using RocketLeagueQuickChat.UI.Controls;
using RocketLeagueQuickChat.UI.Tests.Support;

namespace RocketLeagueQuickChat.UI.Tests.Controls;

[Collection(WpfApp.Collection)]
public sealed class AnnounceTests
{
    /// <summary>By the time it's said, the element shows only the last of them.</summary>
    [Fact]
    public Task Several_changes_in_a_row_are_said_once() => WpfApp.RunAsync(async () =>
    {
        var element = new TextBlock();
        var said = 0;
        void Count(object? sender, DispatcherHookEventArgs e) => said += e.Operation.Priority == DispatcherPriority.Background ? 1 : 0;

        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        element.Dispatcher.Hooks.OperationPosted += Count;
        try
        {
            Announce.SetText(element, "No key");
            Announce.SetText(element, "");
            Announce.SetText(element, "F13");
            Assert.Equal(1, said);
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);

            Announce.SetText(element, "F14");
            Assert.Equal(2, said);
        }
        finally
        {
            element.Dispatcher.Hooks.OperationPosted -= Count;
        }
    });
}
