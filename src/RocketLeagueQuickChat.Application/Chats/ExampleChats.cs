using RocketLeagueQuickChat.Domain.Chats;
using RocketLeagueQuickChat.Domain.Keys;

namespace RocketLeagueQuickChat.Application.Chats;

/// <summary>The examples a new player can add: "Problem." on F1 in All chat, and "Spanish!" on F2 in Team chat.</summary>
public static class ExampleChats
{
    public static IReadOnlyList<(string Message, Channel Channel, KeyChord Trigger)> All { get; } =
    [
        ("Problem.", Channel.All, new KeyChord(VirtualKeys.F1)),
        ("Spanish!", Channel.Team, new KeyChord(VirtualKeys.F1 + 1)),
    ];
}
