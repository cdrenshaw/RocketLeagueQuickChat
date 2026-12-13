using Microsoft.Extensions.Time.Testing;
using RocketLeagueQuickChat.Presentation.Shell;
using RocketLeagueQuickChat.Presentation.Tests.TestSupport;

namespace RocketLeagueQuickChat.Presentation.Tests.Shell;

public sealed class NoticeViewModelTests : IDisposable
{
    private readonly FakeTimeProvider time = new();
    private readonly QueuedDispatcher ui = new();
    private readonly NoticeViewModel notice;

    public NoticeViewModelTests() => notice = new NoticeViewModel(time, ui);

    public void Dispose() => notice.Dispose();

    [Fact]
    public void Nothing_shows_at_first() => Assert.False(notice.IsOpen);

    [Fact]
    public void Good_news_goes_away_by_itself()
    {
        notice.ShowInfo("Saved.");
        Assert.True(notice.IsOpen);
        Assert.Equal("Saved.", notice.Text);
        Assert.Equal(NoticeLevel.Info, notice.Level);

        Pass(NoticeViewModel.InfoTime - TimeSpan.FromMilliseconds(1));
        Assert.True(notice.IsOpen);

        Pass(TimeSpan.FromMilliseconds(1));
        Assert.False(notice.IsOpen);
    }

    /// <summary>Also when the timer of a shorter one is still running.</summary>
    [Fact]
    public void What_the_player_still_has_to_do_stays_until_it_is_dismissed()
    {
        notice.ShowInfo("Added 2 quick chats.");
        notice.ShowLastingInfo("Added 2 quick chats. 1 needs a key.");

        Pass(TimeSpan.FromHours(1));

        Assert.True(notice.IsOpen);
        Assert.Equal(NoticeLevel.Info, notice.Level);
        notice.DismissCommand.Execute(null);
        Assert.False(notice.IsOpen);
    }

    [Fact]
    public void A_problem_stays_until_it_is_dismissed()
    {
        notice.ShowProblem("That didn't work.");
        Pass(TimeSpan.FromHours(1));
        Assert.True(notice.IsOpen);

        notice.DismissCommand.Execute(null);
        Assert.False(notice.IsOpen);
    }

    [Fact]
    public void A_problem_is_not_closed_by_the_notice_before_it()
    {
        notice.ShowInfo("Saved.");
        notice.ShowProblem("That didn't work.");

        Pass(NoticeViewModel.InfoTime);

        Assert.True(notice.IsOpen);
    }

    [Fact]
    public void A_tick_already_on_its_way_does_not_close_a_new_notice()
    {
        notice.ShowInfo("First.");
        time.Advance(NoticeViewModel.InfoTime);
        Assert.Equal(1, ui.Pending);

        notice.ShowInfo("Second.");
        ui.Run();

        Assert.True(notice.IsOpen);
        Assert.Equal("Second.", notice.Text);
    }

    private void Pass(TimeSpan span)
    {
        time.Advance(span);
        ui.Run();
    }
}
