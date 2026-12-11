namespace RocketLeagueQuickChat.Application.Typing;

/// <summary>
/// The dedicated typing thread. Work runs in the order it was queued, and every accepted item runs exactly once, even
/// while the thread is stopping. Non-blocking; never throws.
/// </summary>
public interface ITypingScheduler
{
    /// <summary>
    /// Queues <paramref name="work"/> to run on the typing thread. False only when the typing thread isn't running (not
    /// started, or stopping).
    /// </summary>
    bool TryStart(Action work);
}
