using Microsoft.Extensions.Time.Testing;
using RocketLeagueQuickChat.Application.Activity;
using RocketLeagueQuickChat.Application.Configuration;
using RocketLeagueQuickChat.Application.Input;
using RocketLeagueQuickChat.Application.Tests.Fakes;
using RocketLeagueQuickChat.Application.Tests.TestSupport;
using RocketLeagueQuickChat.Domain.Chats;
using RocketLeagueQuickChat.Domain.Settings;

namespace RocketLeagueQuickChat.Application.Tests.Input;

public sealed class InputConfigurationSyncTests : IDisposable
{
    private static readonly TimeSpan Bound = TimeSpan.FromSeconds(10);

    private readonly ActiveConfiguration configuration = new();
    private readonly FakeHotkeySource hotkeys = new();
    private readonly FakeForegroundMonitor foreground = new();
    private readonly ActivityFeed activity = new(new FakeTimeProvider(), new ListLogger<ActivityFeed>());
    private readonly ListLogger<InputConfigurationSync> logger = new();
    private readonly QuickChat gg = TestChats.Chat("GG", TestChats.F13, sortOrder: 0);
    private readonly InputConfigurationSync sync;

    public InputConfigurationSyncTests() => sync = new InputConfigurationSync(configuration, hotkeys, foreground, activity, logger);

    public void Dispose()
    {
        sync.Dispose();
        configuration.Dispose();
    }

    [Fact]
    public async Task Start_pushes_bindings_arming_inputs_and_game_detection()
    {
        var detection = GameDetection.Create("Game.exe", "Game").Value;
        var settings = TestChats.Settings with { GameDetection = detection };
        await TestConfiguration.Publish(configuration, TestChats.Snapshot(settings, gg));

        sync.Start();

        Assert.Equal([new HotkeyBinding(gg.Id, TestChats.F13)], hotkeys.Bindings);
        Assert.Equal(ArmingInputs.From(settings), hotkeys.ArmingInputs);
        Assert.Equal([detection], foreground.GameDetections);
        Assert.Contains(1302, logger.EventIds);
        Assert.Contains(1303, logger.EventIds);
        Assert.Contains(1304, logger.EventIds);
    }

    [Fact]
    public async Task A_settings_change_pushes_new_arming_inputs()
    {
        await TestConfiguration.Publish(configuration, TestChats.Snapshot(gg));
        sync.Start();
        var off = TestChats.Settings with { IsEnabled = false };

        await TestConfiguration.Publish(configuration, TestChats.Snapshot(off, gg));

        Assert.Equal(new ArmingInputs(IsEnabled: false, DisclosureAccepted: true, OnlyWhenGameFocused: true), hotkeys.ArmingInputs);
        Assert.Single(hotkeys.BindingPushes);
        Assert.Single(foreground.GameDetections);
    }

    [Fact]
    public async Task A_chat_change_pushes_new_bindings()
    {
        await TestConfiguration.Publish(configuration, TestChats.Snapshot(gg));
        sync.Start();
        var nice = TestChats.Chat("Nice shot!", TestChats.F14, sortOrder: 1);

        await TestConfiguration.Publish(configuration, TestChats.Snapshot(gg, nice));

        Assert.Equal(2, hotkeys.BindingPushes.Count);
        Assert.Equal([new HotkeyBinding(gg.Id, TestChats.F13), new HotkeyBinding(nice.Id, TestChats.F14)], hotkeys.Bindings);
    }

    [Fact]
    public async Task Unchanged_bindings_are_not_pushed_again()
    {
        await TestConfiguration.Publish(configuration, TestChats.Snapshot(gg));
        sync.Start();
        var keyless = TestChats.Chat("No key", sortOrder: 1);

        // A new quick chat without a key, and a setting that doesn't touch arming or detection.
        await TestConfiguration.Publish(configuration, TestChats.Snapshot(TestChats.Settings with { Theme = Theme.Dark }, gg, keyless));

        Assert.Single(hotkeys.BindingPushes);
        Assert.Single(foreground.GameDetections);
        Assert.Equal([1302, 1303, 1304], logger.EventIds);
    }

    /// <summary>
    /// A publish's push holds the sync's lock while Start waits for it, and a newer snapshot is published and pushed
    /// before the lock comes free. Start then reads the snapshot under the lock, so it can't push the older one over it.
    /// </summary>
    [Fact]
    public async Task Start_never_pushes_an_older_snapshot_over_a_newer_one()
    {
        var older = TestChats.Snapshot(gg);
        var newer = TestChats.Snapshot(gg, TestChats.Chat("Nice shot!", TestChats.F14, sortOrder: 1));
        using var publisherHoldsLock = new ManualResetEventSlim();
        var starterWaiting = 0;
        var pushes = 0;
        Exception? starterFailure = null;
        ConfigurationUpdate? update = null;
        Task? publisher = null;
        var starter = new Thread(() =>
        {
            try
            {
                sync.Start();
            }
            catch (Exception exception) when (exception is not OutOfMemoryException)
            {
                starterFailure = exception;
            }
        });

        // 1. Start has subscribed to Changed. Another thread publishes the older snapshot, and its push takes the lock.
        hotkeys.RegistrationFailedSubscribed = () =>
        {
            publisher = Task.Run(async () =>
            {
                using var held = await configuration.BeginUpdateAsync(CancellationToken.None);
                update = held;
                held.Publish(older);
            });
            Assert.True(publisherHoldsLock.Wait(Bound));
            Volatile.Write(ref starterWaiting, 1);
        };

        // 2. Inside that push, once Start is blocked on the lock, the same update publishes the newer snapshot.
        hotkeys.BindingsSet = _ =>
        {
            if (Interlocked.Increment(ref pushes) != 1)
            {
                return;
            }

            publisherHoldsLock.Set();
            Assert.True(SpinWait.SpinUntil(
                () => Volatile.Read(ref starterWaiting) != 0 && (starter.ThreadState & ThreadState.WaitSleepJoin) != 0,
                Bound));
            update!.Publish(newer);
        };

        starter.Start();
        Assert.True(starter.Join(Bound));
        await publisher!.WaitAsync(Bound, TestContext.Current.CancellationToken);

        Assert.Null(starterFailure);
        Assert.Same(newer, configuration.Current);
        Assert.Equal(HotkeyPlan.BindingsFor(newer.Chats), hotkeys.Bindings);
    }

    [Fact]
    public async Task A_registration_failure_records_one_activity_entry()
    {
        await TestConfiguration.Publish(configuration, TestChats.Snapshot(gg));
        sync.Start();

        hotkeys.Fail(new RegistrationFailure(new HotkeyBinding(gg.Id, TestChats.F13), 1409));

        var entry = Assert.Single(activity.Entries);
        Assert.Equal(ActivityKind.Warning, entry.Kind);
        Assert.Equal("Another app is using F13, so \"GG\" can't be triggered", entry.Text);
        var logged = Assert.Single(logger.Entries, e => e.EventId.Id == 1301);
        Assert.DoesNotContain("GG", logged.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_same_failure_is_not_recorded_twice()
    {
        await TestConfiguration.Publish(configuration, TestChats.Snapshot(gg));
        sync.Start();
        var failure = new RegistrationFailure(new HotkeyBinding(gg.Id, TestChats.F13), 1409);

        hotkeys.Fail(failure);
        hotkeys.Fail(failure);
        await TestConfiguration.Publish(configuration, TestChats.Snapshot(TestChats.Settings with { Theme = Theme.Light }, gg));
        hotkeys.Fail(failure);

        Assert.Single(activity.Entries);
    }

    [Fact]
    public async Task A_failure_is_recorded_again_after_bindings_change()
    {
        await TestConfiguration.Publish(configuration, TestChats.Snapshot(gg));
        sync.Start();
        var failure = new RegistrationFailure(new HotkeyBinding(gg.Id, TestChats.F13), 1409);
        hotkeys.Fail(failure);

        await TestConfiguration.Publish(configuration, TestChats.Snapshot(gg, TestChats.Chat("Nice shot!", TestChats.F14, sortOrder: 1)));
        hotkeys.Fail(failure);

        Assert.Equal(2, activity.Entries.Count);
    }

    [Fact]
    public async Task Disposing_stops_pushing()
    {
        await TestConfiguration.Publish(configuration, TestChats.Snapshot(gg));
        sync.Start();

        sync.Dispose();
        await TestConfiguration.Publish(configuration, TestChats.Snapshot(TestChats.Settings with { IsEnabled = false }));
        hotkeys.Fail(new RegistrationFailure(new HotkeyBinding(gg.Id, TestChats.F13), 1409));

        Assert.Single(hotkeys.BindingPushes);
        Assert.Equal(ArmingInputs.From(TestChats.Settings), hotkeys.ArmingInputs);
        Assert.Empty(activity.Entries);
    }

    [Fact]
    public async Task Disposing_twice_is_harmless()
    {
        await TestConfiguration.Publish(configuration, TestChats.Snapshot(gg));
        sync.Start();

        sync.Dispose();
        sync.Dispose();

        Assert.Throws<ObjectDisposedException>(sync.Start);
    }
}
