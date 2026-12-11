using RocketLeagueQuickChat.Domain.Chats;
using RocketLeagueQuickChat.Domain.Keys;

namespace RocketLeagueQuickChat.Application.Chats;

/// <summary>The examples a new player can add: "Jolly good" on F1 in All chat, and "Go for it!" on F2 in Team chat.</summary>
internal static class ExampleChats
{
    public static IReadOnlyList<(string Message, Channel Channel, KeyChord Trigger)> All { get; } =
    [
        ("Jolly good", Channel.All, new KeyChord(VirtualKeys.F1)),
        ("Go for it!", Channel.Team, new KeyChord(VirtualKeys.F1 + 1)),
    ];
}
