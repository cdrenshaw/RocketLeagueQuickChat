namespace RocketLeagueQuickChat.Application.Typing;

/// <summary>
/// The fixed limits of typing (ADR 0005). Declaration order matters: <see cref="MaxStartDelay"/> is computed from the
/// two fields above it.
/// </summary>
public static class TypingLimits
{
    /// <summary>The most key events in one batch: the game keeps only the last ~64 events of one SendInput call.</summary>
    public const int MaxEventsPerBatch = 56;

    /// <summary>The injector's hard limit for one call; more is a programming error.</summary>
    public const int MaxEventsPerSend = 64;

    public static readonly TimeSpan ModifierPollInterval = TimeSpan.FromMilliseconds(1);

    public static readonly TimeSpan ModifierReleaseTimeout = TimeSpan.FromMilliseconds(1000);

    /// <summary>
    /// The most a batch may start later than planned, measured from the start of the previous Send (a stall or a sleep).
    /// </summary>
    public static readonly TimeSpan StallLimit = TimeSpan.FromMilliseconds(250);

    public static readonly TimeSpan SuspendConfirmTimeout = TimeSpan.FromMilliseconds(200);

    /// <summary>
    /// The oldest a press may be when phase A starts, before the wait for held keys (which may take up to
    /// <see cref="ModifierReleaseTimeout"/> more): <see cref="SuspendConfirmTimeout"/> + <see cref="StallLimit"/>.
    /// </summary>
    public static readonly TimeSpan MaxStartDelay = SuspendConfirmTimeout + StallLimit;

    public static readonly TimeSpan Settle = TimeSpan.FromMilliseconds(150);

    /// <summary>What one key event is estimated to cost inside SendInput, for the editor's estimate.</summary>
    public static readonly TimeSpan EstimatedEventCost = TimeSpan.FromMilliseconds(1);
}
