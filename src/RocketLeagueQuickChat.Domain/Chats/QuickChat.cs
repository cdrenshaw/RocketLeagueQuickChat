using System.Globalization;
using System.Text;
using RocketLeagueQuickChat.Domain.Common;
using RocketLeagueQuickChat.Domain.Keys;

namespace RocketLeagueQuickChat.Domain.Chats;

/// <summary>
/// One saved message: what to type, which chat to type it in, and the key that triggers it. The message is also its
/// label; there is no separate name. A quick chat with no trigger is kept but can't be typed.
/// </summary>
public sealed record QuickChat
{
    /// <summary>
    /// The longest message allowed. The game's chat box took more than 260 characters in testing, and a 95-character
    /// message posted whole. Where the game cuts off a posted message hasn't been measured yet; this should end up at
    /// or below that limit.
    /// </summary>
    public const int MaxMessageLength = 250;

    public const string MessageField = "Message";
    public const string ChannelField = "Channel";
    public const string TriggerField = "Trigger";

    private const int LabelLength = 40;

    // The one character besides a lone surrogate that String.Normalize refuses.
    private const char Noncharacter = '\uFFFE';

    private QuickChat(Guid id, string message, Channel channel, KeyChord? trigger, bool isEnabled, int sortOrder)
    {
        Id = id;
        Message = message;
        Channel = channel;
        Trigger = trigger;
        IsEnabled = isEnabled;
        SortOrder = sortOrder;
    }

    public Guid Id { get; }

    /// <summary>Trimmed and in Unicode normal form C, so each accented letter is one character.</summary>
    public string Message { get; }

    public Channel Channel { get; }

    public KeyChord? Trigger { get; }

    public bool IsEnabled { get; }

    /// <summary>Position in the player's list, lowest first.</summary>
    public int SortOrder { get; }

    /// <summary>The message, shortened for naming this quick chat inside another message.</summary>
    public string Label => Message.Length <= LabelLength ? Message : string.Concat(Message.AsSpan(0, LabelLength - 1), "…");

    public static Outcome<QuickChat> Create(Guid id, string message, Channel channel, KeyChord? trigger, bool isEnabled, int sortOrder)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(id, Guid.Empty);
        ArgumentOutOfRangeException.ThrowIfNegative(sortOrder);
        ArgumentNullException.ThrowIfNull(message);

        var text = TidyMessage(message);
        List<Problem> problems = [.. CheckMessage(text)];
        if (!Enum.IsDefined(channel))
        {
            problems.Add(new Problem(ChannelField, "Pick All, Team or Party chat."));
        }

        if (trigger is { } chord)
        {
            problems.AddRange(chord.CheckAsTrigger(TriggerField));
        }

        return Outcome.From<QuickChat>(problems, () => new(id, text, channel, trigger, isEnabled, sortOrder));
    }

    /// <summary>What's wrong with <paramref name="message"/> as typed, before trimming; empty when it can be saved.</summary>
    public static IReadOnlyList<Problem> CheckMessage(string message)
    {
        ArgumentNullException.ThrowIfNull(message);

        var text = TidyMessage(message);
        if (text.Length == 0)
        {
            return [new Problem(MessageField, "Type a message.")];
        }

        List<Problem> problems = [];
        if (text.Length > MaxMessageLength)
        {
            problems.Add(new Problem(MessageField, $"Keep it to {MaxMessageLength} characters or fewer."));
        }

        if (text.Any(IsInvisible))
        {
            problems.Add(new Problem(MessageField, "A message can't contain line breaks, tabs or invisible characters."));
        }

        if (text.Any(char.IsSurrogate))
        {
            problems.Add(new Problem(MessageField, "Emoji and similar symbols can't be typed into chat."));
        }

        return problems;
    }

    /// <summary>
    /// Trimmed and in composed form, so "é" typed either way is one character. Normalizing throws on a surrogate with no
    /// partner and on U+FFFE, so text with any surrogate or U+FFFE is left as it is: <see cref="CheckMessage"/> rejects it
    /// either way.
    /// </summary>
    public static string TidyMessage(string message)
    {
        ArgumentNullException.ThrowIfNull(message);

        var text = message.Trim();
        return text.Any(c => char.IsSurrogate(c) || c == Noncharacter) ? text : text.Normalize(NormalizationForm.FormC);
    }

    public QuickChat WithEnabled(bool isEnabled) => new(Id, Message, Channel, Trigger, isEnabled, SortOrder);

    public QuickChat WithoutTrigger() => new(Id, Message, Channel, null, IsEnabled, SortOrder);

    private static bool IsInvisible(char c) => c == Noncharacter || CharUnicodeInfo.GetUnicodeCategory(c)
        is UnicodeCategory.Control or UnicodeCategory.Format or UnicodeCategory.LineSeparator or UnicodeCategory.ParagraphSeparator;
}
