using RocketLeagueQuickChat.Domain.Chats;

namespace RocketLeagueQuickChat.Application.Input;

/// <summary>
/// Which hotkeys should be registered, and what to change to get there. Pure: the input thread calls it with its own
/// state. A refused binding isn't retried while it stays desired, so Windows isn't asked again on every tick; it's
/// retried once it leaves the desired set or its binding changes.
/// </summary>
public static class HotkeyPlan
{
    /// <summary>
    /// The enabled quick chats that have a trigger, in list order. A Party quick chat with no Party key is still bound,
    /// so its press records the notice.
    /// </summary>
    public static IReadOnlyList<HotkeyBinding> BindingsFor(QuickChatSet chats)
    {
        ArgumentNullException.ThrowIfNull(chats);

        List<HotkeyBinding> bindings = [];
        foreach (var chat in chats.Chats)
        {
            if (chat.IsEnabled && chat.Trigger is { } trigger)
            {
                bindings.Add(new HotkeyBinding(chat.Id, trigger));
            }
        }

        return bindings;
    }

    /// <summary>
    /// Nothing when not armed; otherwise every binding whose key isn't in <paramref name="suspendedKeys"/>, whatever its
    /// modifiers.
    /// </summary>
    public static IReadOnlyList<HotkeyBinding> Desired(IReadOnlyList<HotkeyBinding> bindings, bool armed, IReadOnlySet<ushort> suspendedKeys)
    {
        ArgumentNullException.ThrowIfNull(bindings);
        ArgumentNullException.ThrowIfNull(suspendedKeys);

        return armed ? [.. bindings.Where(b => !suspendedKeys.Contains(b.Chord.Key))] : [];
    }

    /// <summary>
    /// Unregister: registered but not desired. Register: desired, neither registered nor refused, in desired order.
    /// ForgetFailed: refused but no longer desired. Bindings compare by quick chat and chord. Apply Unregister before
    /// Register.
    /// </summary>
    public static HotkeyChanges Diff(
        IReadOnlyCollection<HotkeyBinding> desired,
        IReadOnlyCollection<HotkeyBinding> registered,
        IReadOnlyCollection<HotkeyBinding> failed)
    {
        ArgumentNullException.ThrowIfNull(desired);
        ArgumentNullException.ThrowIfNull(registered);
        ArgumentNullException.ThrowIfNull(failed);

        var wanted = desired.ToHashSet();
        var held = registered.ToHashSet();
        var refused = failed.ToHashSet();

        return new HotkeyChanges(
            [.. registered.Where(b => !wanted.Contains(b))],
            [.. desired.Where(b => !held.Contains(b) && !refused.Contains(b))],
            [.. failed.Where(b => !wanted.Contains(b))]);
    }
}
