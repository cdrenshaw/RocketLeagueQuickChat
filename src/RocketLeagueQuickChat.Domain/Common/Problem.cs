namespace RocketLeagueQuickChat.Domain.Common;

/// <summary>
/// One thing wrong with a value, worded for the person who entered it. <see cref="Field"/> names the input it belongs to,
/// so the UI can show the message beside it.
/// </summary>
public sealed record Problem(string Field, string Message);
