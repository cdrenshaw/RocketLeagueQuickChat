namespace RocketLeagueQuickChat.Application.Typing;

/// <summary>
/// A blocking wait accurate to well under a millisecond, used on the typing thread. It registers no
/// <see cref="CancellationToken"/> callbacks, and it never throws <see cref="OperationCanceledException"/>.
/// </summary>
public interface IPreciseDelay
{
    /// <summary>
    /// Blocks the calling thread for <paramref name="duration"/>. True when the time elapsed; false when the token was, or
    /// became, cancelled, returning at once. Zero returns true at once unless the token is already cancelled. Throws
    /// <see cref="ArgumentOutOfRangeException"/> for a negative duration.
    /// </summary>
    bool Wait(TimeSpan duration, CancellationToken cancellationToken);
}
