namespace RocketLeagueQuickChat.Application.Autostart;

/// <summary>Whether RL Quick Chat starts with Windows.</summary>
public enum AutostartState
{
    Off,
    On,

    /// <summary>The entry is there, but the player turned it off in Task Manager's startup apps.</summary>
    DisabledInTaskManager,
}
