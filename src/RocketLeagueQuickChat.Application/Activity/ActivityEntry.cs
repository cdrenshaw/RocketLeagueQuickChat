namespace RocketLeagueQuickChat.Application.Activity;

/// <summary>One line of the activity feed. <see cref="At"/> is the feed clock's UTC time when it was recorded.</summary>
public sealed record ActivityEntry(DateTimeOffset At, ActivityKind Kind, string Text);
