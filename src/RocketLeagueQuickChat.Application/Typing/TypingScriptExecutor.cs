using Microsoft.Extensions.Logging;
using RocketLeagueQuickChat.Application.Input;
using RocketLeagueQuickChat.Domain.Keys;

namespace RocketLeagueQuickChat.Application.Typing;

/// <summary>
/// Sends a <see cref="TypingScript"/> to the window in front, batch by batch, under ADR 0005's rules, and stops the
/// moment it isn't safe to go on. After a stop it sends only key-ups, plus Esc when chat is open and every condition for
/// a safe Esc holds. It never sends Enter's key-down after a stop, never blocks input, never presses Caps Lock, never
/// activates a window, and never presses a key while another window is in front.
/// </summary>
/// <remarks>
/// It keeps no state between calls. One <see cref="Execute"/> runs at a time, on the typing thread.
/// </remarks>
public sealed class TypingScriptExecutor(
    IKeyInjector injector,
    IKeyboardState keyboard,
    IForegroundMonitor foreground,
    IPreciseDelay delay,
    TimeProvider time,
    ILogger<TypingScriptExecutor> logger)
{
    /// <summary>Side-specific: the generic Shift, Ctrl and Alt codes aren't polled.</summary>
    private static readonly ushort[] Modifiers =
    [
        VirtualKeys.LeftShift, VirtualKeys.RightShift, VirtualKeys.LeftControl, VirtualKeys.RightControl,
        VirtualKeys.LeftAlt, VirtualKeys.RightAlt, VirtualKeys.LeftWindows, VirtualKeys.RightWindows,
    ];

    private static readonly int ReleaseTimeoutMs = (int)TypingLimits.ModifierReleaseTimeout.TotalMilliseconds;

    private enum KeysWait
    {
        Up,
        TimedOut,
        Cancelled,
    }

    /// <summary>
    /// Types <paramref name="script"/> into <paramref name="target"/> for <paramref name="press"/>. The typing thread
    /// only. Never throws except <see cref="ArgumentNullException"/>: injector failures become
    /// <see cref="TypingStop.Failed"/>. Never returns <see cref="TypingStop.Closing"/>.
    /// </summary>
    public TypingResult Execute(TypingScript script, ForegroundWindow target, HotkeyPress press, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(script);
        ArgumentNullException.ThrowIfNull(target);

        var batches = script.Batches;
        var held = new HeldKeys();
        var stop = TypingStop.Completed;
        var sent = 0;
        var mayHaveSent = false;
        var chatOpened = false;
        var chatStateUnknown = false;
        var batchIndex = 0;
        long chatKeyAt = 0;
        long completedAt = 0;
        EscapeOutcome escape;
        try
        {
            // Phase A: a stop here sends zero keys.
            var age = time.GetElapsedTime(press.Timestamp);
            if (age > TypingLimits.MaxStartDelay)
            {
                stop = TypingStop.Stalled;
                var ageMs = age.TotalMilliseconds;
                TypingLog.PressTooOld(logger, ageMs);
            }
            else
            {
                // The trigger's key matters only when the message types it: a held trigger would repeat into the box.
                var trigger = script.KeysPressed.Contains(press.Chord.Key) ? press.Chord.Key : (ushort)0;
                switch (WaitForKeysUp(trigger, cancellationToken))
                {
                    case KeysWait.TimedOut:
                        stop = TypingStop.KeysHeld;
                        TypingLog.KeysStillHeld(logger, ReleaseTimeoutMs);
                        break;
                    case KeysWait.Cancelled:
                        stop = TypingStop.Cancelled;
                        break;
                    case KeysWait.Up:
                    default:
                        break;
                }

                // No settle wait before this check.
                if (stop == TypingStop.Completed && !IsTarget(target))
                {
                    stop = TypingStop.FocusLost;
                }
            }

            // Phase B: the checks before every batch.
            var lastMark = time.GetTimestamp();
            for (; batchIndex < batches.Length && stop == TypingStop.Completed; batchIndex++)
            {
                var batch = batches[batchIndex];
                var count = batch.Events.Length;
                if (batch.WaitBefore > TimeSpan.Zero && !delay.Wait(batch.WaitBefore, cancellationToken))
                {
                    stop = TypingStop.Cancelled;
                    break;
                }

                // Measured from the start of the previous Send, so it covers the wait, that Send and anything between.
                var late = time.GetElapsedTime(lastMark) - batch.WaitBefore;
                if (late > TypingLimits.StallLimit)
                {
                    stop = TypingStop.Stalled;
                    var lateMs = late.TotalMilliseconds;
                    TypingLog.Stalled(logger, lateMs, batchIndex);
                    break;
                }

                if (cancellationToken.IsCancellationRequested)
                {
                    stop = TypingStop.Cancelled;
                    break;
                }

                if (!IsTarget(target))
                {
                    stop = TypingStop.FocusLost;
                    break;
                }

                if (!ModifiersMatch(held))
                {
                    stop = TypingStop.ModifierPressed;
                    break;
                }

                lastMark = time.GetTimestamp();
                int inserted;
                try
                {
                    inserted = Math.Clamp(injector.Send(batch.Events.AsSpan()), 0, count);
                }
                catch (Exception exception)
                {
                    // Any prefix may have gone in, so every key the batch pressed may be down.
                    held.AddPressed(batch.Events.AsSpan());
                    mayHaveSent = true;
                    stop = TypingStop.Failed;
                    TypingLog.InjectorFailed(logger, exception, batchIndex);
                    if (batch.Kind == KeyBatchKind.ChatKey || batch.EndsWithEnter)
                    {
                        // Chat may or may not be open now, and Esc on a closed chat opens the game's menu.
                        chatStateUnknown = true;
                    }

                    break;
                }

                held.Apply(batch.Events.AsSpan(0, inserted));
                sent += inserted;
                if (inserted > 0)
                {
                    mayHaveSent = true;
                }

                if (batch.Kind == KeyBatchKind.ChatKey && inserted >= 1)
                {
                    chatOpened = true;
                    chatKeyAt = time.GetTimestamp();
                }

                // Enter's key-down went in: the message was submitted, which closes the box.
                var enterIn = batch.EndsWithEnter && inserted >= count - 1;
                if (enterIn)
                {
                    chatOpened = false;
                    completedAt = time.GetTimestamp();
                }

                if (inserted == 0)
                {
                    stop = TypingStop.InputBlocked;
                    break;
                }

                if (inserted < count && !enterIn)
                {
                    stop = TypingStop.PartialInsert;
                    TypingLog.PartialInsert(logger, inserted, count, batchIndex);
                    break;
                }
            }
        }
        finally
        {
            Release(held);
            escape = chatStateUnknown ? EscapeOutcome.MayBeOpen
                : !chatOpened ? EscapeOutcome.NotNeeded
                : stop == TypingStop.InputBlocked ? LeaveOpen("input blocked")
                : CloseChat(script, chatKeyAt, target);

            if (stop != TypingStop.Completed)
            {
                TypingLog.Aborted(logger, stop, batchIndex, sent);
            }
        }

        return new TypingResult(stop, sent, mayHaveSent, escape, completedAt);
    }

    /// <summary>
    /// At startup, on the typing thread: binds the injector and touches every port the first run uses, so the first press
    /// isn't slower than the rest. Sends nothing.
    /// </summary>
    public void WarmUp()
    {
        injector.WarmUp();
        _ = keyboard.IsDown(VirtualKeys.LeftShift);
        _ = foreground.IsInFront(foreground.Current);
        _ = delay.Wait(TypingLimits.ModifierPollInterval, CancellationToken.None);
    }

    /// <summary>The live check, never the cached window.</summary>
    private bool IsTarget(ForegroundWindow target) => foreground.IsInFront(target);

    /// <summary>Each modifier is down exactly when this run holds it. Before a batch nothing is held, so all 8 must be up.</summary>
    private bool ModifiersMatch(HeldKeys held)
    {
        foreach (var modifier in Modifiers)
        {
            if (keyboard.IsDown(modifier) != held.Contains(modifier))
            {
                return false;
            }
        }

        return true;
    }

    private bool AllModifiersUp()
    {
        foreach (var modifier in Modifiers)
        {
            if (keyboard.IsDown(modifier))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Polls every <see cref="TypingLimits.ModifierPollInterval"/> until every modifier, and <paramref name="extraKey"/>
    /// when it isn't 0, is up, for at most <see cref="TypingLimits.ModifierReleaseTimeout"/>. The token is checked first,
    /// so a run cancelled before it started never polls.
    /// </summary>
    private KeysWait WaitForKeysUp(ushort extraKey, CancellationToken cancellationToken)
    {
        var start = time.GetTimestamp();
        while (true)
        {
            if (cancellationToken.IsCancellationRequested)
            {
                return KeysWait.Cancelled;
            }

            if (AllModifiersUp() && (extraKey == 0 || !keyboard.IsDown(extraKey)))
            {
                return KeysWait.Up;
            }

            if (time.GetElapsedTime(start) >= TypingLimits.ModifierReleaseTimeout)
            {
                return KeysWait.TimedOut;
            }

            if (!delay.Wait(TypingLimits.ModifierPollInterval, cancellationToken))
            {
                return KeysWait.Cancelled;
            }
        }
    }

    /// <summary>
    /// Key-ups for every held key, latest press first, in one call; the rest once more if Windows took only some. Never
    /// throws: a release that still falls short is logged.
    /// </summary>
    private void Release(HeldKeys held)
    {
        if (held.Count == 0)
        {
            return;
        }

        var releases = held.ReleaseAll();
        var keys = releases.Length;
        try
        {
            var inserted = Math.Clamp(injector.Send(releases), 0, keys);
            if (inserted < keys)
            {
                var rest = releases.AsSpan(inserted);
                var retried = Math.Clamp(injector.Send(rest), 0, rest.Length);
                if (retried < rest.Length)
                {
                    var missing = rest.Length - retried;
                    TypingLog.ReleaseFailed(logger, null, missing);
                }
            }
        }
        catch (Exception exception)
        {
            TypingLog.ReleaseFailed(logger, exception, keys);
        }
    }

    /// <summary>
    /// Sends Esc to close the chat box an aborted run left open, but only once the chat-open wait has passed, every
    /// modifier is up (so it can't become Ctrl+Esc or Alt+Esc), and the target is still in front.
    /// </summary>
    private EscapeOutcome CloseChat(TypingScript script, long chatKeyAt, ForegroundWindow target)
    {
        // An early abort's Esc must reach the chat box, not the game before chat opens.
        var sinceChatKey = time.GetElapsedTime(chatKeyAt);
        if (sinceChatKey < script.ChatOpenWait)
        {
            _ = delay.Wait(script.ChatOpenWait - sinceChatKey, CancellationToken.None);
        }

        if (WaitForKeysUp(0, CancellationToken.None) != KeysWait.Up)
        {
            return LeaveOpen("modifier held");
        }

        if (!IsTarget(target))
        {
            return LeaveOpen("window changed");
        }

        var escapeKey = script.EscapeKey;
        ReadOnlySpan<KeyEvent> escape = [KeyEvent.Down(escapeKey, KeySendMode.VirtualKey), KeyEvent.Up(escapeKey, KeySendMode.VirtualKey)];
        int inserted;
        try
        {
            inserted = Math.Clamp(injector.Send(escape), 0, escape.Length);
        }
        catch (Exception)
        {
            ReleaseEscape(escapeKey);
            return LeaveOpen("Esc failed");
        }

        switch (inserted)
        {
            case 2:
                TypingLog.EscapeSent(logger);
                return EscapeOutcome.Sent;
            case 1:
                ReleaseEscape(escapeKey);
                return EscapeOutcome.Sent;
            default:
                return LeaveOpen("Esc refused");
        }
    }

    /// <summary>Esc's key-up on its own, best effort.</summary>
    private void ReleaseEscape(PhysicalKey escapeKey)
    {
        try
        {
            if (injector.Send([KeyEvent.Up(escapeKey, KeySendMode.VirtualKey)]) < 1)
            {
                TypingLog.ReleaseFailed(logger, null, 1);
            }
        }
        catch (Exception exception)
        {
            TypingLog.ReleaseFailed(logger, exception, 1);
        }
    }

    private EscapeOutcome LeaveOpen(string reason)
    {
        TypingLog.ChatLeftOpen(logger, reason);
        return EscapeOutcome.LeftOpen;
    }
}
