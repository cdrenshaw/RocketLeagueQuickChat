namespace RocketLeagueQuickChat.Presentation.Chats;

/// <summary>Of the quick chats that are turned on, how many can work and how many can't as they are.</summary>
public readonly record struct ChatReadiness(int Ready, int NeedAttention);
