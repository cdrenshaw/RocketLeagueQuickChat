using RocketLeagueQuickChat.Application.Input;
using RocketLeagueQuickChat.Application.Typing;
using RocketLeagueQuickChat.Domain.Chats;
using RocketLeagueQuickChat.Domain.Typing;

namespace RocketLeagueQuickChat.Application.Engine;

/// <summary>
/// One claimed typing run, with its own cancellation. A lock guards the source, so a cancel from the input thread never
/// reaches a disposed source, and the first reason given wins.
/// </summary>
internal sealed class TypingRunHandle : IDisposable
{
    private readonly Lock gate = new();
    private readonly CancellationTokenSource cancellation = new();
    private TypingStop? cancelReason;
    private bool disposed;

    public TypingRunHandle(QuickChat chat, ushort chatKey, TypingSettings typing, ForegroundWindow target, HotkeyPress press)
    {
        Chat = chat;
        ChatKey = chatKey;
        Typing = typing;
        Target = target;
        Press = press;

        // Taken now: the source's Token property throws once the source is disposed, the token itself doesn't.
        Token = cancellation.Token;
    }

    public QuickChat Chat { get; }

    public ushort ChatKey { get; }

    public TypingSettings Typing { get; }

    public ForegroundWindow Target { get; }

    public HotkeyPress Press { get; }

    public CancellationToken Token { get; }

    /// <summary>Why the run was cancelled; the first reason given wins. Null when it wasn't.</summary>
    public TypingStop? CancelReason
    {
        get
        {
            lock (gate)
            {
                return cancelReason;
            }
        }
    }

    /// <summary>Cancels the run, keeping the first reason. Does nothing once disposed.</summary>
    public void Cancel(TypingStop reason)
    {
        lock (gate)
        {
            if (disposed)
            {
                return;
            }

            cancelReason ??= reason;
            cancellation.Cancel();
        }
    }

    public void Dispose()
    {
        lock (gate)
        {
            if (disposed)
            {
                return;
            }

            disposed = true;
            cancellation.Dispose();
        }
    }
}
