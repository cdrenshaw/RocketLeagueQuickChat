using RocketLeagueQuickChat.Application.Configuration;
using RocketLeagueQuickChat.Application.Settings;
using RocketLeagueQuickChat.Application.Tests.Fakes;
using RocketLeagueQuickChat.Application.Tests.TestSupport;
using RocketLeagueQuickChat.Domain.Chats;
using RocketLeagueQuickChat.Domain.Common;
using RocketLeagueQuickChat.Domain.Keys;
using RocketLeagueQuickChat.Domain.Settings;
using RocketLeagueQuickChat.Domain.Typing;

namespace RocketLeagueQuickChat.Application.Tests.Settings;

public sealed class SettingsServiceTests : IDisposable
{
    private readonly FakeSettingsRepository settings = new() { Stored = TestChats.Settings };
    private readonly ActiveConfiguration configuration = new();
    private readonly ListLogger<SettingsService> logger = new();
    private readonly SettingsService service;

    public SettingsServiceTests() => service = new SettingsService(settings, configuration, logger);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private AppSettings Current => configuration.Current.Settings;

    public void Dispose() => configuration.Dispose();

    [Fact]
    public async Task Turning_quick_chats_off_persists_and_publishes()
    {
        await Use(TestChats.Snapshot());
        var raised = 0;
        configuration.Changed += (_, _) => raised++;

        var changed = await service.SetEnabledAsync(false, Token);

        Assert.False(changed.IsEnabled);
        Assert.Same(changed, Current);
        Assert.Same(changed, settings.Stored);
        Assert.Equal(1, settings.SaveCount);
        Assert.Equal(1, raised);
        var logged = Assert.Single(logger.Entries);
        Assert.Equal("Changed setting IsEnabled", logged.Message);
    }

    [Fact]
    public async Task An_unchanged_setting_writes_nothing()
    {
        var before = await Use(TestChats.Snapshot());
        var raised = 0;
        configuration.Changed += (_, _) => raised++;

        var unchanged = await service.SetEnabledAsync(true, Token);
        _ = await service.SetChatOpenWaitAsync(TypingSettings.Default.ChatOpenWaitMs, Token);
        _ = await service.ResetGameDetectionAsync(Token);

        Assert.Same(before.Settings, unchanged);
        Assert.Same(before, configuration.Current);
        Assert.Equal(0, settings.SaveCount);
        Assert.Equal(0, raised);
        Assert.Empty(logger.Entries);
    }

    [Fact]
    public async Task Chat_keys_are_checked_by_the_domain()
    {
        var before = await Use(TestChats.Snapshot());

        var exception = await Assert.ThrowsAsync<UserFacingException>(
            () => service.SetChannelKeyAsync(Channel.Team, VirtualKeys.T, Token));

        Assert.Equal([new Problem(ChannelKeyBindings.TeamField, "All chat uses T. Give it a different key first.")], exception.Problems);
        Assert.Same(before, configuration.Current);
        Assert.Equal(0, settings.SaveCount);

        var changed = await service.SetChannelKeyAsync(Channel.Party, VirtualKeys.U, Token);

        Assert.Equal(VirtualKeys.U, changed.ChannelKeys.Party);
        Assert.Same(changed, Current);
    }

    [Fact]
    public async Task A_chat_key_a_quick_chat_uses_as_its_trigger_is_refused_naming_the_chat()
    {
        var before = await Use(TestChats.Snapshot(TestChats.Chat("GG", TestChats.F13)));

        var exception = await Assert.ThrowsAsync<UserFacingException>(
            () => service.SetChannelKeyAsync(Channel.Party, VirtualKeys.F13, Token));

        Assert.Equal(
            [new Problem(ChannelKeyBindings.PartyField, "The quick chat \"GG\" uses F13. Give it a different key first.")],
            exception.Problems);
        Assert.Same(before, configuration.Current);
        Assert.Equal(0, settings.SaveCount);
    }

    [Fact]
    public async Task Typing_waits_outside_0_to_1000_ms_are_refused_on_their_field()
    {
        var before = await Use(TestChats.Snapshot());

        var tooShort = await Assert.ThrowsAsync<UserFacingException>(() => service.SetChatOpenWaitAsync(-1, Token));
        var tooLong = await Assert.ThrowsAsync<UserFacingException>(() => service.SetBatchPauseAsync(1001, Token));

        Assert.Equal(TypingSettings.ChatOpenWaitField, Assert.Single(tooShort.Problems).Field);
        Assert.Equal(TypingSettings.BatchPauseField, Assert.Single(tooLong.Problems).Field);
        Assert.Same(before, configuration.Current);
        Assert.Equal(0, settings.SaveCount);
    }

    /// <summary>Neither knows about the other, so neither may put the other back.</summary>
    [Fact]
    public async Task Changes_made_at_the_same_time_all_stay()
    {
        await Use(TestChats.Snapshot());

        await Task.WhenAll(
            service.SetChatOpenWaitAsync(40, Token),
            service.SetBatchPauseAsync(0, Token),
            service.SetFastTypingAsync(false, Token),
            service.SetChannelKeyAsync(Channel.Party, VirtualKeys.U, Token),
            service.SetChannelKeyAsync(Channel.All, VirtualKeys.F13, Token),
            service.SetGameProcessNameAsync("Game.exe", Token),
            service.SetGameTitlePrefixAsync("Game", Token));

        Assert.Equal(TypingSettings.Create(40, 0, pressesOnly: false).Value, Current.Typing);
        Assert.Equal(ChannelKeyBindings.Create(VirtualKeys.F13, VirtualKeys.Y, VirtualKeys.U).Value, Current.ChannelKeys);
        Assert.Equal(GameDetection.Create("Game.exe", "Game").Value, Current.GameDetection);
        Assert.Same(settings.Stored, Current);
    }

    [Fact]
    public async Task Resetting_typing_restores_the_defaults()
    {
        var custom = TypingSettings.Create(100, 50, pressesOnly: false).Value;
        await Use(TestChats.Snapshot(TestChats.Settings with { Typing = custom }));

        var changed = await service.ResetTypingAsync(Token);

        Assert.Same(TypingSettings.Default, changed.Typing);
        Assert.Same(TypingSettings.Default, settings.Stored.Typing);
    }

    /// <summary>One at a time, each as the last one: a setter that puts the others back to their defaults shows only then.</summary>
    [Fact]
    public async Task Each_typing_setting_leaves_the_others_as_they_were()
    {
        await Use(TestChats.Snapshot());
        _ = await service.SetChatOpenWaitAsync(40, Token);
        _ = await service.SetBatchPauseAsync(15, Token);
        _ = await service.SetFastTypingAsync(false, Token);

        var last = await service.SetChatOpenWaitAsync(41, Token);
        Assert.Equal((41, 15, false), (last.Typing.ChatOpenWaitMs, last.Typing.BatchPauseMs, last.Typing.PressesOnly));
        last = await service.SetBatchPauseAsync(16, Token);
        Assert.Equal((41, 16, false), (last.Typing.ChatOpenWaitMs, last.Typing.BatchPauseMs, last.Typing.PressesOnly));
        last = await service.SetFastTypingAsync(true, Token);
        Assert.Equal((41, 16, true), (last.Typing.ChatOpenWaitMs, last.Typing.BatchPauseMs, last.Typing.PressesOnly));
    }

    [Fact]
    public async Task Game_detection_is_trimmed_and_checked()
    {
        await Use(TestChats.Snapshot());

        _ = await service.SetGameProcessNameAsync("  Game.exe  ", Token);
        var changed = await service.SetGameTitlePrefixAsync("  Game  ", Token);

        Assert.Equal(("Game.exe", "Game"), (changed.GameDetection.ProcessName, changed.GameDetection.TitlePrefix));

        var name = await Assert.ThrowsAsync<UserFacingException>(() => service.SetGameProcessNameAsync("Game", Token));
        var title = await Assert.ThrowsAsync<UserFacingException>(() => service.SetGameTitlePrefixAsync("a\tb", Token));

        Assert.Equal(GameDetection.ProcessNameField, Assert.Single(name.Problems).Field);
        Assert.Equal(GameDetection.TitlePrefixField, Assert.Single(title.Problems).Field);
        Assert.Same(changed, Current);
    }

    [Fact]
    public async Task A_window_the_player_points_at_becomes_the_game()
    {
        await Use(TestChats.Snapshot());

        var changed = await service.UseAsGameAsync("Game.exe", "Untitled - Game", Token);

        Assert.Equal(GameDetection.Create("Game.exe", "").Value, changed.GameDetection);
        Assert.Same(changed, Current);
        _ = await Assert.ThrowsAsync<UserFacingException>(() => service.UseAsGameAsync("", "Game", Token));
    }

    [Fact]
    public async Task Resetting_game_detection_restores_the_defaults()
    {
        var custom = GameDetection.Create("Game.exe", "Game").Value;
        await Use(TestChats.Snapshot(TestChats.Settings with { GameDetection = custom }));

        var changed = await service.ResetGameDetectionAsync(Token);

        Assert.Same(GameDetection.Default, changed.GameDetection);
        Assert.Equal("Changed setting GameDetection", Assert.Single(logger.Entries).Message);
    }

    [Fact]
    public async Task Accepting_the_disclosure_stores_the_current_version()
    {
        await Use(new ConfigurationSnapshot(AppSettings.Default, QuickChatSet.Empty));

        var changed = await service.AcceptDisclosureAsync(Token);

        Assert.Equal(Disclosure.CurrentVersion, changed.DisclosureAcceptedVersion);
        Assert.True(changed.IsDisclosureAccepted);
        Assert.True(Current.IsDisclosureAccepted);
        Assert.Equal(Disclosure.CurrentVersion, settings.Stored.DisclosureAcceptedVersion);
    }

    [Fact]
    public async Task A_failed_save_leaves_the_snapshot_unchanged()
    {
        var before = await Use(TestChats.Snapshot());
        settings.FailNext(new UserFacingException("Your disk is full."));

        await Assert.ThrowsAsync<UserFacingException>(() => service.SetThemeAsync(Theme.Dark, Token));

        Assert.Same(before, configuration.Current);
        Assert.Empty(logger.Entries);

        // The gate was released: the next change goes through.
        var changed = await service.SetThemeAsync(Theme.Dark, Token);
        Assert.Equal(Theme.Dark, changed.Theme);
    }

    [Fact]
    public async Task A_change_called_from_the_UI_thread_reaches_the_repository_on_the_thread_pool()
    {
        await Use(TestChats.Snapshot());

        // The gate is free, so without a move to the thread pool the repository would run on the calling thread.
        await CallerThread.Start(() => service.SetThemeAsync(Theme.Dark, Token)).WaitAsync(TimeSpan.FromSeconds(10), Token);

        Assert.Equal(1, settings.SaveCount);
        Assert.Equal(0, settings.CallsOffThreadPool);
    }

    private async Task<ConfigurationSnapshot> Use(ConfigurationSnapshot snapshot)
    {
        await TestConfiguration.Publish(configuration, snapshot);
        return snapshot;
    }
}
