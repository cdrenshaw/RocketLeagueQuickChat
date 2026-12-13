using System.Globalization;
using RocketLeagueQuickChat.Application.Configuration;
using RocketLeagueQuickChat.Domain.Chats;
using RocketLeagueQuickChat.Domain.Keys;

namespace RocketLeagueQuickChat.Application.Exchange;

/// <summary>
/// Works out what importing an export file would do, item by item, without writing anything. The file's envelope was
/// checked when it was read; the only whole-file check here is the 200 limit. Every other problem is one item's result:
/// a bad chat name or message rejects the item, and a key that's taken, unknown or can't be a quick chat key
/// brings the quick chat in without it. It stays on, like an example or a copy without a key, so a key is all it needs.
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

            var (trigger, lostKey) = ReadTrigger(item.Trigger);
            var chat = QuickChat.Create(newId(), item.Message, channel, trigger, item.Enabled ?? true, set.NextSortOrder).Value;
            label = chat.Label;

            var duplicate = set.Chats.FirstOrDefault(c => SaysTheSame(c, chat) && c.Trigger == chat.Trigger);
            if (duplicate is null)
            {
                if (trigger is { } chord && set.TriggerConflict(chord, null, keys) is { } conflict)
                {
                    chat = chat.WithoutTrigger();
                    lostKey = conflict.Message;
                }

                // Without a key it adds nothing to one that says the same, whatever key that one has. Otherwise importing a file
                // twice would add another copy of everything the player has given a key since. Two in the same file, one of them
                // meant to have no key, both come in.
                if (chat.Trigger is null)
                {
                    duplicate = set.Chats.FirstOrDefault(
                        c => SaysTheSame(c, chat) && (lostKey is not null || existingIds.Contains(c.Id)));
                }
            }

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

            set = set.Save(chat, keys).Value;
            newChats.Add(chat);
            items.Add(new(
                number, label, lostKey is null ? ImportItemFate.Imported : ImportItemFate.ImportedWithoutKey, lostKey, chat.Id));
        }

        return new ImportPlan(mode, existing.Count, items, set, newChats);
    }

    private static bool SaysTheSame(QuickChat one, QuickChat other) =>
        one.Channel == other.Channel && string.Equals(one.Message, other.Message, StringComparison.Ordinal);

    /// <summary>
    /// The trigger, or none with a note saying why: blank means none and no note; an unknown key name or a chord that
    /// can't be a quick chat key gives a note. The note leaves out a name that nobody could read: a file can hold anything.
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
            return (null, name.Length > LabelLength || name.Any(char.IsControl)
                ? "RL Quick Chat doesn't recognize its key."
                : $"RL Quick Chat doesn't recognize the key \"{name}\".");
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
