using RocketLeagueQuickChat.Domain.Chats;

namespace RocketLeagueQuickChat.Application.Chats;

/// <summary>
/// What <see cref="IQuickChatRepository.ListAsync"/> could load. <see cref="Unreadable"/>: rows skipped because their
/// message breaks a current rule or a stored value can't belong to a quick chat (an id not stored as a Guid, an unknown
/// chat or a sort order out of range). <see cref="TriggersDropped"/>: rows loaded without their trigger because it failed
/// to unpack or breaks a current rule.
/// </summary>
public sealed record StoredQuickChats(IReadOnlyList<QuickChat> Chats, int Unreadable, int TriggersDropped);
