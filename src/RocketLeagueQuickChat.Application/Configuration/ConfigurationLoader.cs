using Microsoft.Extensions.Logging;
using RocketLeagueQuickChat.Application.Activity;
using RocketLeagueQuickChat.Application.Chats;
using RocketLeagueQuickChat.Application.Settings;
using RocketLeagueQuickChat.Domain.Chats;

namespace RocketLeagueQuickChat.Application.Configuration;

/// <summary>
/// Loads the stored settings and quick chats into <see cref="ActiveConfiguration"/> once at startup. Stored quick chats
/// that break a rule together (a hand-edited database) are repaired and written back, so no stored row holds a key the
/// snapshot doesn't know.
/// </summary>
public sealed class ConfigurationLoader(
    ISettingsRepository settings,
    IQuickChatRepository chats,
    ActiveConfiguration configuration,
    ActivityFeed activity,
    ILogger<ConfigurationLoader> logger)
{
    /// <summary>
    /// Reads, repairs if needed, and publishes one snapshot, under the update gate, on the thread pool whatever thread
    /// calls it. Repository exceptions propagate, and then nothing is published.
    /// </summary>
    public async Task LoadAsync(CancellationToken cancellationToken)
    {
        await ThreadPoolHop.Yield();
        using var update = await configuration.BeginUpdateAsync(cancellationToken).ConfigureAwait(false);
        var stored = await settings.GetAsync(cancellationToken).ConfigureAwait(false);
        var loaded = await chats.ListAsync(cancellationToken).ConfigureAwait(false);

        var unreadable = loaded.Unreadable;
        var triggersDropped = loaded.TriggersDropped;
        if (unreadable > 0)
        {
            ConfigurationLog.Unreadable(logger, unreadable, triggersDropped);
            _ = activity.Record(ActivityKind.Warning, ActivityText.ChatsNotLoaded(unreadable));
        }

        var outcome = QuickChatSet.Create(loaded.Chats, stored.ChannelKeys);
        QuickChatSet set;
        var repairDrops = 0;
        var leftOut = 0;
        if (outcome.IsValid)
        {
            set = outcome.Value;
        }
        else
        {
            var repair = Repair(loaded.Chats, stored.ChannelKeys);
            if (repair.Changed.Count > 0)
            {
                await chats.SaveManyAsync(repair.Changed, cancellationToken).ConfigureAwait(false);
            }

            set = repair.Set;
            repairDrops = repair.KeysDropped;
            leftOut = repair.LeftOut;
            ConfigurationLog.Repaired(logger, repairDrops, leftOut);
        }

        var keysDropped = triggersDropped + repairDrops;
        if (keysDropped > 0)
        {
            _ = activity.Record(ActivityKind.Warning, ActivityText.KeysDroppedAtLoad(keysDropped));
        }

        update.Publish(new ConfigurationSnapshot(stored, set) { NotLoadedCount = unreadable + leftOut });
        var count = set.Chats.Count;
        ConfigurationLog.Loaded(logger, count);
    }

    /// <summary>
    /// Walks the quick chats in sort order. Each one past the 200th, and each whose trigger clashes with an earlier one or
    /// with a chat key, loses its trigger and is turned off. The first 200 make the set; the rest are saved back but left
    /// out. <see cref="Repaired.KeysDropped"/> counts the quick chats in the set that lost their trigger.
    /// </summary>
    private static Repaired Repair(IReadOnlyList<QuickChat> stored, ChannelKeyBindings keys)
    {
        var set = QuickChatSet.Empty;
        List<QuickChat> changed = [];
        var keysDropped = 0;
        var leftOut = 0;
        foreach (var chat in stored.OrderBy(c => c.SortOrder))
        {
            var keep = set.Chats.Count < QuickChatSet.MaxCount;
            var clashes = chat.Trigger is { } trigger && set.TriggerConflict(trigger, chat.Id, keys) is not null;
            var repaired = !keep || clashes ? chat.WithoutTrigger().WithEnabled(false) : chat;
            if (repaired != chat)
            {
                changed.Add(repaired);
            }

            if (keep)
            {
                set = set.Save(repaired, keys).Value;
                if (clashes)
                {
                    keysDropped++;
                }
            }
            else
            {
                leftOut++;
            }
        }

        return new Repaired(set, changed, keysDropped, leftOut);
    }

    private sealed record Repaired(QuickChatSet Set, IReadOnlyList<QuickChat> Changed, int KeysDropped, int LeftOut);
}
