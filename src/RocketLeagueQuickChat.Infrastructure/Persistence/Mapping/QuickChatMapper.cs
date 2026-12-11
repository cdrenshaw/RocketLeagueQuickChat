using RocketLeagueQuickChat.Domain.Chats;
using RocketLeagueQuickChat.Domain.Keys;

namespace RocketLeagueQuickChat.Infrastructure.Persistence.Mapping;

/// <summary>Maps quick chats to rows and back. Reading never throws for row content.</summary>
internal static class QuickChatMapper
{
    public static QuickChatRow ToRow(QuickChat chat)
    {
        ArgumentNullException.ThrowIfNull(chat);
        var row = new QuickChatRow { Id = StoredCodes.IdText(chat.Id) };
        CopyTo(chat, row);
        return row;
    }

    /// <summary>Copies everything but the id.</summary>
    public static void CopyTo(QuickChat chat, QuickChatRow row)
    {
        ArgumentNullException.ThrowIfNull(chat);
        ArgumentNullException.ThrowIfNull(row);
        row.Message = chat.Message;
        row.Channel = StoredCodes.ChannelCode(chat.Channel);
        row.Trigger = chat.Trigger?.Pack();
        row.IsEnabled = chat.IsEnabled;
        row.SortOrder = chat.SortOrder;
    }

    public static Stored FromRow(QuickChatRow row)
    {
        ArgumentNullException.ThrowIfNull(row);
        if (!StoredCodes.TryReadId(row.Id, out var id)
            || StoredCodes.ChannelFrom(row.Channel) is not { } channel
            || row.SortOrder is < 0 or > int.MaxValue
            || QuickChat.CheckMessage(row.Message).Count > 0)
        {
            return Stored.Unreadable;
        }

        KeyChord? trigger = null;
        var dropped = false;
        if (row.Trigger is { } packed)
        {
            if (KeyChord.TryUnpack(packed, out var chord) && chord.CheckAsTrigger(QuickChat.TriggerField).Count == 0)
            {
                trigger = chord;
            }
            else
            {
                dropped = true;
            }
        }

        // Defensive: a rule the checks above don't cover still can't make reading throw.
        var outcome = QuickChat.Create(id, row.Message, channel, trigger, row.IsEnabled, (int)row.SortOrder);
        return outcome.IsValid ? new Stored(outcome.Value, dropped) : Stored.Unreadable;
    }

    /// <summary>What one row became: a quick chat, perhaps without its stored trigger, or nothing when it's unreadable.</summary>
    internal readonly record struct Stored(QuickChat? Chat, bool TriggerDropped)
    {
        public static Stored Unreadable => default;
    }
}
