using Microsoft.Extensions.Logging;
using RocketLeagueQuickChat.Application.Configuration;
using RocketLeagueQuickChat.Application.Engine;

namespace RocketLeagueQuickChat.Application.Updates;

/// <summary>
/// Checks for an update once, 30 seconds after start when the player allows it, and whenever the player asks. One check
/// runs at a time: a check asked for while another runs joins it. A downloaded update is installed when the player asks, or
/// the next time the app starts. Once it's up, the app never restarts on its own.
/// </summary>
public sealed class UpdateCoordinator(
    IUpdateService updates,
    ActiveConfiguration configuration,
    ITypingStatus typing,
    TimeProvider time,
    ILogger<UpdateCoordinator> logger) : IDisposable
{
    public const string CheckFailedMessage = "Couldn't check for updates. Check your internet connection, or try again later.";

    public const string InstallFailedMessage = "The update couldn't be started. Start RL Quick Chat again to go on with the version you have.";

    public const string StillCheckingMessage = "Wait for the check for updates to finish, then try again.";

    public const string StillTypingMessage = "Wait for the quick chat to finish typing, then try again.";

    /// <summary>When the app starts with Windows, the network is often not there yet.</summary>
    public static readonly TimeSpan CheckDelay = TimeSpan.FromSeconds(30);

    private readonly Lock gate = new();
    private readonly CancellationTokenSource lifetime = new();
    private readonly bool isSupported = updates.IsSupported;
    private UpdateStatus status = !updates.IsSupported ? UpdateStatus.Unsupported
        : updates.ReadyVersion is null ? UpdateStatus.Idle
        : UpdateStatus.Ready;

    private string? readyVersion = updates.IsSupported ? updates.ReadyVersion : null;
    private bool isRestartWanted;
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

    /// <summary>Plans the automatic check. Does nothing in a build that can't update itself. Idempotent.</summary>
    public void Start()
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref disposed) != 0, this);
        if (Interlocked.Exchange(ref started, 1) != 0)
        {
            return;
        }

        if (!isSupported)
        {
            UpdateLog.Unsupported(logger);
            return;
        }

        ITimer? created = time.CreateTimer(OnTick, null, CheckDelay, Timeout.InfiniteTimeSpan);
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
        if (!isSupported)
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
    /// The player wants the ready update now. The caller exits the app right after this, and the new version starts. While a
    /// quick chat is being typed or a check runs, a <see cref="UserFacingException"/>. With no update ready, an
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
            if (status == UpdateStatus.Checking)
            {
                throw new UserFacingException(StillCheckingMessage);
            }

            if (status != UpdateStatus.Ready)
            {
                throw new InvalidOperationException("No update is ready to install.");
            }

            isRestartWanted = true;
        }
    }

    /// <summary>
    /// Before anything else starts: installs an update that an earlier run downloaded. When it's true, the caller ends the app
    /// at once, and the new version starts in its place. Most players never exit the app, Windows ends it with the rest, so
    /// without this they would stay on the old version. When the updater can't be started, the app goes on as it is.
    /// </summary>
    /// <param name="inTray">The app was started to show only its tray icon, and is to come back that way.</param>
    public bool TryInstallAtStart(bool inTray) =>
        State is { Status: UpdateStatus.Ready, ReadyVersion: { } version }
        && TryInstall(version, inTray ? UpdateRestart.InTray : UpdateRestart.WithWindow);

    /// <summary>
    /// Called last by the app's exit path: installs the update if the player asked for that. False when it couldn't, and then
    /// the app won't come back by itself. Never throws.
    /// </summary>
    /// <remarks>
    /// An update that only waits is left for the next start. The updater ends every copy of the app that it finds, so a player
    /// who exits and starts the app again right away would otherwise see it vanish.
    /// </remarks>
    public bool OnExiting()
    {
        lock (gate)
        {
            if (!isRestartWanted)
            {
                return true;
            }
        }

        return Interlocked.Exchange(ref exited, 1) != 0
            || (State is { Status: UpdateStatus.Ready, ReadyVersion: { } version } && TryInstall(version, UpdateRestart.WithWindow));
    }

    /// <summary>Stops the timer and cancels a running check. Idempotent.</summary>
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
        lifetime.Cancel();
        lifetime.Dispose();
    }

    private bool TryInstall(string version, UpdateRestart how)
    {
        try
        {
            UpdateLog.Installing(logger, version, how);
            updates.InstallAfterExit(how);
            return true;
        }
        catch (Exception exception)
        {
            UpdateLog.InstallFailed(logger, exception);
            return false;
        }
    }

    /// <summary>Cancelled by the caller, or by <see cref="Dispose"/>; any other cancellation (a timeout) is a failure.</summary>
    private bool IsCancellation(Exception exception, CancellationToken cancellationToken) =>
        exception is OperationCanceledException && (cancellationToken.IsCancellationRequested || Volatile.Read(ref disposed) != 0);

    /// <summary>The thread pool, or inside <c>Advance</c> under a fake clock.</summary>
    private void OnTick(object? state)
    {
        lock (gate)
        {
            // A check now would take the ready update away while the app is on its way out to install it.
            if (Volatile.Read(ref disposed) != 0 || isRestartWanted)
            {
                return;
            }
        }

        if (configuration.Current.Settings.CheckForUpdates)
        {
            _ = AutomaticAsync();
        }
        else
        {
            UpdateLog.AutomaticCheckOff(logger);
        }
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
        CancellationToken stopping;
        UpdateState checking;
        lock (gate)
        {
            ObjectDisposedException.ThrowIf(Volatile.Read(ref disposed) != 0, this);
            if (inflight is { } running)
            {
                return running;
            }

            stopping = lifetime.Token;
            completion = new TaskCompletionSource<UpdateState>();
            inflight = completion.Task;
            status = UpdateStatus.Checking;
            checking = StateLocked();
        }

        UpdateLog.Checking(logger, manual);
        RaiseStateChanged(checking);
        _ = RunCheckAsync(completion, manual, stopping);
        return completion.Task;
    }

    /// <summary>
    /// Checks, then publishes Up to date or Ready. On a failure it publishes Failed, or Ready if an update still waits, and the
    /// failure goes to whoever awaits the check. The check is unregistered under the gate in either case.
    /// </summary>
    private async Task RunCheckAsync(
        TaskCompletionSource<UpdateState> completion,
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
            var waiting = updates.ReadyVersion;
            lock (gate)
            {
                status = waiting is null ? UpdateStatus.Failed : UpdateStatus.Ready;
                readyVersion = waiting;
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
            UpdateLog.UpToDate(logger);
        }
        else
        {
            UpdateLog.Ready(logger, version);
        }

        RaiseStateChanged(state);
        completion.SetResult(state);
    }

    /// <summary>Under the gate.</summary>
    private UpdateState StateLocked() => new(status, readyVersion);

    private void RaiseStateChanged(UpdateState state) => EventRaiser.Raise(StateChanged, this, state, OnStateHandlerFailed);

    private void OnStateHandlerFailed(Exception exception) => UpdateLog.StateHandlerFailed(logger, exception);
}
