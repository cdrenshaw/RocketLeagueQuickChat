using Microsoft.Extensions.Logging;
using RocketLeagueQuickChat.Application.Configuration;
using RocketLeagueQuickChat.Application.Engine;

namespace RocketLeagueQuickChat.Application.Updates;

/// <summary>
/// Checks for updates 30 seconds after start and every 24 hours after that (when the player allows it), or when asked,
/// and installs a downloaded update when the app exits. One check runs at a time: a check asked for while another runs
/// joins it. The app never restarts on its own, and never while a quick chat is being typed.
/// </summary>
public sealed class UpdateCoordinator(
    IUpdateService updates,
    ActiveConfiguration configuration,
    ITypingStatus typing,
    TimeProvider time,
    ILogger<UpdateCoordinator> logger) : IDisposable
{
    public const string CheckFailedMessage = "Couldn't check for updates. Check your internet connection and try again.";

    public const string StillTypingMessage = "Wait for the quick chat to finish typing, then try again.";

    public static readonly TimeSpan FirstCheckDelay = TimeSpan.FromSeconds(30);

    public static readonly TimeSpan CheckInterval = TimeSpan.FromHours(24);

    private readonly Lock gate = new();
    private readonly CancellationTokenSource lifetime = new();
    private bool loaded;
    private bool supported;
    private string currentVersion = string.Empty;
    private UpdateStatus status;
    private string? readyVersion;
    private bool restartRequested;
    private Task<UpdateState>? inflight;
    private ITimer? timer;
    private int started;
    private int disposed;
    private int exited;

    /// <summary>Raised on any thread when the state changes. Each handler is isolated: one that throws is logged.</summary>
    public event EventHandler<UpdateState>? StateChanged;

    public UpdateState State
    {
        get
        {
            lock (gate)
            {
                return StateLocked();
            }
        }
    }

    /// <summary>Whether this build can update itself, as the update service said on the first read.</summary>
    private bool Supported
    {
        get
        {
            lock (gate)
            {
                LoadLocked();
                return supported;
            }
        }
    }

    /// <summary>
    /// Follows typing, so <see cref="UpdateState.CanRestartToUpdate"/> stays current, and starts the automatic checks.
    /// Does nothing in a build that can't update itself. Idempotent.
    /// </summary>
    public void Start()
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref disposed) != 0, this);
        if (Interlocked.Exchange(ref started, 1) != 0)
        {
            return;
        }

        // Takes the update service's values now, if nothing has yet, before typing is followed: Changed fires on the
        // input thread for every press, so it must never be the one that calls into the update service.
        if (!Supported)
        {
            UpdateLog.Unsupported(logger);
            return;
        }

        typing.Changed += OnTypingChanged;
        ITimer? created = time.CreateTimer(OnTick, null, FirstCheckDelay, CheckInterval);
        lock (gate)
        {
            // Dispose takes the gate before it takes the timer, so a timer kept here is always stopped by it.
            if (Volatile.Read(ref disposed) == 0)
            {
                timer = created;
                created = null;
            }
        }

        created?.Dispose();
    }

    /// <summary>
    /// Checks now, or joins the check already running. A build that can't update itself returns its state without
    /// checking. A failed check is a <see cref="UserFacingException"/>; cancelling passes through.
    /// </summary>
    public async Task<UpdateState> CheckNowAsync(CancellationToken cancellationToken)
    {
        if (!Supported)
        {
            return State;
        }

        ObjectDisposedException.ThrowIf(Volatile.Read(ref disposed) != 0, this);
        var check = JoinOrStartCheck(manual: true);
        try
        {
            return await check.WaitAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (!IsCancellation(exception, cancellationToken))
        {
            UpdateLog.CheckFailed(logger, exception, manual: true);
            throw new UserFacingException(CheckFailedMessage, exception);
        }
    }

    /// <summary>
    /// Asks for the ready update to be installed with a restart when the app exits; the caller then exits the app.
    /// While a quick chat is being typed, a <see cref="UserFacingException"/>. With no update ready, an
    /// <see cref="InvalidOperationException"/>.
    /// </summary>
    public void RequestRestartToUpdate()
    {
        if (typing.IsTyping)
        {
            throw new UserFacingException(StillTypingMessage);
        }

        lock (gate)
        {
            if (CurrentStatusLocked() != UpdateStatus.Ready)
            {
                throw new InvalidOperationException("No update is ready to install.");
            }

            restartRequested = true;
        }
    }

    /// <summary>
    /// Called once, last, by the app's exit path: installs a ready update, restarting only if that was asked for. Any
    /// failure is logged and swallowed.
    /// </summary>
    public void OnExiting()
    {
        if (Interlocked.Exchange(ref exited, 1) != 0)
        {
            return;
        }

        string? version;
        bool restart;
        lock (gate)
        {
            version = CurrentStatusLocked() == UpdateStatus.Ready ? readyVersion : null;
            restart = restartRequested;
        }

        if (version is null)
        {
            return;
        }

        try
        {
            if (restart)
            {
                UpdateLog.RestartingToUpdate(logger, version);
                updates.ApplyAndRestart();
            }
            else
            {
                UpdateLog.ApplyingOnExit(logger, version);
                updates.ApplyOnExit();
            }
        }
        catch (Exception exception)
        {
            UpdateLog.ApplyFailed(logger, exception);
        }
    }

    /// <summary>Stops the timer, cancels a running check and stops following typing. Idempotent.</summary>
    public void Dispose()
    {
        if (Interlocked.Exchange(ref disposed, 1) != 0)
        {
            return;
        }

        // A check that started before this took the gate already holds the lifetime token; one that starts after sees
        // the flag. Either way the token is never read from a disposed source.
        ITimer? stopped;
        lock (gate)
        {
            stopped = timer;
            timer = null;
        }

        stopped?.Dispose();
        typing.Changed -= OnTypingChanged;
        lifetime.Cancel();
        lifetime.Dispose();
    }

    /// <summary>Cancelled by the caller, or by <see cref="Dispose"/>; any other cancellation (a timeout) is a failure.</summary>
    private bool IsCancellation(Exception exception, CancellationToken cancellationToken) =>
        exception is OperationCanceledException && (cancellationToken.IsCancellationRequested || Volatile.Read(ref disposed) != 0);

    /// <summary>The thread pool, or inside <c>Advance</c> under a fake clock.</summary>
    private void OnTick(object? state)
    {
        if (Volatile.Read(ref disposed) != 0)
        {
            return;
        }

        string? skip;
        lock (gate)
        {
            skip = !configuration.Current.Settings.CheckForUpdates ? "turned off"
                : inflight is not null ? "already checking"
                : CurrentStatusLocked() == UpdateStatus.Ready ? "update ready"
                : null;
        }

        if (skip is not null)
        {
            UpdateLog.AutomaticCheckSkipped(logger, skip);
            return;
        }

        _ = AutomaticAsync();
    }

    /// <summary>Never throws: a failed automatic check is only logged.</summary>
    private async Task AutomaticAsync()
    {
        try
        {
            _ = await JoinOrStartCheck(manual: false).ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            if (Volatile.Read(ref disposed) == 0)
            {
                UpdateLog.CheckFailed(logger, exception, manual: false);
            }
        }
    }

    /// <summary>
    /// The check running now, or a new one. The new one is registered and its status set under the gate before it
    /// starts, so it can't finish before it's registered, whatever the update service does.
    /// </summary>
    private Task<UpdateState> JoinOrStartCheck(bool manual)
    {
        TaskCompletionSource<UpdateState> completion;
        UpdateStatus previous;
        CancellationToken stopping;
        UpdateState checking;
        lock (gate)
        {
            ObjectDisposedException.ThrowIf(Volatile.Read(ref disposed) != 0, this);
            if (inflight is { } running)
            {
                return running;
            }

            previous = CurrentStatusLocked();
            stopping = lifetime.Token;
            completion = new TaskCompletionSource<UpdateState>();
            inflight = completion.Task;
            status = UpdateStatus.Checking;
            checking = StateLocked();
        }

        UpdateLog.Checking(logger, manual);
        RaiseStateChanged(checking);
        _ = RunCheckAsync(completion, previous, manual, stopping);
        return completion.Task;
    }

    /// <summary>
    /// Checks, then publishes Up to date or Ready. On a failure the previous status comes back and the failure goes to
    /// whoever awaits the check. The check is unregistered under the gate in either case.
    /// </summary>
    private async Task RunCheckAsync(
        TaskCompletionSource<UpdateState> completion,
        UpdateStatus previous,
        bool manual,
        CancellationToken cancellationToken)
    {
        // A manual check comes from the UI thread, so it moves to the thread pool before the update service runs. An
        // automatic one is already there, in the timer's callback (or inside Advance under a fake clock).
        if (manual)
        {
            await ThreadPoolHop.Yield();
        }

        string? version;
        UpdateState state;
        try
        {
            version = await updates.CheckAndDownloadAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            lock (gate)
            {
                status = previous;
                inflight = null;
                state = StateLocked();
            }

            RaiseStateChanged(state);
            completion.SetException(exception);
            return;
        }

        lock (gate)
        {
            status = version is null ? UpdateStatus.UpToDate : UpdateStatus.Ready;
            readyVersion = version;
            inflight = null;
            state = StateLocked();
        }

        if (version is null)
        {
            var current = state.CurrentVersion;
            UpdateLog.UpToDate(logger, current);
        }
        else
        {
            UpdateLog.Ready(logger, version);
        }

        RaiseStateChanged(state);
        completion.SetResult(state);
    }

    /// <summary>
    /// The input or typing thread: whether the app may restart has changed. Never calls into the update service, whose
    /// values <see cref="Start"/> took before subscribing.
    /// </summary>
    private void OnTypingChanged(object? sender, TypingRun? run)
    {
        UpdateState state;
        lock (gate)
        {
            state = StateLocked();
        }

        RaiseStateChanged(state);
    }

    /// <summary>
    /// Under the gate. The first call reads the update service's three values, once, and keeps them: whether it can
    /// update, the current version, and the starting status (Unsupported, Ready with an update an earlier run downloaded,
    /// or Idle). Nothing reads them from the port again, so no thread that reads the state calls into the update service.
    /// </summary>
    private void LoadLocked()
    {
        if (loaded)
        {
            return;
        }

        loaded = true;
        supported = updates.IsSupported;
        currentVersion = updates.CurrentVersion;
        if (!supported)
        {
            status = UpdateStatus.Unsupported;
        }
        else if (updates.ReadyVersion is { } version)
        {
            status = UpdateStatus.Ready;
            readyVersion = version;
        }
        else
        {
            status = UpdateStatus.Idle;
        }
    }

    /// <summary>Under the gate.</summary>
    private UpdateStatus CurrentStatusLocked()
    {
        LoadLocked();
        return status;
    }

    /// <summary>Under the gate.</summary>
    private UpdateState StateLocked()
    {
        var current = CurrentStatusLocked();
        return new UpdateState(current, currentVersion, readyVersion, current == UpdateStatus.Ready && !typing.IsTyping);
    }

    private void RaiseStateChanged(UpdateState state) => EventRaiser.Raise(StateChanged, this, state, OnStateHandlerFailed);

    private void OnStateHandlerFailed(Exception exception) => UpdateLog.StateHandlerFailed(logger, exception);
}
