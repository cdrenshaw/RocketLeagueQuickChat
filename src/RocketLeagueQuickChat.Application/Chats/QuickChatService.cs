using Microsoft.Extensions.Logging;
using RocketLeagueQuickChat.Application.Configuration;
using RocketLeagueQuickChat.Application.Input;
using RocketLeagueQuickChat.Domain.Chats;
using RocketLeagueQuickChat.Domain.Common;
using RocketLeagueQuickChat.Domain.Keys;

namespace RocketLeagueQuickChat.Application.Chats;

/// <summary>
/// Adds, edits, removes and restores quick chats. Every change holds the update gate from read to publish, is checked by
/// the Domain, is stored, and only then is published; if storing fails, nothing is published. Every change moves to the
/// thread pool before it takes the gate, so a caller on the UI thread never runs the database work itself. Probes for
/// keys another app holds run after the gate is released.
/// </summary>
public sealed class QuickChatService(
    IQuickChatRepository chats,
    ActiveConfiguration configuration,
    IHotkeySource hotkeys,
    ILogger<QuickChatService> logger)
{
    public const string ChatGoneMessage = "This quick chat no longer exists. It may have been deleted.";

    /// <summary>
    /// Saves a new quick chat after the last one, or an edited one in its place. Domain problems, a trigger another quick
    /// chat or a chat key uses, and the 200 limit are <see cref="UserFacingException"/>s. Warnings about the trigger
    /// (a typing key, or one another app holds) come back with the saved quick chat.
    /// </summary>
    public async Task<QuickChatSaved> SaveAsync(QuickChatDraft draft, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(draft);

        await ThreadPoolHop.Yield();
        QuickChat chat;
        using (var update = await configuration.BeginUpdateAsync(cancellationToken).ConfigureAwait(false))
        {
            var current = update.Current;
            var isNew = draft.Id is null;
            Guid id;
            int sortOrder;
            if (draft.Id is { } existingId)
            {
                var existing = current.Chats.Find(existingId) ?? throw new UserFacingException(ChatGoneMessage);
                id = existing.Id;
                sortOrder = existing.SortOrder;
            }
            else
            {
                id = Guid.NewGuid();
                sortOrder = NextSortOrder(current.Chats);
            }

            chat = Checked(QuickChat.Create(id, draft.Message, draft.Channel, draft.Trigger, draft.IsEnabled, sortOrder));
            var set = Checked(current.Chats.Save(chat, current.Settings.ChannelKeys));
            await chats.SaveAsync(chat, cancellationToken).ConfigureAwait(false);
            update.Publish(current with { Chats = set });
            QuickChatLog.Saved(logger, id, isNew);
        }

        var warnings = await TriggerWarningsAsync(chat, cancellationToken).ConfigureAwait(false);
        return new QuickChatSaved(chat, warnings);
    }

    /// <summary>Removes a quick chat and returns it, for Undo. An unknown id returns null and writes nothing.</summary>
    public async Task<QuickChat?> DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        await ThreadPoolHop.Yield();
        using var update = await configuration.BeginUpdateAsync(cancellationToken).ConfigureAwait(false);
        var current = update.Current;
        if (current.Chats.Find(id) is not { } chat)
        {
            return null;
        }

        await chats.DeleteAsync(id, cancellationToken).ConfigureAwait(false);
        update.Publish(current with { Chats = current.Chats.Remove(id) });
        QuickChatLog.Deleted(logger, id);
        return chat;
    }

    /// <summary>
    /// Brings a deleted quick chat back with its id and place. If its trigger is now taken, it comes back without one,
    /// with a warning saying so.
    /// </summary>
    public async Task<QuickChatSaved> RestoreAsync(QuickChat chat, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(chat);

        await ThreadPoolHop.Yield();
        using var update = await configuration.BeginUpdateAsync(cancellationToken).ConfigureAwait(false);
        var current = update.Current;
        var keys = current.Settings.ChannelKeys;
        var restored = chat;
        List<Problem> warnings = [];
        if (chat.Trigger is { } trigger && current.Chats.TriggerConflict(trigger, chat.Id, keys) is { } conflict)
        {
            restored = chat.WithoutTrigger();
            warnings.Add(new Problem(QuickChat.TriggerField, conflict.Message + " It came back without a key."));
        }

        var set = Checked(current.Chats.Save(restored, keys));
        await chats.SaveAsync(restored, cancellationToken).ConfigureAwait(false);
        update.Publish(current with { Chats = set });
        var id = restored.Id;
        var keyDropped = warnings.Count > 0;
        QuickChatLog.Restored(logger, id, keyDropped);
        return new QuickChatSaved(restored, warnings);
    }

    /// <summary>Turns a quick chat on or off. An unknown id is a <see cref="UserFacingException"/>.</summary>
    public async Task<QuickChat> SetEnabledAsync(Guid id, bool isEnabled, CancellationToken cancellationToken)
    {
        await ThreadPoolHop.Yield();
        using var update = await configuration.BeginUpdateAsync(cancellationToken).ConfigureAwait(false);
        var current = update.Current;
        var chat = (current.Chats.Find(id) ?? throw new UserFacingException(ChatGoneMessage)).WithEnabled(isEnabled);
        var set = Checked(current.Chats.Save(chat, current.Settings.ChannelKeys));
        await chats.SaveAsync(chat, cancellationToken).ConfigureAwait(false);
        update.Publish(current with { Chats = set });
        QuickChatLog.EnabledChanged(logger, id, isEnabled);
        return chat;
    }

    /// <summary>
    /// Copies a quick chat's message and chat to a new one at the end of the list, turned on and without a key. An
    /// unknown id is a <see cref="UserFacingException"/>.
    /// </summary>
    public async Task<QuickChat> DuplicateAsync(Guid id, CancellationToken cancellationToken)
    {
        await ThreadPoolHop.Yield();
        using var update = await configuration.BeginUpdateAsync(cancellationToken).ConfigureAwait(false);
        var current = update.Current;
        var source = current.Chats.Find(id) ?? throw new UserFacingException(ChatGoneMessage);
        var copy = Checked(QuickChat.Create(Guid.NewGuid(), source.Message, source.Channel, null, true, NextSortOrder(current.Chats)));
        var set = Checked(current.Chats.Save(copy, current.Settings.ChannelKeys));
        await chats.SaveAsync(copy, cancellationToken).ConfigureAwait(false);
        update.Publish(current with { Chats = set });
        var copyId = copy.Id;
        QuickChatLog.Duplicated(logger, id, copyId);
        return copy;
    }

    /// <summary>
    /// Adds the examples that aren't there yet (same message and chat), each without a key if its key is taken, in one
    /// save and one publish. A failed save adds nothing anywhere. Returns the quick chats it added.
    /// </summary>
    public async Task<IReadOnlyList<QuickChat>> AddExamplesAsync(CancellationToken cancellationToken)
    {
        await ThreadPoolHop.Yield();
        using var update = await configuration.BeginUpdateAsync(cancellationToken).ConfigureAwait(false);
        var current = update.Current;
        var keys = current.Settings.ChannelKeys;
        var set = current.Chats;
        var sortOrder = NextSortOrder(set);
        List<QuickChat> added = [];
        foreach (var (message, channel, trigger) in ExampleChats.All)
        {
            if (set.Chats.Any(c => c.Channel == channel && string.Equals(c.Message, message, StringComparison.Ordinal)))
            {
                continue;
            }

            KeyChord? key = set.TriggerConflict(trigger, null, keys) is null ? trigger : null;
            var chat = Checked(QuickChat.Create(Guid.NewGuid(), message, channel, key, true, sortOrder));
            set = Checked(set.Save(chat, keys));
            added.Add(chat);
            sortOrder++;
        }

        if (added.Count > 0)
        {
            await chats.SaveManyAsync(added, cancellationToken).ConfigureAwait(false);
            update.Publish(current with { Chats = set });
        }

        var count = added.Count;
        QuickChatLog.ExamplesAdded(logger, count);
        return added;
    }

    /// <summary>
    /// Probes the trigger of every enabled quick chat that has one, at startup and after loading, and returns the ids of
    /// those whose key another app holds.
    /// </summary>
    public async Task<IReadOnlySet<Guid>> FindKeysInUseAsync(CancellationToken cancellationToken)
    {
        var snapshot = configuration.Current;
        HashSet<Guid> inUse = [];
        var probed = 0;
        foreach (var chat in snapshot.Chats.Chats)
        {
            if (!chat.IsEnabled || chat.Trigger is not { } trigger)
            {
                continue;
            }

            probed++;
            if (await hotkeys.ProbeAsync(trigger, cancellationToken).ConfigureAwait(false) == ProbeResult.InUse)
            {
                _ = inUse.Add(chat.Id);
            }
        }

        var inUseCount = inUse.Count;
        QuickChatLog.KeysProbed(logger, probed, inUseCount);
        return inUse;
    }

    private static int NextSortOrder(QuickChatSet set) => set.Chats.Count == 0 ? 0 : set.Chats.Max(c => c.SortOrder) + 1;

    /// <summary>The value, or the Domain's problems as a <see cref="UserFacingException"/>, wording and fields unchanged.</summary>
    private static T Checked<T>(Outcome<T> outcome)
        where T : notnull => outcome.IsValid ? outcome.Value : throw new UserFacingException(outcome.Problems);

    /// <summary>The trigger's own warnings, and one if another app holds it. The save stands either way.</summary>
    private async Task<IReadOnlyList<Problem>> TriggerWarningsAsync(QuickChat chat, CancellationToken cancellationToken)
    {
        if (chat.Trigger is not { } trigger)
        {
            return [];
        }

        List<Problem> warnings = [.. trigger.WarningsAsTrigger(QuickChat.TriggerField)];
        if (await hotkeys.ProbeAsync(trigger, cancellationToken).ConfigureAwait(false) == ProbeResult.InUse)
        {
            warnings.Add(new Problem(
                QuickChat.TriggerField,
                $"Another app is using {trigger}, so this quick chat may not work. Try a different key if it doesn't."));
            var chatId = chat.Id;
            QuickChatLog.KeyInUseAtSave(logger, trigger, chatId);
        }

        return warnings;
    }
}
