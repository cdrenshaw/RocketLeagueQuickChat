using RocketLeagueQuickChat.Application;
using RocketLeagueQuickChat.Application.Chats;
using RocketLeagueQuickChat.Application.Tests.TestSupport;
using RocketLeagueQuickChat.Domain.Chats;
using RocketLeagueQuickChat.Presentation.Chats;
using RocketLeagueQuickChat.Presentation.Tests.TestSupport;

namespace RocketLeagueQuickChat.Presentation.Tests.Chats;

public sealed class UndoDeleteViewModelTests
{
    private static readonly TimeSpan AlmostAll = UndoDeleteViewModel.OpenTime - TimeSpan.FromMilliseconds(1);

    [Fact]
    public async Task Undo_brings_it_back_in_its_place()
    {
        using var app = await StartAsync();
        await DeleteAsync(app, "Two");

        await app.Undo.UndoCommand.ExecuteAsync(null);

        Assert.Equal(["One", "Two", "Three"], app.List.Cards.Select(c => c.Message));
        Assert.Equal(TestChats.F14, app.Stored[1].Trigger);
        Assert.False(app.Undo.IsOpen);
        Assert.False(app.Notice.IsOpen);
    }

    [Fact]
    public async Task The_offer_ends_after_ten_seconds()
    {
        using var app = await StartAsync();
        await DeleteAsync(app, "Two");

        Pass(app, AlmostAll);
        Assert.True(app.Undo.IsOpen);

        Pass(app, TimeSpan.FromMilliseconds(1));
        Assert.False(app.Undo.IsOpen);
    }

    [Fact]
    public async Task A_second_delete_joins_the_first_and_starts_the_time_again()
    {
        using var app = await StartAsync();
        await DeleteAsync(app, "One");
        Pass(app, AlmostAll);

        await DeleteAsync(app, "Two");
        Assert.Equal("Deleted 2 quick chats", app.Undo.Text);
        Pass(app, AlmostAll);
        Assert.True(app.Undo.IsOpen);

        await app.Undo.UndoCommand.ExecuteAsync(null);
        Assert.Equal(["One", "Two", "Three"], app.List.Cards.Select(c => c.Message));
    }

    [Fact]
    public async Task It_does_not_close_under_the_players_hand()
    {
        using var app = await StartAsync();
        await DeleteAsync(app, "One");

        app.Undo.IsHeld = true;
        Pass(app, TimeSpan.FromHours(1));
        Assert.True(app.Undo.IsOpen);

        app.Undo.IsHeld = false;
        Pass(app, AlmostAll);
        Assert.True(app.Undo.IsOpen);
        Pass(app, TimeSpan.FromMilliseconds(1));
        Assert.False(app.Undo.IsOpen);
    }

    [Fact]
    public async Task An_undo_that_fails_loses_nothing_and_can_be_tried_again()
    {
        using var app = await StartAsync();
        await DeleteAsync(app, "One");
        app.Repository.FailNext(new UserFacingException("The disk is full."));

        await app.Undo.UndoCommand.ExecuteAsync(null);
        Assert.Equal("The disk is full.", app.Notice.Text);
        Pass(app, TimeSpan.FromHours(1));
        Assert.True(app.Undo.IsOpen);

        await app.Undo.UndoCommand.ExecuteAsync(null);
        Assert.Equal(["One", "Two", "Three"], app.List.Cards.Select(c => c.Message));
        Assert.False(app.Undo.IsOpen);
    }

    [Fact]
    public async Task After_a_failed_undo_a_later_delete_does_not_bring_the_time_limit_back()
    {
        using var app = await StartAsync();
        await DeleteAsync(app, "One");
        app.Repository.FailNext(new UserFacingException("The disk is full."));
        await app.Undo.UndoCommand.ExecuteAsync(null);

        await DeleteAsync(app, "Two");
        Pass(app, TimeSpan.FromHours(1));

        Assert.Equal("Deleted 2 quick chats", app.Undo.Text);
        Assert.True(app.Undo.IsOpen);
    }

    [Fact]
    public async Task One_deleted_during_an_undo_gets_its_own_ten_seconds()
    {
        using var app = await StartAsync();
        await DeleteAsync(app, "One");
        app.Repository.Gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var undo = app.Undo.UndoCommand.ExecuteAsync(null);
        app.Undo.Add(TestChats.Chat("Late"));

        app.Repository.Gate.SetResult();
        await undo;

        Assert.Equal("Deleted \"Late\"", app.Undo.Text);
        Pass(app, AlmostAll);
        Assert.True(app.Undo.IsOpen);
        Pass(app, TimeSpan.FromMilliseconds(1));
        Assert.False(app.Undo.IsOpen);
    }

    /// <summary>The bar holds the only copy, so neither its time nor the player can close it before the undo is done.</summary>
    [Theory]
    [InlineData("time")]
    [InlineData("time after the pointer left")]
    [InlineData("close button")]
    public void Nothing_closes_the_bar_during_an_undo(string attempt) => UiThread.Run(async () =>
    {
        using var app = await StartAsync();
        await DeleteAsync(app, "One");
        app.Undo.IsHeld = attempt == "time after the pointer left";
        app.Repository.Gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        app.Repository.FailNext(new UserFacingException("The disk is full."));

        var undo = app.Undo.UndoCommand.ExecuteAsync(null);
        app.Undo.IsHeld = false;
        if (attempt == "close button")
        {
            app.Undo.DismissCommand.Execute(null);
        }
        else
        {
            Pass(app, UndoDeleteViewModel.OpenTime);
        }

        app.Repository.Gate.SetResult();
        await undo;
        Assert.True(app.Undo.IsOpen);

        await app.Undo.UndoCommand.ExecuteAsync(null);
        Assert.Equal(["One", "Two", "Three"], app.List.Cards.Select(c => c.Message));
    });

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task After_a_failed_undo_is_dealt_with_the_time_limit_is_back(bool triesAgain)
    {
        using var app = await StartAsync();
        await DeleteAsync(app, "One");
        app.Repository.FailNext(new UserFacingException("The disk is full."));
        await app.Undo.UndoCommand.ExecuteAsync(null);
        if (triesAgain)
        {
            await app.Undo.UndoCommand.ExecuteAsync(null);
        }
        else
        {
            app.Undo.DismissCommand.Execute(null);
        }

        await DeleteAsync(app, "Two");
        Assert.True(app.Undo.IsOpen);
        Pass(app, UndoDeleteViewModel.OpenTime);

        Assert.False(app.Undo.IsOpen);
    }

    [Fact]
    public async Task A_key_taken_meanwhile_is_explained()
    {
        using var app = await StartAsync();
        await DeleteAsync(app, "One");
        _ = await app.Service.SaveAsync(new QuickChatDraft(null, "New", Channel.All, TestChats.F13), Harness.Token);

        await app.Undo.UndoCommand.ExecuteAsync(null);

        Assert.Equal("No key", app.Card("One").KeyText);
        Assert.Equal("\"One\": F13 is already used by \"New\". It came back without a key.", app.Notice.Text);
        Assert.False(app.Undo.IsOpen);
    }

    [Fact]
    public void A_second_press_during_an_undo_is_ignored() => UiThread.Run(async () =>
    {
        using var app = await StartAsync();
        await DeleteAsync(app, "One");
        app.Repository.Gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        var undo = app.Undo.UndoCommand.ExecuteAsync(null);
        Assert.True(app.Undo.UndoCommand.CanExecute(null));
        await app.Undo.UndoCommand.ExecuteAsync(null);
        app.Repository.Gate.SetResult();
        await undo;

        Assert.Equal(["One", "Two", "Three"], app.Stored.Select(c => c.Message));
        Assert.False(app.Undo.IsOpen);
        Assert.False(app.Notice.IsOpen);
    });

    [Fact]
    public async Task Dismissing_lets_go_of_them()
    {
        using var app = await StartAsync();
        await DeleteAsync(app, "One");

        app.Undo.DismissCommand.Execute(null);
        Assert.False(app.Undo.IsOpen);

        await DeleteAsync(app, "Two");
        Assert.Equal("Deleted \"Two\"", app.Undo.Text);
    }

    private static Task<Harness> StartAsync() => Harness.StartAsync(
        TestChats.Chat("One", TestChats.F13, sortOrder: 0),
        TestChats.Chat("Two", TestChats.F14, sortOrder: 1),
        TestChats.Chat("Three", TestChats.F15, sortOrder: 2));

    private static Task DeleteAsync(Harness app, string message) => app.Card(message).DeleteCommand.ExecuteAsync(null);

    private static void Pass(Harness app, TimeSpan span)
    {
        app.Time.Advance(span);
        app.Ui.Run();
    }
}
