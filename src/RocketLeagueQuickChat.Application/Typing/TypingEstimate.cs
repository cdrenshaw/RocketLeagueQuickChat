using System.Globalization;

namespace RocketLeagueQuickChat.Application.Typing;

/// <summary>
/// How long a script takes to type: its waits plus <see cref="TypingLimits.EstimatedEventCost"/> per key event. ADR 0005
/// measured 0.3 to 1.7 ms per event inside SendInput.
/// </summary>
public static class TypingEstimate
{
    private const long TicksPerTenthOfASecond = TimeSpan.TicksPerMillisecond * 100;

    /// <summary>
    /// ChatOpenWait + BatchPause × (TextBatchCount − 1) + EstimatedEventCost × EventCount: the sum of the batches' waits,
    /// plus the events. Read it as <see cref="TypingScript.EstimatedDuration"/>.
    /// </summary>
    internal static TimeSpan For(TypingScript script)
    {
        ArgumentNullException.ThrowIfNull(script);

        var waits = TimeSpan.Zero;
        foreach (var batch in script.Batches)
        {
            waits += batch.WaitBefore;
        }

        return waits + (TypingLimits.EstimatedEventCost * script.EventCount);
    }

    /// <summary>"Takes about 0.1 s": rounded up to the next tenth of a second, at least 0.1, whatever the machine's culture.</summary>
    public static string Describe(TimeSpan estimate)
    {
        var tenths = Math.Max(1, (estimate.Ticks + TicksPerTenthOfASecond - 1) / TicksPerTenthOfASecond);
        return string.Create(CultureInfo.InvariantCulture, $"Takes about {tenths / 10}.{tenths % 10} s");
    }
}
