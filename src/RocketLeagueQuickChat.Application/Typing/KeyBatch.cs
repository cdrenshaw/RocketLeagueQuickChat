using System.Collections.Immutable;

namespace RocketLeagueQuickChat.Application.Typing;

/// <summary>One SendInput call, preceded by a wait. <see cref="TypingScript"/> checks every batch it's given.</summary>
public sealed class KeyBatch
{
    internal KeyBatch(KeyBatchKind kind, TimeSpan waitBefore, ImmutableArray<KeyEvent> events, bool endsWithEnter)
    {
        Kind = kind;
        WaitBefore = waitBefore;
        Events = events;
        EndsWithEnter = endsWithEnter;
    }

    public KeyBatchKind Kind { get; }

    /// <summary>0 for the chat key; the chat-open wait for the first text batch; the batch pause after that.</summary>
    public TimeSpan WaitBefore { get; }

    /// <summary>1 to <see cref="TypingLimits.MaxEventsPerBatch"/> events.</summary>
    public ImmutableArray<KeyEvent> Events { get; }

    /// <summary>Only the last batch: Enter down and Enter up are its final two events.</summary>
    public bool EndsWithEnter { get; }
}
