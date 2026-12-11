using System.Globalization;
using RocketLeagueQuickChat.Application.Configuration;
using RocketLeagueQuickChat.Domain.Chats;
using RocketLeagueQuickChat.Domain.Keys;

namespace RocketLeagueQuickChat.Application.Exchange;

/// <summary>
/// Works out what importing an export file would do, item by item, without writing anything. The file's envelope was
/// checked when it was read; the only whole-file check here is the 200 limit. Every other problem is one item's result:
/// a bad chat name or message rejects the item, and a key that's taken, unknown or can't be a trigger brings the quick
/// chat in without it and turned off.
/// </summary>
internal static class ImportPlanner
{
    private const int LabelLength = 40;

    public static ImportPlan Plan(ExchangeDocument document, ConfigurationSnapshot current, ImportMode mode, Func<Guid> newId)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(current);
        ArgumentNullException.ThrowIfNull(newId);
        if (!Enum.IsDefined(mode))
        {
            throw new ArgumentOutOfRangeException(nameof(mode), mode, null);
        }

        if (document.QuickChats.Count > ExchangeFormat.MaxQuickChats)
        {
            throw new UserFacingException(ExchangeFormat.TooManyMessage);
        }

        var adding = mode == ImportMode.Add;
        var keys = current.Settings.ChannelKeys;
        var existing = current.Chats.Chats;
        var set = adding ? current.Chats : QuickChatSet.Empty;
        var sortOrder = adding && existing.Count > 0 ? existing.Max(c => c.SortOrder) + 1 : 0;
        var existingIds = adding ? existing.Select(c => c.Id).ToHashSet() : [];
        List<QuickChat> newChats = [];
        List<ImportItemResult> items = [];

        for (var i = 0; i < document.QuickChats.Count; i++)
        {
            var number = i + 1;
            var item = document.QuickChats[i];
            var label = LabelFor(item.Message, number);

            if (!ExchangeFormat.TryParseChannel(item.Channel, out var channel))
            {
                items.Add(new(number, label, ImportItemFate.Rejected, "Its chat must be all, team or party.", null));
                continue;
            }

            if (string.IsNullOrWhiteSpace(item.Message))
            {
                items.Add(new(number, label, ImportItemFate.Rejected, "It has no message.", null));
                continue;
            }

            var messageProblems = QuickChat.CheckMessage(item.Message);
            if (messageProblems.Count > 0)
            {
                items.Add(new(number, label, ImportItemFate.Rejected, string.Join(" ", messageProblems.Select(p => p.Message)), null));
                continue;
            }

            var (trigger, note) = ReadTrigger(item.Trigger);
            var chat = QuickChat.Create(newId(), item.Message, channel, trigger, item.Enabled ?? true, sortOrder).Value;
            label = chat.Label;

            var duplicate = set.Chats.FirstOrDefault(c =>
                c.Channel == chat.Channel && c.Trigger == chat.Trigger && string.Equals(c.Message, chat.Message, StringComparison.Ordinal));
            if (duplicate is not null)
            {
                var reason = existingIds.Contains(duplicate.Id) ? "Already in your quick chats." : "Appears earlier in this file.";
                items.Add(new(number, label, ImportItemFate.Duplicate, reason, null));
                continue;
            }

            if (set.Chats.Count >= QuickChatSet.MaxCount)
            {
                items.Add(new(
                    number,
                    label,
                    ImportItemFate.Rejected,
                    string.Create(CultureInfo.InvariantCulture, $"You can have up to {QuickChatSet.MaxCount} quick chats."),
                    null));
                continue;
            }

            ImportItemFate fate;
            string? why;
            if (trigger is { } chord && set.TriggerConflict(chord, null, keys) is { } conflict)
            {
                chat = chat.WithoutTrigger().WithEnabled(false);
                (fate, why) = (ImportItemFate.ImportedWithoutKey, conflict.Message);
            }
            else if (note is not null)
            {
                chat = chat.WithEnabled(false);
                (fate, why) = (ImportItemFate.ImportedWithoutKey, note);
            }
            else
            {
                (fate, why) = (ImportItemFate.Imported, null);
            }

            set = set.Save(chat, keys).Value;
            newChats.Add(chat);
            sortOrder++;
            items.Add(new(number, label, fate, why, chat.Id));
        }

        return new ImportPlan(mode, existing.Count, items, set, newChats);
    }

    /// <summary>
    /// The trigger, or none with a note saying why: blank means none and no note; an unknown key name or a chord that
    /// can't be a trigger gives a note.
    /// </summary>
    private static (KeyChord? Trigger, string? Note) ReadTrigger(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return (null, null);
        }

        var name = text.Trim();
        if (!KeyChord.TryParse(name, out var chord))
        {
            return (null, $"RL Quick Chat doesn't recognize the key \"{name}\".");
        }

        var problems = chord.CheckAsTrigger(QuickChat.TriggerField);
        return problems.Count > 0 ? (null, problems[0].Message) : (chord, null);
    }

    /// <summary>The tidied message shortened like <see cref="QuickChat.Label"/>, or "Item n" when there's no message.</summary>
    private static string LabelFor(string? message, int number)
    {
        var text = message is null ? "" : QuickChat.TidyMessage(message);
        if (text.Length == 0)
        {
            return string.Create(CultureInfo.InvariantCulture, $"Item {number}");
        }

        return text.Length <= LabelLength ? text : string.Concat(text.AsSpan(0, LabelLength - 1), "…");
    }
}
