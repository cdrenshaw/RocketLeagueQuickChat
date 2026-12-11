namespace RocketLeagueQuickChat.Application.Tests.Fakes;

/// <summary>
/// One ordered record of what the fakes were asked to do, shared between them so a test can check the order across
/// ports: "SuspendColliding", "Send(17)", "Wait(150)", "IsInFront", "LayoutFor(7)", "ResumeSuspended". Thread-safe.
/// </summary>
internal sealed class CallLog
{
    private readonly Lock gate = new();
    private readonly List<string> entries = [];

    public IReadOnlyList<string> Entries
    {
        get
        {
            lock (gate)
            {
                return [.. entries];
            }
        }
    }

    public void Add(string entry)
    {
        lock (gate)
        {
            entries.Add(entry);
        }
    }

    public void Clear()
    {
        lock (gate)
        {
            entries.Clear();
        }
    }

    /// <summary>The index of the first entry starting with <paramref name="prefix"/>, or -1.</summary>
    public int IndexOf(string prefix)
    {
        lock (gate)
        {
            return entries.FindIndex(e => e.StartsWith(prefix, StringComparison.Ordinal));
        }
    }

    /// <summary>The index of the last entry starting with <paramref name="prefix"/>, or -1.</summary>
    public int LastIndexOf(string prefix)
    {
        lock (gate)
        {
            return entries.FindLastIndex(e => e.StartsWith(prefix, StringComparison.Ordinal));
        }
    }

    /// <summary>The entries starting with any of <paramref name="prefixes"/>, in order.</summary>
    public IReadOnlyList<string> Only(params string[] prefixes)
    {
        lock (gate)
        {
            return [.. entries.Where(e => prefixes.Any(p => e.StartsWith(p, StringComparison.Ordinal)))];
        }
    }
}
