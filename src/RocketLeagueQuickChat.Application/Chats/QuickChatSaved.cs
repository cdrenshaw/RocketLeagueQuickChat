using RocketLeagueQuickChat.Domain.Chats;
using RocketLeagueQuickChat.Domain.Common;

namespace RocketLeagueQuickChat.Application.Chats;

/// <summary>
/// A quick chat as saved, with anything the player should know about it. The save stands whatever the warnings say;
/// each belongs beside its input.
/// </summary>
public sealed record QuickChatSaved(QuickChat Chat, IReadOnlyList<Problem> Warnings);
