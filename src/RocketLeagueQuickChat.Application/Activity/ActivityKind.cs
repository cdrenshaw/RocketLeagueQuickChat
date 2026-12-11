namespace RocketLeagueQuickChat.Application.Activity;

/// <summary>What an activity entry reports.</summary>
public enum ActivityKind
{
    /// <summary>A quick chat was typed. Never "sent": the game may drop a message silently.</summary>
    Typed,

    /// <summary>A press typed nothing.</summary>
    Skipped,

    /// <summary>Typing started and stopped partway.</summary>
    Stopped,

    /// <summary>Something the player should know about, such as a key another app holds.</summary>
    Warning,
}
