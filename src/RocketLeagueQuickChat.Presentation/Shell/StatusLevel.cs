namespace RocketLeagueQuickChat.Presentation.Shell;

/// <summary>How the header's state looks. The words always say it too.</summary>
public enum StatusLevel
{
    /// <summary>Keys are working right now.</summary>
    Active,

    /// <summary>All is well, and nothing is listening at the moment.</summary>
    Idle,

    /// <summary>The player turned quick chats off.</summary>
    Paused,

    /// <summary>The player has something to do before a key works.</summary>
    Attention,

    /// <summary>Keys work in more places than usual.</summary>
    Caution,

    /// <summary>Broken.</summary>
    Problem,
}
