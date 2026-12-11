using Microsoft.Extensions.Logging;
using RocketLeagueQuickChat.Application.Activity;
using RocketLeagueQuickChat.Application.Configuration;
using RocketLeagueQuickChat.Application.Input;
using RocketLeagueQuickChat.Application.Typing;
using RocketLeagueQuickChat.Domain.Keys;
using RocketLeagueQuickChat.Domain.Typing;

namespace RocketLeagueQuickChat.Application.Engine;

/// <summary>
/// Turns hotkey presses into typing runs. A press is checked on the input thread, claims the one busy slot, and is typed
/// on the typing thread; at most one run is queued or running at a time. Every run ends by resuming the paused hotkeys,
/// recording its outcome, and releasing the busy slot, whatever went wrong.
/// </summary>
public sealed class QuickChatEngine(
    ActiveConfiguration configuration,
    IHotkeySource hotkeys,
    IForegroundMonitor foreground,
    IKeyboardLayoutMapper layouts,
    ITypingScheduler scheduler,
    TypingScriptExecutor executor,
    IPreciseDelay delay,
    ActivityFeed activity,
    TimeProvider time,
    ILogger<QuickChatEngine> logger)
    : ITypingStatus, IDisposable
{
    /// <summary>
    /// The longest a run can take to finish once cancelled: the rest of the chat-open wait, the modifier wait before Esc,
    /// the settle, and a margin for one batch: 1000 + 1000 + 150 + 250 = 2400 ms.
    /// </summary>
    public static readonly TimeSpan ShutdownTimeout = TimeSpan.FromMilliseconds(TypingSettings.HighestMs)
        + TypingLimits.ModifierReleaseTimeout
        + TypingLimits.Settle
        + TypingLimits.StallLimit;

    private const string WarmUpMessage = "Warm-up: GG go! AZaz09";

    private static readonly double SuspendTimeoutMs = TypingLimits.SuspendConfirmTimeout.TotalMilliseconds;

    private readonly ManualResetEventSlim idle = new(initialState: true);
    private int started;
    private int disposed;
    private int idleDisposed;
    private int stopping;
    private int busy;
    private TypingRunHandle? current;

    public event EventHandler<TypingRun?>? Changed;

    public TypingRun? Current => Volatile.Read(ref current) is { } run ? StatusOf(run) : null;

    public bool IsTyping => Volatile.Read(ref current) is not null;

    /// <summary>Subscribes to presses and window changes, then queues the warm-up on the typing thread. Idempotent.</summary>
    public void Start()
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref disposed) != 0, this);
        if (Interlocked.Exchange(ref started, 1) != 0)
        {
            return;
        }

        hotkeys.Pressed += OnPressed;
        foreground.Changed += OnForegroundChanged;
        _ = scheduler.TryStart(WarmUp);
    }

    /// <summary>
    /// Stops for good: every later press is ignored, and the current run is cancelled as <see cref="TypingStop.Closing"/>.
    /// Any thread; non-blocking.
    /// </summary>
    public void CancelTyping()
    {
        _ = Interlocked.Exchange(ref stopping, 1);
        Volatile.Read(ref current)?.Cancel(TypingStop.Closing);
    }

    /// <summary>
    /// <see cref="CancelTyping"/>, then waits until the run's <c>finally</c> has released its keys. True when idle in time.
    /// </summary>
    public bool CancelAndWait(TimeSpan timeout)
    {
        CancelTyping();
        if (Volatile.Read(ref idleDisposed) != 0)
        {
            // Disposed after it went idle: nothing can run again.
            return true;
        }

        var ok = idle.Wait(timeout);
        if (!ok)
        {
            var timeoutMs = timeout.TotalMilliseconds;
            EngineLog.NotStoppedInTime(logger, timeoutMs);
        }

        return ok;
    }

    /// <summary>
    /// Idempotent. <see cref="CancelAndWait"/> with <see cref="ShutdownTimeout"/>, then unsubscribes. The idle event is
    /// disposed only if the run finished in time: one whose wait handle was never read holds no kernel handle.
    /// </summary>
    public void Dispose()
    {
        if (Interlocked.Exchange(ref disposed, 1) != 0)
        {
            return;
        }

        var ok = CancelAndWait(ShutdownTimeout);
        hotkeys.Pressed -= OnPressed;
        foreground.Changed -= OnForegroundChanged;
        if (ok)
        {
            Volatile.Write(ref idleDisposed, 1);
            idle.Dispose();
        }
    }

    private static TypingRun StatusOf(TypingRunHandle run) => new(run.Chat.Id, run.Chat.Label, run.Chat.Channel);

    /// <summary>The input thread. Every cheap check comes before the busy slot is claimed.</summary>
    private void OnPressed(object? sender, HotkeyPress press)
    {
        if (Volatile.Read(ref started) == 0 || Volatile.Read(ref stopping) != 0)
        {
            return;
        }

        var chatId = press.ChatId;
        var snapshot = configuration.Current;

        // Races with disarming, so there's no activity entry.
        if (!snapshot.Settings.IsEnabled)
        {
            EngineLog.PressIgnored(logger, chatId, "switched off");
            return;
        }

        if (!snapshot.Settings.IsDisclosureAccepted)
        {
            EngineLog.PressIgnored(logger, chatId, "setup not finished");
            return;
        }

        var chat = snapshot.Chats.Find(chatId);
        if (chat is null || !chat.IsEnabled || chat.Trigger != press.Chord)
        {
            RecordSkip(chatId, null, SkipReason.ChatUnavailable);
            return;
        }

        var label = chat.Label;
        if (snapshot.Settings.ChannelKeys.KeyFor(chat.Channel) is not { } chatKey)
        {
            RecordSkip(chatId, label, SkipReason.PartyKeyNotSet);
            return;
        }

        var target = foreground.Current;
        SkipReason? windowProblem = snapshot.Settings.OnlyWhenGameFocused && !target.IsGame ? SkipReason.GameNotInFront
            : target.IsSelf ? SkipReason.OwnWindowInFront
            : !target.CanReceiveTyping ? SkipReason.NoWindowInFront
            : null;
        if (windowProblem is { } reason)
        {
            RecordSkip(chatId, label, reason);
            return;
        }

        if (Interlocked.CompareExchange(ref busy, 1, 0) != 0)
        {
            RecordSkip(chatId, label, SkipReason.StillTyping);
            return;
        }

        idle.Reset();
        var run = new TypingRunHandle(chat, chatKey, snapshot.Settings.Typing, target, press);
        try
        {
            _ = Interlocked.Exchange(ref current, run);

            // CancelTyping writes stopping, then reads current; this wrote current, then reads stopping. Both writes are
            // full fences, so at least one side sees the other: a stop that raced the claim ends the run with zero keys.
            if (Volatile.Read(ref stopping) != 0)
            {
                run.Cancel(TypingStop.Closing);
            }

            RaiseChanged(StatusOf(run));
            if (!scheduler.TryStart(() => Type(run)))
            {
                ReleaseClaim(run);
                RecordSkip(chatId, label, SkipReason.NotReady);
                EngineLog.SchedulerRefused(logger, chatId);
            }
        }
        catch
        {
            // Nothing here is expected to throw, but busy must never stay set.
            ReleaseClaim(run);
            throw;
        }
    }

    /// <summary>The typing thread.</summary>
    private void Type(TypingRunHandle run)
    {
        var chatId = run.Chat.Id;
        var label = run.Chat.Label;
        var kind = ActivityKind.Skipped;
        string? text = null;
        var mayHaveSent = false;
        try
        {
            if (run.Token.IsCancellationRequested)
            {
                // Cancelled while queued (a window change, or closing): no layout and no suspend.
                var reason = run.CancelReason ?? TypingStop.Cancelled;
                text = ActivityText.Ended(label, reason, mayHaveSentKeys: false, EscapeOutcome.NotNeeded);
                EngineLog.Ended(logger, chatId, reason, 0, EscapeOutcome.NotNeeded);
                return;
            }

            // The game thread's layout, not ours.
            var layout = layouts.LayoutFor(run.Target.ThreadId);
            var built = TypingScriptBuilder.Build(run.Chat.Message, run.ChatKey, layout, run.Press.CapsLockOn, run.Typing);
            if (!built.CanType)
            {
                var layoutName = layout.DisplayName;
                var count = built.UntypeableCharacters.Count;
                text = ActivityText.CantType(label, built.UntypeableCharacters, layoutName);
                EngineLog.Untypeable(logger, chatId, count, layoutName);
                return;
            }

            var script = built.Script;
            if (!hotkeys.SuspendColliding(script.KeysPressed, TypingLimits.SuspendConfirmTimeout))
            {
                text = ActivityText.Skipped(label, SkipReason.CouldNotPauseKeys);
                EngineLog.CouldNotPauseKeys(logger, chatId, SuspendTimeoutMs);
                return;
            }

            var result = executor.Execute(script, run.Target, run.Press, run.Token);
            mayHaveSent = result.MayHaveSentKeys;
            if (mayHaveSent)
            {
                // Before the hotkeys come back, and whatever the token says: an aborted run is exactly when keys may still
                // be in flight.
                _ = delay.Wait(TypingLimits.Settle, CancellationToken.None);
            }

            var stop = result.Stop == TypingStop.Cancelled && run.CancelReason is { } cancelReason ? cancelReason : result.Stop;
            if (stop == TypingStop.Completed)
            {
                kind = ActivityKind.Typed;
                var elapsed = time.GetElapsedTime(run.Press.Timestamp, result.CompletedTimestamp);
                text = ActivityText.Typed(label, elapsed);
                var characters = run.Chat.Message.Length;
                var events = result.EventsSent;
                var batches = script.Batches.Length;
                var elapsedMs = elapsed.TotalMilliseconds;
                EngineLog.Typed(logger, chatId, characters, events, batches, elapsedMs);
            }
            else
            {
                kind = mayHaveSent ? ActivityKind.Stopped : ActivityKind.Skipped;
                var eventsSent = result.EventsSent;
                var escape = result.Escape;
                text = ActivityText.Ended(label, stop, mayHaveSent, escape);
                EngineLog.Ended(logger, chatId, stop, eventsSent, escape);
            }
        }
        catch (Exception exception)
        {
            kind = mayHaveSent ? ActivityKind.Stopped : ActivityKind.Skipped;
            text = ActivityText.Ended(label, TypingStop.Failed, mayHaveSent, EscapeOutcome.NotNeeded);
            EngineLog.RunFailed(logger, exception, chatId);
        }
        finally
        {
            try
            {
                // Always, even with nothing suspended.
                hotkeys.ResumeSuspended();
            }
            catch (Exception exception)
            {
                EngineLog.RunFailed(logger, exception, chatId);
            }

            // Before busy clears, so outcomes stay in press order.
            if (text is not null)
            {
                _ = activity.Record(kind, text);
            }

            ReleaseClaim(run);
        }
    }

    /// <summary>The input thread. A window change away from the run's target cancels it.</summary>
    private void OnForegroundChanged(object? sender, ForegroundWindow window)
    {
        if (Volatile.Read(ref current) is { } run && !(window.IsSameWindowAs(run.Target) && window.CanReceiveTyping))
        {
            run.Cancel(TypingStop.FocusLost);
        }
    }

    /// <summary>The typing thread, at startup. Never claims busy; a press during it queues behind it.</summary>
    private void WarmUp()
    {
        try
        {
            var start = time.GetTimestamp();
            var layout = layouts.LayoutFor(foreground.Current.ThreadId);
            _ = TypingScriptBuilder.Build(WarmUpMessage, VirtualKeys.T, layout, capsLockOn: false, TypingSettings.Default);
            executor.WarmUp();
            var elapsedMs = time.GetElapsedTime(start).TotalMilliseconds;
            EngineLog.WarmedUp(logger, elapsedMs);
        }
        catch (Exception exception)
        {
            EngineLog.WarmUpFailed(logger, exception);
        }
    }

    /// <summary>
    /// Ends a claim. Busy clears last, so no new claim can start until this run's handle is cleared, its idle signal is
    /// set and its status event has gone out. A press that claimed any earlier would have its handle wiped, its idle
    /// reset undone (so a shutdown wouldn't wait for it) and its status followed by this run's stale "nothing typing".
    /// </summary>
    private void ReleaseClaim(TypingRunHandle run)
    {
        try
        {
            _ = Interlocked.Exchange(ref current, null);
            run.Dispose();
            idle.Set();
            RaiseChanged(null);
        }
        finally
        {
            // Nothing above is expected to throw, but busy must never stay set.
            Volatile.Write(ref busy, 0);
        }
    }

    private void RecordSkip(Guid chatId, string? label, SkipReason reason)
    {
        _ = activity.Record(ActivityKind.Skipped, ActivityText.Skipped(label, reason));
        EngineLog.Skipped(logger, chatId, reason);
    }

    /// <summary>Each handler isolated, so a subscriber's bug can't leave typing state half-cleared.</summary>
    private void RaiseChanged(TypingRun? run) => EventRaiser.Raise(Changed, this, run, OnStatusHandlerFailed);

    private void OnStatusHandlerFailed(Exception exception) => EngineLog.StatusHandlerFailed(logger, exception);
}
