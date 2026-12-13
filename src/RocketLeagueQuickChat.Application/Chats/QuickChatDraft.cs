using RocketLeagueQuickChat.Domain.Chats;
using RocketLeagueQuickChat.Domain.Keys;

namespace RocketLeagueQuickChat.Application.Chats;

/// <summary>
/// A quick chat as the editor holds it. <see cref="Id"/> is null for a new one. Whether it's on isn't part of it: that has
/// its own switch, which the player may use while the editor is open.
/// </summary>
public sealed record QuickChatDraft(Guid? Id, string Message, Channel Channel, KeyChord? Trigger);
