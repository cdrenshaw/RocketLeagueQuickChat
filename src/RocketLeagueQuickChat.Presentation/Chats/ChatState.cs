using RocketLeagueQuickChat.Domain.Chats;

namespace RocketLeagueQuickChat.Presentation.Chats;

/// <summary>
/// A quick chat and what stops it from working, in words, if anything does. Having no key is not a problem in words: the list
/// shows that in the key's place.
/// </summary>
public sealed record ChatState(QuickChat Chat, string? Problem)
{
    /// <summary>It would type if it's turned on.</summary>
    public bool CanWork => Chat.Trigger is not null && Problem is null;
}
