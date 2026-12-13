using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using RocketLeagueQuickChat.Application.Tests.TestSupport;
using RocketLeagueQuickChat.Presentation.Common;
using RocketLeagueQuickChat.Presentation.Tests.TestSupport;
using RocketLeagueQuickChat.UI.Controls;
using RocketLeagueQuickChat.UI.Tests.Support;

namespace RocketLeagueQuickChat.UI.Tests.Controls;

[Collection(WpfApp.Collection)]
public sealed class SettingBoxTests
{
    [Fact]
    public Task Typing_alone_stores_nothing_and_Enter_does() => WpfApp.RunAsync(async () =>
    {
        using var app = await Harness.StartAsync();
        var (box, setting) = await StartAsync(app);
        Assert.Equal("25", box.Text);

        box.Text = "40";
        Assert.Equal("40", setting.Text);
        Assert.Equal(0, app.SettingsRepository.SaveCount);

        Assert.True(TestKeyboard.Down(box, Key.Enter));
        await setting.CommitCommand.ExecutionTask!;
        Assert.Equal(40, app.SettingsRepository.Stored.Typing.ChatOpenWaitMs);
    });

    /// <summary>Alt+Tab too: the player may go straight back to the game.</summary>
    [Fact]
    public Task It_stores_when_the_keyboard_goes_elsewhere() => WpfApp.RunAsync(async () =>
    {
        using var app = await Harness.StartAsync();
        var (box, setting) = await StartAsync(app);
        box.Text = "40";

        // Its own menu is still about this box.
        var item = new MenuItem();
        var menu = new ContextMenu { PlacementTarget = box, Items = { item } };
        Leave(box, menu);
        Leave(box, item);
        Assert.Null(setting.CommitCommand.ExecutionTask);

        Leave(box, null);
        await setting.CommitCommand.ExecutionTask!;
        Assert.Equal(40, app.SettingsRepository.Stored.Typing.ChatOpenWaitMs);
    });

    /// <summary>A right click on the "..." button doesn't go through that button, and the menu has Exit in it.</summary>
    [Fact]
    public Task It_stores_when_another_menu_opens() => WpfApp.RunAsync(async () =>
    {
        using var app = await Harness.StartAsync();
        var (box, setting) = await StartAsync(app);
        box.Text = "40";

        Leave(box, new ContextMenu { PlacementTarget = new Button() });

        await setting.CommitCommand.ExecutionTask!;
        Assert.Equal(40, app.SettingsRepository.Stored.Typing.ChatOpenWaitMs);
    });

    /// <summary>With nothing to put back, Esc is free for whatever else it means.</summary>
    [Fact]
    public Task Esc_puts_back_what_is_stored() => WpfApp.RunAsync(async () =>
    {
        using var app = await Harness.StartAsync();
        var (box, setting) = await StartAsync(app);
        Assert.False(TestKeyboard.Down(box, Key.Escape));

        box.Text = "fast";
        _ = TestKeyboard.Down(box, Key.Enter);
        await setting.CommitCommand.ExecutionTask!;
        Assert.NotNull(setting.Problem);

        Assert.True(TestKeyboard.Down(box, Key.Escape));
        Assert.Equal("25", box.Text);
        Assert.Null(setting.Problem);
        Assert.Equal(0, app.SettingsRepository.SaveCount);
    });

    private static async Task<(SettingBox Box, TextSettingViewModel Setting)> StartAsync(Harness app)
    {
        var setting = app.Page.Typing.ChatOpenWait;
        var box = new SettingBox { DataContext = setting };
        await Layout.RunAsync(box);
        return (box, setting);
    }

    private static void Leave(SettingBox box, IInputElement? next) =>
        box.RaiseEvent(new KeyboardFocusChangedEventArgs(Keyboard.PrimaryDevice, 0, box, next) { RoutedEvent = Keyboard.LostKeyboardFocusEvent });
}
