namespace RocketLeagueQuickChat.Application.Engine;

/// <summary>
/// Whether a quick chat is being typed. Readable from any thread. <see cref="Changed"/> fires on the input thread when a
/// run is claimed and on the typing thread when it's released; subscribers must not block.
/// </summary>
public interface ITypingStatus
{
    TypingRun? Current { get; }

    /// <summary><see cref="Current"/> is not null.</summary>
    bool IsTyping { get; }

    event EventHandler<TypingRun?>? Changed;
}
