using RocketLeagueQuickChat.Domain.Common;
using RocketLeagueQuickChat.Domain.Keys;

namespace RocketLeagueQuickChat.Domain.Chats;

/// <summary>
/// All the player's quick chats, in list order. Every trigger in the set is unique, and none is a plain chat key. The
/// chat keys live in settings, so each change passes them in, and changing the chat keys is checked against the set
/// with <see cref="CheckChannelKeys"/>: the rule holds from both sides.
/// </summary>
public sealed class QuickChatSet
{
    public const int MaxCount = 200;

    public const string ListField = "QuickChats";

    private QuickChatSet(IReadOnlyList<QuickChat> chats) => Chats = chats;

    public static QuickChatSet Empty { get; } = new([]);

    /// <summary>Ordered by <see cref="QuickChat.SortOrder"/>, then by id, as the repository lists them.</summary>
    public IReadOnlyList<QuickChat> Chats { get; }

    /// <summary>
    /// The sort order for a quick chat added at the end. It stops at the largest value instead of wrapping; ties are
    /// ordered by id.
    /// </summary>
    public int NextSortOrder => Chats.Count == 0 ? 0 : (int)Math.Min(Chats[^1].SortOrder + 1L, int.MaxValue);

    public static Outcome<QuickChatSet> Create(IEnumerable<QuickChat> chats, ChannelKeyBindings channelKeys)
    {
        ArgumentNullException.ThrowIfNull(chats);
        ArgumentNullException.ThrowIfNull(channelKeys);

        var list = chats.ToList();
        var duplicate = list.GroupBy(c => c.Id).FirstOrDefault(g => g.Count() > 1);
        if (duplicate is not null)
        {
            throw new ArgumentException($"Quick chat {duplicate.Key} appears more than once.", nameof(chats));
        }

        List<Problem> problems = [];
        if (list.Count > MaxCount)
        {
            problems.Add(TooMany());
        }

        var claimed = new Dictionary<KeyChord, QuickChat>();
        foreach (var chat in list)
        {
            if (chat.Trigger is not { } trigger)
            {
                continue;
            }

            if (claimed.TryGetValue(trigger, out var first))
            {
                problems.Add(UsedBy(trigger, first));
            }
            else
            {
                claimed.Add(trigger, chat);
                if (ChannelKeyClash(trigger, channelKeys) is { } clash)
                {
                    problems.Add(clash);
                }
            }
        }

        return Outcome.From<QuickChatSet>(problems, () => new(Ordered(list)));
    }

    public QuickChat? Find(Guid id) => Chats.FirstOrDefault(c => c.Id == id);

    public QuickChat? FindByTrigger(KeyChord trigger) => Chats.FirstOrDefault(c => c.Trigger == trigger);

    /// <summary>
    /// Why <paramref name="trigger"/> can't be added for the quick chat <paramref name="ignoring"/> (or a new one): another
    /// quick chat has it, or it's a plain chat key. Null when it's free.
    /// </summary>
    public Problem? TriggerConflict(KeyChord trigger, Guid? ignoring, ChannelKeyBindings channelKeys)
    {
        ArgumentNullException.ThrowIfNull(channelKeys);

        var owner = Chats.FirstOrDefault(c => c.Trigger == trigger && c.Id != ignoring);
        return owner is not null ? UsedBy(trigger, owner) : ChannelKeyClash(trigger, channelKeys);
    }

    /// <summary>Adds <paramref name="chat"/>, or replaces the quick chat with its id.</summary>
    public Outcome<QuickChatSet> Save(QuickChat chat, ChannelKeyBindings channelKeys)
    {
        ArgumentNullException.ThrowIfNull(chat);
        ArgumentNullException.ThrowIfNull(channelKeys);

        var replacing = Find(chat.Id) is not null;
        List<Problem> problems = [];
        if (!replacing && Chats.Count >= MaxCount)
        {
            problems.Add(TooMany());
        }

        if (chat.Trigger is { } trigger && TriggerConflict(trigger, chat.Id, channelKeys) is { } conflict)
        {
            problems.Add(conflict);
        }

        return Outcome.From<QuickChatSet>(
            problems,
            () => new(Ordered(replacing ? Chats.Select(c => c.Id == chat.Id ? chat : c) : Chats.Append(chat))));
    }

    public QuickChatSet Remove(Guid id) => Find(id) is null ? this : new([.. Chats.Where(c => c.Id != id)]);

    /// <summary>
    /// What stops <paramref name="channelKeys"/> from replacing the current chat keys: a quick chat triggered by one of
    /// the keys, pressed alone. Each problem is on the chat key's field.
    /// </summary>
    public IReadOnlyList<Problem> CheckChannelKeys(ChannelKeyBindings channelKeys)
    {
        ArgumentNullException.ThrowIfNull(channelKeys);

        List<Problem> problems = [];
        foreach (var channel in Enum.GetValues<Channel>())
        {
            if (channelKeys.KeyFor(channel) is { } key && FindByTrigger(new KeyChord(key)) is { } chat)
            {
                problems.Add(new Problem(
                    ChannelKeyBindings.FieldFor(channel),
                    $"The quick chat \"{chat.Label}\" uses {VirtualKeys.DisplayName(key)}. Give it a different key first."));
            }
        }

        return problems;
    }

    private static Problem TooMany() => new(ListField, $"You can have up to {MaxCount} quick chats.");

    private static Problem UsedBy(KeyChord trigger, QuickChat owner) =>
        new(QuickChat.TriggerField, $"{trigger.DisplayText} is already used by \"{owner.Label}\".");

    private static Problem? ChannelKeyClash(KeyChord trigger, ChannelKeyBindings channelKeys) =>
        trigger.Modifiers == KeyModifiers.None && channelKeys.ChannelOf(trigger.Key) is { } channel
            ? new Problem(QuickChat.TriggerField, $"{trigger.DisplayText} opens {channel} chat in Rocket League, so it can't also be a quick chat key.")
            : null;

    private static QuickChat[] Ordered(IEnumerable<QuickChat> chats) => [.. chats.OrderBy(c => c.SortOrder).ThenBy(c => c.Id)];
}
