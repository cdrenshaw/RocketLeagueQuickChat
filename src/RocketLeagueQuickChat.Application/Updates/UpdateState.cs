namespace RocketLeagueQuickChat.Application.Updates;

/// <summary>Updates as the Settings page shows them.</summary>
/// <param name="Status">Where updates stand.</param>
/// <param name="ReadyVersion">The version waiting to be installed, if any. A check may run while one waits.</param>
public sealed record UpdateState(UpdateStatus Status, string? ReadyVersion);
