using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;
using RocketLeagueQuickChat.Application.Configuration;
using RocketLeagueQuickChat.Application.Engine;
using RocketLeagueQuickChat.Application.Tests.Fakes;
using RocketLeagueQuickChat.Application.Tests.TestSupport;
using RocketLeagueQuickChat.Application.Updates;
using RocketLeagueQuickChat.Domain.Chats;

namespace RocketLeagueQuickChat.Application.Tests.Updates;

/// <summary>Automatic checks run inside <see cref="FakeTimeProvider.Advance"/>, so each test steps the clock itself.</summary>
public sealed class UpdateCoordinatorTests : IDisposable
{
    private static readonly TimeSpan Bound = TimeSpan.FromSeconds(10);
    private static readonly TypingRun Run = new(Guid.NewGuid(), "GG", Channel.All);

    private readonly FakeUpdateService updates = new();
    private readonly ActiveConfiguration configuration = new();
    private readonly FakeTypingStatus typing = new();
    private readonly FakeTimeProvider time = new();
    private readonly ListLogger<UpdateCoordinator> logger = new();
    private UpdateCoordinator? coordinator;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    /// <summary>Made on first use, so a test can set up the update service first.</summary>
    private UpdateCoordinator Coordinator => coordinator ??= new UpdateCoordinator(updates, configuration, typing, time, logger);

    public void Dispose()
    {
        coordinator?.Dispose();
        configuration.Dispose();
    }

    // Automatic checks

    [Fact]
    public void No_check_runs_before_30_seconds()
    {
        Coordinator.Start();

        time.Advance(UpdateCoordinator.FirstCheckDelay - TimeSpan.FromMilliseconds(1));

        Assert.Equal(0, updates.CheckCount);
        Assert.Equal(UpdateStatus.Idle, Coordinator.State.Status);
    }

    [Fact]
    public void The_first_automatic_check_runs_30_seconds_after_start()
    {
        Coordinator.Start();

        time.Advance(TimeSpan.FromSeconds(30));

        Assert.Equal(1, updates.CheckCount);
        Assert.Equal(UpdateStatus.UpToDate, Coordinator.State.Status);
        Assert.Contains(logger.Entries, e => e.EventId.Id == 2402 && e.Message == "Checking for updates (manual: False)");
        Assert.Contains(logger.Entries, e => e.EventId.Id == 2403 && e.Message == "Up to date at 1.0.0");
    }

    [Fact]
    public void Automatic_checks_repeat_every_24_hours()
    {
        Coordinator.Start();
        time.Advance(UpdateCoordinator.FirstCheckDelay);

        time.Advance(UpdateCoordinator.CheckInterval - TimeSpan.FromMilliseconds(1));
        Assert.Equal(1, updates.CheckCount);

        time.Advance(TimeSpan.FromMilliseconds(1));
        Assert.Equal(2, updates.CheckCount);

        time.Advance(UpdateCoordinator.CheckInterval);
        Assert.Equal(3, updates.CheckCount);
    }

    [Fact]
    public async Task Automatic_checks_skip_when_check_automatically_is_off()
    {
        await TestConfiguration.Publish(configuration, TestChats.Snapshot(TestChats.Settings with { CheckForUpdates = false }));
        Coordinator.Start();

        time.Advance(UpdateCoordinator.FirstCheckDelay);

        Assert.Equal(0, updates.CheckCount);
        var skipped = Assert.Single(logger.Entries, e => e.EventId.Id == 2409);
        Assert.Equal("Skipped the automatic update check: turned off", skipped.Message);
    }

    [Fact]
    public void An_automatic_check_failure_is_only_logged()
    {
        updates.Throws(new IOException("The network went away."));
        Coordinator.Start();
        List<UpdateStatus> seen = [];
        Coordinator.StateChanged += (_, state) => seen.Add(state.Status);

        time.Advance(UpdateCoordinator.FirstCheckDelay);

        Assert.Equal(1, updates.CheckCount);
        Assert.Equal(UpdateStatus.Idle, Coordinator.State.Status);
        Assert.Equal([UpdateStatus.Checking, UpdateStatus.Idle], seen);
        var warning = Assert.Single(logger.Entries, e => e.Level == LogLevel.Warning);
        Assert.Equal(2405, warning.EventId.Id);
        Assert.IsType<IOException>(warning.Exception);
    }

    [Fact]
    public void A_ready_update_stops_further_automatic_checks()
    {
        updates.Returns("2.0.0");
        Coordinator.Start();
        time.Advance(UpdateCoordinator.FirstCheckDelay);
        Assert.Equal(new UpdateState(UpdateStatus.Ready, "1.0.0", "2.0.0", true), Coordinator.State);

        time.Advance(UpdateCoordinator.CheckInterval);

        Assert.Equal(1, updates.CheckCount);
        var skipped = Assert.Single(logger.Entries, e => e.EventId.Id == 2409);
        Assert.Equal("Skipped the automatic update check: update ready", skipped.Message);
    }

    // Manual checks

    [Fact]
    public async Task A_manual_check_reports_up_to_date()
    {
        List<UpdateStatus> seen = [];
        Coordinator.StateChanged += (_, state) => seen.Add(state.Status);

        var state = await Coordinator.CheckNowAsync(Token);

        Assert.Equal(new UpdateState(UpdateStatus.UpToDate, "1.0.0", null, false), state);
        Assert.Equal(state, Coordinator.State);
        Assert.Equal([UpdateStatus.Checking, UpdateStatus.UpToDate], seen);
        Assert.Equal(1, updates.CheckCount);
    }

    [Fact]
    public async Task A_manual_check_failure_throws_a_message_the_player_can_act_on()
    {
        var failure = new IOException("The network went away.");
        updates.Throws(failure);

        var exception = await Assert.ThrowsAsync<UserFacingException>(() => Coordinator.CheckNowAsync(Token));

        Assert.Equal(UpdateCoordinator.CheckFailedMessage, exception.Message);
        Assert.Same(failure, exception.InnerException);
        Assert.Equal(UpdateStatus.Idle, Coordinator.State.Status);
        var warning = Assert.Single(logger.Entries, e => e.EventId.Id == 2405);
        Assert.Equal("Checking for updates failed (manual: True)", warning.Message);
    }

    [Fact]
    public async Task Cancelling_a_manual_check_passes_the_cancellation_through()
    {
        var hold = new TaskCompletionSource();
        updates.Hold = hold;
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(Token);
        var manual = Coordinator.CheckNowAsync(cancellation.Token);
        Assert.False(manual.IsCompleted);

        await cancellation.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => manual.WaitAsync(Bound, Token));
        Assert.DoesNotContain(2405, logger.EventIds);

        // The check itself goes on, and its result arrives as usual.
        hold.SetResult();
        var state = await Coordinator.CheckNowAsync(Token).WaitAsync(Bound, Token);
        Assert.Equal(UpdateStatus.UpToDate, state.Status);
    }

    [Fact]
    public async Task Disposing_during_a_manual_check_passes_the_cancellation_through()
    {
        updates.Hold = new TaskCompletionSource();
        var manual = Coordinator.CheckNowAsync(Token);
        Assert.False(manual.IsCompleted);

        Coordinator.Dispose();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => manual.WaitAsync(Bound, Token));
        Assert.DoesNotContain(2405, logger.EventIds);
    }

    [Fact]
    public async Task A_timeout_in_the_update_service_is_a_failed_check()
    {
        var timeout = new TaskCanceledException("The request timed out.");
        updates.Throws(timeout);

        var exception = await Assert.ThrowsAsync<UserFacingException>(() => Coordinator.CheckNowAsync(Token));

        Assert.Equal(UpdateCoordinator.CheckFailedMessage, exception.Message);
        Assert.Same(timeout, exception.InnerException);
        Assert.Equal(UpdateStatus.Idle, Coordinator.State.Status);
        Assert.Single(logger.Entries, e => e.EventId.Id == 2405);
    }

    [Fact]
    public async Task A_manual_check_during_an_automatic_one_joins_it()
    {
        var hold = new TaskCompletionSource();
        updates.Hold = hold;
        updates.Returns("2.0.0");
        Coordinator.Start();
        time.Advance(UpdateCoordinator.FirstCheckDelay);
        Assert.Equal(UpdateStatus.Checking, Coordinator.State.Status);

        var manual = Coordinator.CheckNowAsync(Token);
        Assert.False(manual.IsCompleted);

        hold.SetResult();
        var state = await manual.WaitAsync(Bound, Token);

        Assert.Equal(1, updates.CheckCount);
        Assert.Equal(UpdateStatus.Ready, state.Status);
        Assert.Equal("2.0.0", state.ReadyVersion);
    }

    [Fact]
    public async Task A_manual_check_called_from_the_UI_thread_runs_the_update_service_on_the_thread_pool()
    {
        var coordinator = Coordinator;

        // Nothing here waits, so without a move to the thread pool the check would run on the calling thread.
        await CallerThread.Start(() => coordinator.CheckNowAsync(Token)).WaitAsync(Bound, Token);

        Assert.Equal(1, updates.CheckCount);
        Assert.Equal(0, updates.ChecksOffThreadPool);
        Assert.Equal(UpdateStatus.UpToDate, coordinator.State.Status);
    }

    [Fact]
    public async Task A_build_without_updates_never_checks_and_says_so()
    {
        updates.IsSupported = false;
        Coordinator.Start();

        time.Advance(UpdateCoordinator.FirstCheckDelay + UpdateCoordinator.CheckInterval);
        var state = await Coordinator.CheckNowAsync(Token);

        Assert.Equal(0, updates.CheckCount);
        Assert.Equal(new UpdateState(UpdateStatus.Unsupported, "1.0.0", null, false), state);
        Assert.Contains(2401, logger.EventIds);
    }

    // Restart, exit and lifecycle

    [Fact]
    public void An_update_from_a_previous_run_is_ready_at_start()
    {
        updates.ReadyVersion = "1.1.0";

        Assert.Equal(new UpdateState(UpdateStatus.Ready, "1.0.0", "1.1.0", true), Coordinator.State);
    }

    [Fact]
    public void Restart_to_update_is_unavailable_while_typing()
    {
        updates.ReadyVersion = "1.1.0";
        typing.Begin(Run);

        Assert.False(Coordinator.State.CanRestartToUpdate);
        var exception = Assert.Throws<UserFacingException>(Coordinator.RequestRestartToUpdate);
        Assert.Equal(UpdateCoordinator.StillTypingMessage, exception.Message);

        Coordinator.OnExiting();
        Assert.False(updates.AppliedAndRestarted);
        Assert.True(updates.AppliedOnExit);
    }

    [Fact]
    public void Restart_to_update_becomes_available_when_typing_ends()
    {
        updates.ReadyVersion = "1.1.0";
        Coordinator.Start();
        List<bool> canRestart = [];
        Coordinator.StateChanged += (_, state) => canRestart.Add(state.CanRestartToUpdate);

        typing.Begin(Run);
        typing.End();

        Assert.Equal([false, true], canRestart);
        Coordinator.RequestRestartToUpdate();
    }

    [Fact]
    public void Following_typing_never_calls_into_the_update_service()
    {
        updates.ReadyVersion = "1.1.0";
        Coordinator.Start();
        var reads = updates.PropertyReads;
        List<UpdateState> seen = [];
        Coordinator.StateChanged += (_, state) => seen.Add(state);

        // Typing's Changed fires on the input thread for every press, before the run reaches the typing thread.
        typing.Begin(Run);
        typing.End();
        _ = Coordinator.State;

        Assert.Equal(reads, updates.PropertyReads);
        Assert.Equal(
            [new UpdateState(UpdateStatus.Ready, "1.0.0", "1.1.0", false), new UpdateState(UpdateStatus.Ready, "1.0.0", "1.1.0", true)],
            seen);
    }

    [Fact]
    public void A_throwing_state_handler_does_not_break_the_typing_status_event()
    {
        Coordinator.Start();
        Coordinator.StateChanged += (_, _) => throw new InvalidOperationException("A subscriber's bug.");
        var later = 0;
        typing.Changed += (_, _) => later++;

        typing.Begin(Run);

        Assert.Equal(1, later);
        var logged = Assert.Single(logger.Entries, e => e.EventId.Id == 2410);
        Assert.IsType<InvalidOperationException>(logged.Exception);
    }

    [Fact]
    public void Exiting_after_a_restart_request_applies_and_restarts()
    {
        updates.ReadyVersion = "1.1.0";
        Coordinator.RequestRestartToUpdate();

        Coordinator.OnExiting();

        Assert.True(updates.AppliedAndRestarted);
        Assert.False(updates.AppliedOnExit);
        Assert.Contains(logger.Entries, e => e.EventId.Id == 2406 && e.Message == "Restarting to install 1.1.0");
    }

    [Fact]
    public void Exiting_with_an_update_ready_applies_it_after_exit_without_restarting()
    {
        updates.Returns("2.0.0");
        Coordinator.Start();
        time.Advance(UpdateCoordinator.FirstCheckDelay);
        Coordinator.Dispose();

        Coordinator.OnExiting();

        Assert.True(updates.AppliedOnExit);
        Assert.False(updates.AppliedAndRestarted);
        Assert.Contains(logger.Entries, e => e.EventId.Id == 2407 && e.Message == "Installing 2.0.0 after exit");
    }

    [Fact]
    public void Exiting_without_an_update_does_nothing()
    {
        Assert.Throws<InvalidOperationException>(Coordinator.RequestRestartToUpdate);

        Coordinator.OnExiting();

        Assert.False(updates.AppliedOnExit);
        Assert.False(updates.AppliedAndRestarted);
    }

    [Fact]
    public void Disposing_stops_the_timer()
    {
        Coordinator.Start();

        Coordinator.Dispose();
        time.Advance(UpdateCoordinator.FirstCheckDelay + UpdateCoordinator.CheckInterval);

        Assert.Equal(0, updates.CheckCount);
    }

    [Fact]
    public void Disposing_twice_is_harmless()
    {
        Coordinator.Start();
        var raised = 0;
        Coordinator.StateChanged += (_, _) => raised++;

        Coordinator.Dispose();
        Coordinator.Dispose();
        typing.Begin(Run);

        Assert.Equal(0, raised);
        Assert.Throws<ObjectDisposedException>(Coordinator.Start);
    }
}
