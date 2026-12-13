using RocketLeagueQuickChat.Application.Engine;
using RocketLeagueQuickChat.Application.Input;
using RocketLeagueQuickChat.Domain.Chats;
using RocketLeagueQuickChat.Presentation.Chats;
using RocketLeagueQuickChat.Presentation.Shell;

namespace RocketLeagueQuickChat.Presentation.Tests.Shell;

public sealed class StatusTextTests
{
    private static readonly TypingRun Run = new(Guid.NewGuid(), "GG go!", Channel.Team);

    public static TheoryData<ArmingVerdict> Verdicts => [.. Enum.GetValues<ArmingVerdict>()];

    [Theory]
    [InlineData(ArmingVerdict.NotRunning, StatusLevel.Problem, "Your keys aren't working", "Exit RL Quick Chat, then start it again.")]
    [InlineData(ArmingVerdict.SetupNotFinished, StatusLevel.Attention, "Finish setup", "Your keys work once you've accepted the notice.")]
    [InlineData(ArmingVerdict.NoKeys, StatusLevel.Attention, "No quick chat is ready", "Give one a key and turn it on.")]
    [InlineData(ArmingVerdict.SwitchedOff, StatusLevel.Paused, "Paused", "Turn quick chats on to use your keys.")]
    [InlineData(ArmingVerdict.CapturingKey, StatusLevel.Idle, "Choosing a key", "Your other keys are paused until you're done.")]
    [InlineData(ArmingVerdict.GameNotInFront, StatusLevel.Idle, "Ready: switch to Rocket League", "3 quick chats will work while it's in front.")]
    [InlineData(ArmingVerdict.Armed, StatusLevel.Active, "Armed: Rocket League is in front", "3 quick chats are ready.")]
    [InlineData(ArmingVerdict.ListeningEverywhere, StatusLevel.Caution, "Listening in every app", "3 quick chats are ready.")]
    public void Each_state_has_its_words(ArmingVerdict verdict, StatusLevel level, string title, string subtitle) =>
        Assert.Equal(new StatusDisplay(level, title, subtitle), StatusText.Describe(verdict, null, true, new ChatReadiness(3, 0)));

    [Fact]
    public void With_no_quick_chats_it_says_how_to_start() =>
        Assert.Equal(
            "Add a quick chat to get started",
            StatusText.Describe(ArmingVerdict.NoKeys, null, hasChats: false, default).Title);

    [Theory]
    [MemberData(nameof(Verdicts))]
    public void Every_state_can_be_shown_with_and_without_quick_chats(ArmingVerdict verdict)
    {
        Assert.NotEmpty(StatusText.Describe(verdict, null, true, default).Title);
        Assert.NotEmpty(StatusText.Describe(verdict, null, false, default).Subtitle);
    }

    [Theory]
    [InlineData(1, 0, "1 quick chat is ready.")]
    [InlineData(1, 1, "1 quick chat is ready. 1 needs attention.")]
    [InlineData(2, 2, "2 quick chats are ready. 2 need attention.")]
    public void Counts_read_naturally(int ready, int needAttention, string expected) =>
        Assert.Equal(expected, StatusText.Describe(ArmingVerdict.Armed, null, true, new ChatReadiness(ready, needAttention)).Subtitle);

    [Theory]
    [InlineData(ArmingVerdict.Armed)]
    [InlineData(ArmingVerdict.GameNotInFront)]
    [InlineData(ArmingVerdict.ListeningEverywhere)]
    public void It_never_claims_to_be_ready_when_no_quick_chat_can_work(ArmingVerdict verdict)
    {
        var display = StatusText.Describe(verdict, null, true, new ChatReadiness(0, 2));

        Assert.Equal("No quick chat is ready", display.Title);
        Assert.Equal(StatusLevel.Attention, display.Level);
    }

    [Theory]
    [MemberData(nameof(Verdicts))]
    public void Typing_wins_over_every_state(ArmingVerdict verdict) =>
        Assert.Equal(
            new StatusDisplay(StatusLevel.Active, "Typing \"GG go!\"", "In Team chat"),
            StatusText.Describe(verdict, Run, true, new ChatReadiness(1, 0)));

    [Fact]
    public void The_tray_never_shows_a_message()
    {
        var typing = StatusText.Describe(ArmingVerdict.Armed, Run, true, new ChatReadiness(1, 0));
        var ready = StatusText.Describe(ArmingVerdict.Armed, null, true, new ChatReadiness(1, 0));

        Assert.Equal("Typing", StatusText.DescribeForTray(ArmingVerdict.Armed, typing, Run));
        Assert.Equal("Armed: Rocket League is in front", StatusText.DescribeForTray(ArmingVerdict.Armed, ready, null));
    }

    /// <summary>The notice is in the window, and the tray menu only has Open.</summary>
    [Fact]
    public void The_tray_says_where_to_finish_setup()
    {
        var display = StatusText.Describe(ArmingVerdict.SetupNotFinished, null, false, default);

        Assert.Equal("Open to finish setup", StatusText.DescribeForTray(ArmingVerdict.SetupNotFinished, display, null));
    }
}
