using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;
using RocketLeagueQuickChat.Application.Configuration;
using RocketLeagueQuickChat.Application.Engine;
using RocketLeagueQuickChat.Application.Tests.Fakes;
using RocketLeagueQuickChat.Application.Tests.TestSupport;
using RocketLeagueQuickChat.Application.Updates;
using RocketLeagueQuickChat.Domain.Chats;

namespace RocketLeagueQuickChat.Application.Tests.Updates;

/// <summary>The automatic check runs inside <see cref="FakeTimeProvider.Advance"/>, so each test steps the clock itself.</summary>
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

    // The automatic check

    [Fact]
    public void No_check_runs_before_30_seconds()
    {
        Coordinator.Start();

        time.Advance(UpdateCoordinator.CheckDelay - TimeSpan.FromMilliseconds(1));

        Assert.Equal(0, updates.CheckCount);
        Assert.Equal(UpdateStatus.Idle, Coordinator.State.Status);
    }

    [Fact]
    public void The_automatic_check_runs_30_seconds_after_start()
    {
        Coordinator.Start();

        time.Advance(TimeSpan.FromSeconds(30));

        Assert.Equal(1, updates.CheckCount);
        Assert.Equal(UpdateStatus.UpToDate, Coordinator.State.Status);
        Assert.Contains(logger.Entries, e => e.EventId.Id == 2402 && e.Message == "Checking for updates (manual: False)");
        Assert.Contains(2403, logger.EventIds);
    }

    [Fact]
    public void It_checks_only_once_however_long_the_app_runs()
    {
        Coordinator.Start();

        time.Advance(UpdateCoordinator.CheckDelay);
        time.Advance(TimeSpan.FromDays(30));

        Assert.Equal(1, updates.CheckCount);
    }

    [Fact]
    public async Task It_checks_nothing_by_itself_when_check_automatically_is_off()
    {
        await TestConfiguration.Publish(configuration, TestChats.Snapshot(TestChats.Settings with { CheckForUpdates = false }));
        Coordinator.Start();

        time.Advance(UpdateCoordinator.CheckDelay);

        Assert.Equal(0, updates.CheckCount);
        Assert.Contains(2408, logger.EventIds);

        // Asking still works.
        _ = await Coordinator.CheckNowAsync(Token);
        Assert.Equal(1, updates.CheckCount);
    }

    [Fact]
    public void An_automatic_check_failure_is_only_logged()
    {
        updates.Throws(new IOException("The network went away."));
        Coordinator.Start();
        List<UpdateStatus> seen = [];
        Coordinator.StateChanged += (_, state) => seen.Add(state.Status);

        time.Advance(UpdateCoordinator.CheckDelay);

        Assert.Equal(1, updates.CheckCount);
        Assert.Equal(UpdateStatus.Failed, Coordinator.State.Status);
        Assert.Equal([UpdateStatus.Checking, UpdateStatus.Failed], seen);
        var warning = Assert.Single(logger.Entries, e => e.Level == LogLevel.Warning);
        Assert.Equal(2405, warning.EventId.Id);
        Assert.IsType<IOException>(warning.Exception);
    }

    [Fact]
    public void A_newer_version_replaces_the_one_an_earlier_run_downloaded()
    {
        updates.ReadyVersion = "1.1.0";
        updates.Returns("2.0.0");
        Coordinator.Start();

        time.Advance(UpdateCoordinator.CheckDelay);

        Assert.Equal(new UpdateState(UpdateStatus.Ready, "2.0.0"), Coordinator.State);
    }

    [Fact]
    public void An_update_from_an_earlier_run_stays_ready_when_the_check_fails()
    {
        updates.ReadyVersion = "1.1.0";
        updates.Throws(new IOException("The network went away."));
        Coordinator.Start();

        time.Advance(UpdateCoordinator.CheckDelay);

        Assert.Equal(new UpdateState(UpdateStatus.Ready, "1.1.0"), Coordinator.State);
    }

    /// <summary>A failed download takes the waiting update with it.</summary>
    [Fact]
    public void An_update_that_a_failed_check_took_away_isnt_offered_any_more()
    {
        updates.ReadyVersion = "1.1.0";
        Coordinator.Start();
        updates.Throws(new IOException("The network went away."));
        updates.ReadyVersion = null;

        time.Advance(UpdateCoordinator.CheckDelay);

        Assert.Equal(new UpdateState(UpdateStatus.Failed, null), Coordinator.State);
        Assert.Throws<InvalidOperationException>(Coordinator.RequestRestartToUpdate);
    }

    // Manual checks

    [Fact]
    public async Task A_manual_check_reports_up_to_date()
    {
        List<UpdateStatus> seen = [];
        Coordinator.StateChanged += (_, state) => seen.Add(state.Status);

        var state = await Coordinator.CheckNowAsync(Token);

        Assert.Equal(new UpdateState(UpdateStatus.UpToDate, null), state);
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
        Assert.Equal(UpdateStatus.Failed, Coordinator.State.Status);
        var warning = Assert.Single(logger.Entries, e => e.EventId.Id == 2405);
        Assert.Equal("Checking for updates failed (manual: True)", warning.Message);
    }

    /// <summary>The failed one may have found a newer version and lost the connection while it downloaded.</summary>
    [Fact]
    public async Task An_earlier_result_doesnt_outlive_a_failed_check()
    {
        _ = await Coordinator.CheckNowAsync(Token);
        Assert.Equal(UpdateStatus.UpToDate, Coordinator.State.Status);
        updates.Throws(new IOException("The network went away."));

        _ = await Assert.ThrowsAsync<UserFacingException>(() => Coordinator.CheckNowAsync(Token));

        Assert.Equal(UpdateStatus.Failed, Coordinator.State.Status);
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
        Assert.Equal(UpdateStatus.Failed, Coordinator.State.Status);
        Assert.Single(logger.Entries, e => e.EventId.Id == 2405);
    }

    [Fact]
    public async Task A_manual_check_during_an_automatic_one_joins_it()
    {
        var hold = new TaskCompletionSource();
        updates.Hold = hold;
        updates.Returns("2.0.0");
        Coordinator.Start();
        time.Advance(UpdateCoordinator.CheckDelay);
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
        updates.ReadyVersion = "2.0.0";
        Coordinator.Start();

        time.Advance(UpdateCoordinator.CheckDelay);
        var state = await Coordinator.CheckNowAsync(Token);

        Assert.True(Coordinator.OnExiting());
        Assert.Equal(0, updates.CheckCount);
        Assert.Equal(new UpdateState(UpdateStatus.Unsupported, null), state);
        Assert.False(Coordinator.TryInstallAtStart(inTray: false));
        Assert.Empty(updates.Installs);
        Assert.Contains(2401, logger.EventIds);
    }

    // Installing

    [Fact]
    public void An_update_from_an_earlier_run_is_ready_at_start()
    {
        updates.ReadyVersion = "1.1.0";

        Assert.Equal(new UpdateState(UpdateStatus.Ready, "1.1.0"), Coordinator.State);
    }

    [Theory]
    [InlineData(true, UpdateRestart.InTray)]
    [InlineData(false, UpdateRestart.WithWindow)]
    public void An_update_from_an_earlier_run_is_installed_at_startup_and_the_app_comes_back_as_it_was_started(
        bool inTray,
        UpdateRestart expected)
    {
        updates.ReadyVersion = "1.1.0";

        Assert.True(Coordinator.TryInstallAtStart(inTray));

        Assert.Equal([expected], updates.Installs);
    }

    [Fact]
    public void Startup_goes_on_when_no_update_is_waiting()
    {
        Assert.False(Coordinator.TryInstallAtStart(inTray: false));

        Assert.Empty(updates.Installs);
    }

    [Fact]
    public void Startup_goes_on_when_the_updater_cant_start()
    {
        updates.ReadyVersion = "1.1.0";
        updates.InstallFailure = new IOException("Update.exe is gone.");

        Assert.False(Coordinator.TryInstallAtStart(inTray: false));

        Assert.Equal(new UpdateState(UpdateStatus.Ready, "1.1.0"), Coordinator.State);
        Assert.Contains(2407, logger.EventIds);
    }

    [Fact]
    public void Restarting_to_update_waits_while_a_quick_chat_is_being_typed()
    {
        updates.ReadyVersion = "1.1.0";
        typing.Begin(Run);

        var exception = Assert.Throws<UserFacingException>(Coordinator.RequestRestartToUpdate);

        Assert.Equal(UpdateCoordinator.StillTypingMessage, exception.Message);

        // Exiting anyway doesn't bring the app back.
        Assert.True(Coordinator.OnExiting());
        Assert.Empty(updates.Installs);
    }

    [Fact]
    public async Task Restarting_to_update_waits_while_a_check_runs()
    {
        var hold = new TaskCompletionSource();
        updates.Hold = hold;
        updates.ReadyVersion = "1.1.0";
        updates.Returns("2.0.0");
        var check = Coordinator.CheckNowAsync(Token);

        var exception = Assert.Throws<UserFacingException>(Coordinator.RequestRestartToUpdate);

        Assert.Equal(UpdateCoordinator.StillCheckingMessage, exception.Message);
        hold.SetResult();
        _ = await check.WaitAsync(Bound, Token);
        Coordinator.RequestRestartToUpdate();
    }

    [Fact]
    public void Exiting_after_a_restart_request_installs_and_comes_back_with_the_window()
    {
        updates.ReadyVersion = "1.1.0";
        Coordinator.RequestRestartToUpdate();

        Assert.True(Coordinator.OnExiting());

        Assert.Equal([UpdateRestart.WithWindow], updates.Installs);
        Assert.Contains(logger.Entries, e => e.EventId.Id == 2406 && e.Message == "Installing 1.1.0 once the app has ended (restart: WithWindow)");
    }

    /// <summary>The check would put the status back to Checking, and the app would close without coming back.</summary>
    [Fact]
    public void No_check_starts_once_the_app_is_on_its_way_out_to_update()
    {
        updates.ReadyVersion = "1.1.0";
        updates.Hold = new TaskCompletionSource();
        Coordinator.Start();
        Coordinator.RequestRestartToUpdate();

        time.Advance(UpdateCoordinator.CheckDelay);
        _ = Coordinator.OnExiting();

        Assert.Equal(0, updates.CheckCount);
        Assert.Equal([UpdateRestart.WithWindow], updates.Installs);
    }

    /// <summary>The updater would end a copy that the player starts in the meantime, and not bring it back.</summary>
    [Fact]
    public void Exiting_with_an_update_ready_leaves_it_for_the_next_start()
    {
        updates.Returns("2.0.0");
        Coordinator.Start();
        time.Advance(UpdateCoordinator.CheckDelay);
        Coordinator.Dispose();

        Assert.True(Coordinator.OnExiting());

        Assert.Empty(updates.Installs);
    }

    [Fact]
    public void Exiting_without_an_update_does_nothing()
    {
        Assert.Throws<InvalidOperationException>(Coordinator.RequestRestartToUpdate);

        Assert.True(Coordinator.OnExiting());

        Assert.Empty(updates.Installs);
    }

    [Fact]
    public void Only_the_first_exit_counts()
    {
        updates.ReadyVersion = "1.1.0";
        Coordinator.RequestRestartToUpdate();

        Assert.True(Coordinator.OnExiting());
        Assert.True(Coordinator.OnExiting());

        _ = Assert.Single(updates.Installs);
    }

    [Fact]
    public void An_updater_that_cant_start_doesnt_keep_the_app_from_exiting_but_is_reported()
    {
        updates.ReadyVersion = "1.1.0";
        updates.InstallFailure = new IOException("Update.exe is gone.");
        Coordinator.RequestRestartToUpdate();

        Assert.False(Coordinator.OnExiting());

        var error = Assert.Single(logger.Entries, e => e.Level == LogLevel.Error);
        Assert.Equal(2407, error.EventId.Id);
        Assert.IsType<IOException>(error.Exception);
    }

    // Lifecycle

    [Fact]
    public async Task A_state_handler_that_throws_doesnt_break_the_check()
    {
        Coordinator.StateChanged += (_, _) => throw new InvalidOperationException("A subscriber's bug.");

        var state = await Coordinator.CheckNowAsync(Token);

        Assert.Equal(UpdateStatus.UpToDate, state.Status);
        Assert.Equal(2, logger.EventIds.Count(id => id == 2409));
    }

    [Fact]
    public void Disposing_stops_the_timer()
    {
        Coordinator.Start();

        Coordinator.Dispose();
        time.Advance(UpdateCoordinator.CheckDelay);

        Assert.Equal(0, updates.CheckCount);
    }

    [Fact]
    public void Disposing_twice_is_harmless()
    {
        Coordinator.Start();

        Coordinator.Dispose();
        Coordinator.Dispose();

        Assert.Throws<ObjectDisposedException>(Coordinator.Start);
    }
}
