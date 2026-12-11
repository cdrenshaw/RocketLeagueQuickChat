namespace RocketLeagueQuickChat.Application.Engine;

/// <summary>
/// Whether a quick chat is being typed. Readable from any thread. <see cref="Changed"/> fires on the input or typing
/// thread: on the input thread when a run is claimed, or released without reaching the typing thread (the typing thread
/// refused it); on the typing thread when a run it took is released. Subscribers must not block.
/// </summary>
public interface ITypingStatus
{
    TypingRun? Current { get; }

    /// <summary><see cref="Current"/> is not null.</summary>
    bool IsTyping { get; }

    event EventHandler<TypingRun?>? Changed;
}
