using RocketLeagueQuickChat.Domain.Chats;
using RocketLeagueQuickChat.Domain.Keys;

namespace RocketLeagueQuickChat.Application.Chats;

/// <summary>A quick chat as the editor holds it. <see cref="Id"/> is null for a new one.</summary>
public sealed record QuickChatDraft(Guid? Id, string Message, Channel Channel, KeyChord? Trigger, bool IsEnabled);
