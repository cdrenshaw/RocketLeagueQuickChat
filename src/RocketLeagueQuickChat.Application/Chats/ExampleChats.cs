using RocketLeagueQuickChat.Domain.Chats;
using RocketLeagueQuickChat.Domain.Keys;

namespace RocketLeagueQuickChat.Application.Chats;

/// <summary>The examples a new player can add.</summary>
public static class ExampleChats
{
    public static IReadOnlyList<(string Message, Channel Channel, KeyChord Trigger)> All { get; } =
    [
        ("Problem.", Channel.All, new KeyChord(VirtualKeys.F1)),
        ("Oops, quick chat!", Channel.All, new KeyChord(VirtualKeys.F1 + 1)),
        ("Kobe!", Channel.All, new KeyChord(VirtualKeys.F1 + 2)),
        ("This is Fortnite!", Channel.All, new KeyChord(VirtualKeys.F1 + 3)),
        ("Spanish!", Channel.Team, new KeyChord(VirtualKeys.F1 + 4))
    ];
}
