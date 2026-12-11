using RocketLeagueQuickChat.Domain.Chats;

namespace RocketLeagueQuickChat.Application.Engine;

/// <summary>The quick chat being typed right now, for the status header and the tray.</summary>
public sealed record TypingRun(Guid ChatId, string Label, Channel Channel);
