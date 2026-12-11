using RocketLeagueQuickChat.Application.Engine;
using RocketLeagueQuickChat.Application.Input;
using RocketLeagueQuickChat.Application.Tests.TestSupport;
using RocketLeagueQuickChat.Application.Typing;
using RocketLeagueQuickChat.Domain.Keys;
using RocketLeagueQuickChat.Domain.Typing;

namespace RocketLeagueQuickChat.Application.Tests.Engine;

public class TypingRunHandleTests
{
    [Fact]
    public void Cancel_cancels_the_token_and_keeps_the_reason()
    {
        using var run = NewRun();

        run.Cancel(TypingStop.FocusLost);

        Assert.True(run.Token.IsCancellationRequested);
        Assert.Equal(TypingStop.FocusLost, run.CancelReason);
    }

    [Fact]
    public void The_first_cancel_reason_wins()
    {
        using var run = NewRun();

        run.Cancel(TypingStop.FocusLost);
        run.Cancel(TypingStop.Closing);

        Assert.Equal(TypingStop.FocusLost, run.CancelReason);
    }

    [Fact]
    public void Cancel_after_dispose_is_a_no_op()
    {
        var run = NewRun();
        run.Dispose();

        run.Cancel(TypingStop.Closing);

        Assert.Null(run.CancelReason);
        Assert.False(run.Token.IsCancellationRequested);
    }

    [Fact]
    public void Disposing_twice_is_harmless()
    {
        var run = NewRun();
        run.Cancel(TypingStop.Cancelled);

        run.Dispose();
        run.Dispose();

        Assert.Equal(TypingStop.Cancelled, run.CancelReason);
        Assert.True(run.Token.IsCancellationRequested);
    }

    private static TypingRunHandle NewRun()
    {
        var chat = TestChats.Chat("GG", TestChats.F13);
        var press = new HotkeyPress(chat.Id, TestChats.F13, false, 0);
        return new TypingRunHandle(chat, VirtualKeys.T, TypingSettings.Default, TestWindows.Game, press);
    }
}
