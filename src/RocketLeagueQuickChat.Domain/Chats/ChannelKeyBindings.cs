using RocketLeagueQuickChat.Domain.Common;
using RocketLeagueQuickChat.Domain.Keys;

namespace RocketLeagueQuickChat.Domain.Chats;

/// <summary>
/// The keys that open each chat in Rocket League, as the player has them bound in the game. A chat key is a single key
/// with no modifiers. Party chat has no default: the game doesn't document one, so the player sets it once.
/// </summary>
public sealed record ChannelKeyBindings
{
    public const string AllField = "ChannelKeys.All";
    public const string TeamField = "ChannelKeys.Team";
    public const string PartyField = "ChannelKeys.Party";

    private ChannelKeyBindings(ushort all, ushort team, ushort? party)
    {
        All = all;
        Team = team;
        Party = party;
    }

    /// <summary>T for All chat and Y for Team chat, as the game ships; no Party key.</summary>
    public static ChannelKeyBindings Default { get; } = new(VirtualKeys.T, VirtualKeys.Y, null);

    public ushort All { get; }

    public ushort Team { get; }

    public ushort? Party { get; }

    public static Outcome<ChannelKeyBindings> Create(ushort all, ushort team, ushort? party)
    {
        List<Problem> problems = [.. Check(all, AllField), .. Check(team, TeamField)];
        if (party is { } partyKey)
        {
            problems.AddRange(Check(partyKey, PartyField));
        }

        if (team == all)
        {
            problems.Add(new Problem(TeamField, "All chat and Team chat can't use the same key."));
        }

        if (party == all)
        {
            problems.Add(new Problem(PartyField, "All chat and Party chat can't use the same key."));
        }
        else if (party == team)
        {
            problems.Add(new Problem(PartyField, "Team chat and Party chat can't use the same key."));
        }

        return Outcome.From<ChannelKeyBindings>(problems, () => new(all, team, party));
    }

    /// <summary>The key that opens <paramref name="channel"/>, or null when Party chat has no key yet.</summary>
    public ushort? KeyFor(Channel channel) => channel switch
    {
        Channel.All => All,
        Channel.Team => Team,
        Channel.Party => Party,
        _ => throw new ArgumentOutOfRangeException(nameof(channel), channel, null),
    };

    /// <summary>The chat <paramref name="key"/> opens, if any.</summary>
    public Channel? ChannelOf(ushort key) =>
        key == All ? Channel.All
        : key == Team ? Channel.Team
        : key == Party ? Channel.Party
        : null;

    public static string FieldFor(Channel channel) => channel switch
    {
        Channel.All => AllField,
        Channel.Team => TeamField,
        Channel.Party => PartyField,
        _ => throw new ArgumentOutOfRangeException(nameof(channel), channel, null),
    };

    private static IEnumerable<Problem> Check(ushort key, string field)
    {
        string? message = key switch
        {
            _ when !VirtualKeys.IsUsableKey(key) => "This key can't be used.",
            _ when VirtualKeys.IsModifier(key) => "A chat key can't be Shift, Ctrl, Alt or Windows.",
            VirtualKeys.CapsLock or VirtualKeys.NumLock or VirtualKeys.ScrollLock => "A chat key can't be a lock key.",
            VirtualKeys.PrintScreen or VirtualKeys.Pause => "Windows handles this key itself, so it can't open chat.",
            VirtualKeys.Enter => "RL Quick Chat presses Enter to send each message, so Enter can't open chat.",
            VirtualKeys.Escape => "RL Quick Chat presses Esc to close chat if typing stops, so Esc can't open chat.",
            VirtualKeys.End => "RL Quick Chat presses End to keep long messages in order, so End can't open chat.",
            _ => null,
        };

        if (message is not null)
        {
            yield return new Problem(field, message);
        }
    }
}
