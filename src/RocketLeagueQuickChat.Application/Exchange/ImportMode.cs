namespace RocketLeagueQuickChat.Application.Exchange;

/// <summary>How an import treats the quick chats already there.</summary>
public enum ImportMode
{
    /// <summary>Keeps every quick chat and adds the new ones after them.</summary>
    Add,

    /// <summary>Replaces every quick chat with the ones from the file.</summary>
    Replace,
}
