using RocketLeagueQuickChat.Domain.Common;

namespace RocketLeagueQuickChat.Domain.Typing;

/// <summary>
/// A span of whole milliseconds to draw a delay from. The typing engine draws a fresh value for every key press, so no
/// two presses are forced to take the same time.
/// </summary>
public sealed record DelayRange
{
    /// <summary>One minute: far beyond any setting, but a bound on what a file can ask for.</summary>
    public const int CeilingMs = 60_000;

    private DelayRange(int minMs, int maxMs)
    {
        MinMs = minMs;
        MaxMs = maxMs;
    }

    public int MinMs { get; }

    public int MaxMs { get; }

    public static Outcome<DelayRange> Create(int minMs, int maxMs, string field = "")
    {
        List<Problem> problems = [];
        if (minMs < 0 || maxMs > CeilingMs)
        {
            problems.Add(new Problem(field, $"Use 0 to {CeilingMs} ms."));
        }
        else if (minMs > maxMs)
        {
            problems.Add(new Problem(field, "The minimum can't be more than the maximum."));
        }

        return Outcome.From<DelayRange>(problems, () => new(minMs, maxMs));
    }

    public override string ToString() => $"{MinMs}–{MaxMs} ms";
}
