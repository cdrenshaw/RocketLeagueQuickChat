using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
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

        Press(item, Key.Space);
        Assert.False(app.Card("GG").Enabled.IsOn);

        Press(item, Key.Space);
        Assert.True(app.Card("GG").Enabled.IsOn);
    });

    [Fact]
    public Task Enter_edits_a_card() => WpfApp.RunAsync(async () =>
    {
        using var app = await Harness.StartAsync(TestChats.Chat("GG", TestChats.F13));

        Press(await ShowCardAsync(app), Key.Enter);

        Assert.Equal("GG", app.List.Editor?.Message);
    });

    [Fact]
    public Task Delete_deletes_a_card() => WpfApp.RunAsync(async () =>
    {
        using var app = await Harness.StartAsync(TestChats.Chat("GG", TestChats.F13));

        Press(await ShowCardAsync(app), Key.Delete);
        await app.Card("GG").DeleteCommand.ExecutionTask!;

        Assert.Empty(app.Stored);
        Assert.True(app.Undo.IsOpen);
    });

    private static async Task<ListBoxItem> ShowCardAsync(Harness app) =>
        Assert.Single(Layout.Shown(await Layout.ShowAsync(app)).OfType<ListBoxItem>());

    private static void Press(UIElement element, Key key)
    {
        var source = new NoScreen { RootVisual = element };
        var preview = new KeyEventArgs(Keyboard.PrimaryDevice, source, 0, key) { RoutedEvent = Keyboard.PreviewKeyDownEvent };
        element.RaiseEvent(preview);
        element.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, source, 0, key)
        {
            RoutedEvent = Keyboard.KeyDownEvent,
            Handled = preview.Handled,
        });
    }

    /// <summary>A key event has to come from somewhere.</summary>
    private sealed class NoScreen : PresentationSource
    {
        public override Visual RootVisual { get; set; } = null!;

        public override bool IsDisposed => false;

        protected override CompositionTarget GetCompositionTargetCore() => null!;
    }
}
