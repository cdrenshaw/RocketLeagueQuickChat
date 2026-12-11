using Microsoft.Extensions.Logging;

namespace RocketLeagueQuickChat.Application.Activity;

/// <summary>
/// The latest <see cref="Capacity"/> things the app did or skipped, newest first, in memory only. The only place message
/// labels appear; logs never carry message text. Recorded from any thread.
/// </summary>
public sealed class ActivityFeed(TimeProvider time, ILogger<ActivityFeed> logger)
{
    public const int Capacity = 50;

    private readonly Lock gate = new();
    private readonly ActivityEntry[] ring = new ActivityEntry[Capacity];
    private int next;
    private int count;

    /// <summary>
    /// Raised outside the lock, on the recording thread, after the entry is kept. Each handler is isolated: one that
    /// throws is logged, and the rest still run.
    /// </summary>
    public event EventHandler<ActivityEntry>? Recorded;

    /// <summary>Newest first: a copy taken under the lock, so later records don't change it.</summary>
    public IReadOnlyList<ActivityEntry> Entries
    {
        get
        {
            lock (gate)
            {
                var entries = new ActivityEntry[count];
                for (var i = 0; i < count; i++)
                {
                    entries[i] = ring[(next - 1 - i + Capacity) % Capacity];
                }

                return entries;
            }
        }
    }

    public ActivityEntry? Latest
    {
        get
        {
            lock (gate)
            {
                return count == 0 ? null : ring[(next - 1 + Capacity) % Capacity];
            }
        }
    }

    /// <summary>Keeps a new entry stamped with the clock's UTC time, dropping the oldest once the feed is full.</summary>
    public ActivityEntry Record(ActivityKind kind, string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        var entry = new ActivityEntry(time.GetUtcNow(), kind, text);
        lock (gate)
        {
            ring[next] = entry;
            next = (next + 1) % Capacity;
            if (count < Capacity)
            {
                count++;
            }
        }

        EventRaiser.Raise(Recorded, this, entry, OnHandlerFailed);
        return entry;
    }

    private void OnHandlerFailed(Exception exception) => ActivityLog.HandlerFailed(logger, exception);
}
