using RocketLeagueQuickChat.Application;
using RocketLeagueQuickChat.Application.Tests.Fakes;
using RocketLeagueQuickChat.Presentation.Common;
using RocketLeagueQuickChat.Presentation.Shell;
using RocketLeagueQuickChat.Presentation.Tests.TestSupport;

namespace RocketLeagueQuickChat.Presentation.Tests.Common;

/// <summary>Over a store that trims what it's given and refuses "bad".</summary>
public sealed class TextSettingViewModelTests : IDisposable
{
    private readonly NoticeViewModel notice = new(TimeProvider.System, new QueuedDispatcher());
    private readonly ListLogger<ServiceCalls> log = new();
    private readonly List<string> asked = [];
    private readonly Queue<TaskCompletionSource> gates = new();
    private readonly TextSettingViewModel setting;
    private string stored = "25";

    public TextSettingViewModelTests()
    {
        setting = new TextSettingViewModel(StoreAsync, new ServiceCalls(notice, log));
        setting.Show(stored);
    }

    public void Dispose() => notice.Dispose();

    [Fact]
    public void Typing_alone_stores_nothing()
    {
        setting.Text = "40";

        Assert.True(setting.IsChanged);
        Assert.Empty(asked);
    }

    [Fact]
    public async Task Leaving_the_box_stores_the_text_and_shows_it_as_it_is_stored()
    {
        setting.Text = " 40 ";

        setting.CommitCommand.Execute(null);
        await setting.LastChange;

        Assert.Equal("40", stored);
        Assert.Equal("40", setting.Text);
        Assert.False(setting.IsChanged);
        Assert.Null(setting.Problem);
    }

    [Fact]
    public async Task Leaving_the_box_as_it_was_stores_nothing()
    {
        setting.CommitCommand.Execute(null);
        await setting.LastChange;

        Assert.Empty(asked);
    }

    [Fact]
    public async Task What_cant_be_stored_stays_in_the_box_with_the_reason_until_it_changes()
    {
        setting.Text = "bad";
        setting.CommitCommand.Execute(null);
        await setting.LastChange;

        Assert.Equal("bad", setting.Text);
        Assert.Equal("Not that.", setting.Problem);
        Assert.Equal("25", stored);
        Assert.Empty(notice.Text);

        setting.Text = "ba";
        Assert.Null(setting.Problem);
    }

    [Fact]
    public async Task Putting_back_what_is_stored_takes_the_reason_away()
    {
        setting.Text = "bad";
        setting.CommitCommand.Execute(null);
        await setting.LastChange;

        setting.RevertCommand.Execute(null);

        Assert.Equal("25", setting.Text);
        Assert.Null(setting.Problem);
        Assert.False(setting.IsChanged);
    }

    [Fact]
    public void A_refresh_leaves_a_text_alone_that_the_player_is_changing()
    {
        setting.Text = "4";

        setting.Show("30");
        Assert.Equal("4", setting.Text);

        setting.RevertCommand.Execute(null);
        Assert.Equal("30", setting.Text);

        setting.Show("35");
        Assert.Equal("35", setting.Text);
    }

    [Fact]
    public void What_comes_of_a_text_says_nothing_about_the_one_typed_since() => UiThread.Run(async () =>
    {
        var gate = Hold();
        setting.Text = "bad";
        setting.CommitCommand.Execute(null);

        setting.Text = "bad luck";
        gate.SetResult();
        await setting.LastChange;

        Assert.Equal("bad luck", setting.Text);
        Assert.Null(setting.Problem);
    });

    [Fact]
    public void Two_quick_changes_are_stored_in_order_and_the_last_one_stays() => UiThread.Run(async () =>
    {
        var first = Hold();
        var second = Hold();
        setting.Text = "40";
        setting.CommitCommand.Execute(null);
        setting.Text = "50";
        setting.CommitCommand.Execute(null);

        first.SetResult();
        second.SetResult();
        await setting.LastChange;

        Assert.Equal(["40", "50"], asked);
        Assert.Equal("50", stored);
        Assert.Equal("50", setting.Text);
    });

    /// <summary>Back to what was stored, while something else is on its way.</summary>
    [Fact]
    public void Changing_it_back_while_it_is_being_stored_stores_the_old_one_again() => UiThread.Run(async () =>
    {
        var gate = Hold();
        setting.Text = "40";
        setting.CommitCommand.Execute(null);
        setting.Text = "25";
        setting.CommitCommand.Execute(null);

        gate.SetResult();
        await setting.LastChange;

        Assert.Equal(["40", "25"], asked);
        Assert.Equal("25", stored);
        Assert.Equal("25", setting.Text);
    });

    [Fact]
    public async Task An_unexpected_failure_is_logged_and_told_in_general_words()
    {
        setting.Text = "broken";
        setting.CommitCommand.Execute(null);
        await setting.LastChange;

        Assert.DoesNotContain("secret", setting.Problem, StringComparison.Ordinal);
        Assert.Equal([5003], log.EventIds);
    }

    [Fact]
    public void A_text_typed_while_the_one_before_is_stored_is_left_alone() => UiThread.Run(async () =>
    {
        var gate = Hold();
        setting.Text = "40";
        setting.CommitCommand.Execute(null);
        setting.Text = "4";
        gate.SetResult();
        await setting.LastChange;

        Assert.Equal("4", setting.Text);
        Assert.Equal("40", stored);
    });

    /// <summary>Enter, and Esc before it was stored. The box mustn't show a value that isn't in use.</summary>
    [Fact]
    public void Putting_it_back_too_late_shows_what_was_stored_meanwhile() => UiThread.Run(async () =>
    {
        var first = Hold();
        var second = Hold();
        Commit("40");
        Commit("50");
        setting.RevertCommand.Execute(null);
        Assert.Equal("25", setting.Text);

        first.SetResult();
        second.SetResult();
        await setting.LastChange;

        Assert.Equal("50", stored);
        Assert.Equal("50", setting.Text);
        Assert.False(setting.IsChanged);

        void Commit(string text)
        {
            setting.Text = text;
            setting.CommitCommand.Execute(null);
        }
    });

    /// <summary>What was typed since is the player's again.</summary>
    [Fact]
    public void A_text_typed_after_putting_it_back_is_left_alone() => UiThread.Run(async () =>
    {
        var gate = Hold();
        setting.Text = "40";
        setting.CommitCommand.Execute(null);
        setting.RevertCommand.Execute(null);
        setting.Text = "6";
        gate.SetResult();
        await setting.LastChange;

        Assert.Equal("6", setting.Text);
    });

    [Fact]
    public void A_refresh_during_a_commit_leaves_the_box_alone() => UiThread.Run(async () =>
    {
        var gate = Hold();
        setting.Text = "40";
        setting.CommitCommand.Execute(null);
        setting.Text = "25";
        setting.Show("30");
        Assert.Equal("25", setting.Text);
        gate.SetResult();
        await setting.LastChange;
    });

    [Fact]
    public async Task After_a_commit_a_refresh_shows_what_is_stored_again()
    {
        setting.Text = "40";
        setting.CommitCommand.Execute(null);
        await setting.LastChange;

        setting.Show("50");

        Assert.Equal("50", setting.Text);
    }

    private TaskCompletionSource Hold()
    {
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        gates.Enqueue(gate);
        return gate;
    }

    private async Task StoreAsync(string text)
    {
        asked.Add(text);
        if (gates.TryDequeue(out var gate))
        {
            await gate.Task;
        }

        switch (text)
        {
            case "bad":
                throw new UserFacingException("Not that.");
            case "broken":
                throw new InvalidOperationException("secret detail");
            default:
                stored = text.Trim();
                setting.Show(stored);
                break;
        }
    }
}
