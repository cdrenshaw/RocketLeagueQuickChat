using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using RocketLeagueQuickChat.Application.Tests.TestSupport;
using RocketLeagueQuickChat.Presentation.Tests.TestSupport;
using RocketLeagueQuickChat.UI.Tests.Support;

namespace RocketLeagueQuickChat.UI.Tests.Views;

/// <summary>Keys go through WPF's own routing here, because the list box has plans for some of them too.</summary>
[Collection(WpfApp.Collection)]
public sealed class QuickChatListTests
{
    [Fact]
    public Task Space_turns_a_card_off_and_on() => WpfApp.RunAsync(async () =>
    {
        using var app = await Harness.StartAsync(TestChats.Chat("GG", TestChats.F13));
        var item = await ShowCardAsync(app);

        Assert.True(TestKeyboard.Down(item, Key.Space));
        Assert.False(app.Card("GG").Enabled.IsOn);

        Assert.True(TestKeyboard.Down(item, Key.Space));
        Assert.True(app.Card("GG").Enabled.IsOn);
    });

    [Fact]
    public Task Enter_edits_a_card() => WpfApp.RunAsync(async () =>
    {
        using var app = await Harness.StartAsync(TestChats.Chat("GG", TestChats.F13));

        Assert.True(TestKeyboard.Down(await ShowCardAsync(app), Key.Enter));

        Assert.Equal("GG", app.List.Editor?.Message);
    });

    [Fact]
    public Task Delete_deletes_a_card() => WpfApp.RunAsync(async () =>
    {
        using var app = await Harness.StartAsync(TestChats.Chat("GG", TestChats.F13));

        Assert.True(TestKeyboard.Down(await ShowCardAsync(app), Key.Delete));
        await app.Card("GG").DeleteCommand.ExecutionTask!;

        Assert.Empty(app.Stored);
        Assert.True(app.Undo.IsOpen);
    });

    /// <summary>Held since it closed a question, say, or meant for something else.</summary>
    [Theory]
    [InlineData(Key.Delete, false, Key.LeftCtrl)]
    [InlineData(Key.Delete, true)]
    [InlineData(Key.Space, true)]
    [InlineData(Key.Enter, false, Key.LeftAlt)]
    public Task Only_a_fresh_press_of_the_key_alone_counts(Key key, bool isRepeat, params Key[] held) => WpfApp.RunAsync(async () =>
    {
        using var app = await Harness.StartAsync(TestChats.Chat("GG", TestChats.F13));

        _ = TestKeyboard.Down(await ShowCardAsync(app), key, isRepeat, held);

        var card = app.Card("GG");
        Assert.Null(card.DeleteCommand.ExecutionTask);
        Assert.Null(card.EditCommand.ExecutionTask);
        Assert.True(card.Enabled.IsOn);
    });

    [Fact]
    public Task A_click_edits_a_card() => WpfApp.RunAsync(async () =>
    {
        using var app = await Harness.StartAsync(TestChats.Chat("GG", TestChats.F13));
        var item = await ShowCardAsync(app);

        Click(Layout.Shown(item).OfType<TextBlock>().Single(t => t.Text == "GG"));

        Assert.Equal("GG", app.List.Editor?.Message);
    });

    [Fact]
    public Task A_click_on_the_cards_switch_does_not_edit_it() => WpfApp.RunAsync(async () =>
    {
        using var app = await Harness.StartAsync(TestChats.Chat("GG", TestChats.F13));
        var item = await ShowCardAsync(app);

        Click(Layout.Shown(item).OfType<ToggleButton>().Single());

        Assert.Null(app.List.Editor);
    });

    private static async Task<ListBoxItem> ShowCardAsync(Harness app) =>
        Assert.Single(Layout.Shown(await Layout.ShowAsync(app)).OfType<ListBoxItem>());

    /// <summary>The button comes up over it, which is when a click counts.</summary>
    private static void Click(UIElement element) =>
        element.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = Mouse.MouseUpEvent });
}
