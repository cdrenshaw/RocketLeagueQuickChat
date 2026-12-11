namespace RocketLeagueQuickChat.Application.Updates;

/// <summary>
/// Updates as the Settings page shows them. <see cref="ReadyVersion"/> is the update waiting to be installed, if any.
/// <see cref="CanRestartToUpdate"/>: an update is ready and no quick chat is being typed.
/// </summary>
public sealed record UpdateState(UpdateStatus Status, string CurrentVersion, string? ReadyVersion, bool CanRestartToUpdate);
