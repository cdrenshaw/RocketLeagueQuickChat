using RocketLeagueQuickChat.Application.Typing;

namespace RocketLeagueQuickChat.Application.Tests.Fakes;

/// <summary>Always returns one layout, recording the thread ids asked for ("LayoutFor(7)" in the call log).</summary>
internal sealed class FakeKeyboardLayoutMapper(IKeyLayout layout, CallLog? log = null) : IKeyboardLayoutMapper
{
    private readonly Lock gate = new();
    private readonly List<uint> threadIds = [];

    /// <summary>Makes <see cref="LayoutFor"/> throw, as a layout bug would.</summary>
    public bool ThrowOnLayoutFor { get; set; }

    public IReadOnlyList<uint> ThreadIds
    {
        get
        {
            lock (gate)
            {
                return [.. threadIds];
            }
        }
    }

    public void Clear()
    {
        lock (gate)
        {
            threadIds.Clear();
        }
    }

    public IKeyLayout LayoutFor(uint threadId)
    {
        log?.Add($"LayoutFor({threadId})");
        lock (gate)
        {
            threadIds.Add(threadId);
        }

        return ThrowOnLayoutFor ? throw new InvalidOperationException("The layout couldn't be read.") : layout;
    }
}
