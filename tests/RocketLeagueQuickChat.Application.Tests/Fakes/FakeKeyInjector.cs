using RocketLeagueQuickChat.Application.Typing;

namespace RocketLeagueQuickChat.Application.Tests.Fakes;

/// <summary>
/// Records every Send with the time it went in, and keeps the keys its inserted events left down in
/// <see cref="DownKeys"/>, by mode and code. Each call takes the next plan from a queue (<see cref="InsertAll"/>,
/// <see cref="InsertOnly"/>, <see cref="Throw"/>); with the queue empty, every event goes in. <see cref="BeforeSend"/>
/// runs at the start of each call, with its index, after the executor's checks and before the events go in. Like the
/// real injector, it refuses an empty call, more than 64 events, or an extended key by scan code.
/// </summary>
internal sealed class FakeKeyInjector(TimeProvider time, CallLog? log = null) : IKeyInjector
{
    private readonly Lock gate = new();
    private readonly List<SentCall> calls = [];
    private readonly Queue<Plan> plans = new();
    private readonly HashSet<(KeySendMode Mode, ushort Code)> down = [];
    private int warmUpCount;

    /// <summary>Runs at the start of each Send with the call's index (0 for the first call).</summary>
    public Action<int>? BeforeSend { get; set; }

    public IReadOnlyList<SentCall> Calls
    {
        get
        {
            lock (gate)
            {
                return [.. calls];
            }
        }
    }

    /// <summary>The keys the inserted events left down, keyed by mode and code (scan code or virtual-key code).</summary>
    public IReadOnlyList<(KeySendMode Mode, ushort Code)> DownKeys
    {
        get
        {
            lock (gate)
            {
                return [.. down];
            }
        }
    }

    public int WarmUpCount => Volatile.Read(ref warmUpCount);

    /// <summary>The next call takes every event.</summary>
    public void InsertAll() => Enqueue(new Plan(int.MaxValue, null, 0));

    /// <summary>The next call takes only the first <paramref name="count"/> events.</summary>
    public void InsertOnly(int count) => Enqueue(new Plan(count, null, 0));

    /// <summary>The next call takes the first <paramref name="applied"/> events, then throws <paramref name="exception"/>.</summary>
    public void Throw(Exception exception, int applied = 0) => Enqueue(new Plan(0, exception, applied));

    public int Send(ReadOnlySpan<KeyEvent> events)
    {
        if (events.IsEmpty || events.Length > TypingLimits.MaxEventsPerSend)
        {
            throw new ArgumentException($"A call needs 1 to {TypingLimits.MaxEventsPerSend} events, not {events.Length}.", nameof(events));
        }

        foreach (var keyEvent in events)
        {
            if (keyEvent.Mode == KeySendMode.ScanCode && keyEvent.Key.IsExtended)
            {
                throw new ArgumentException("An extended key can't be sent by scan code.", nameof(events));
            }
        }

        int index;
        lock (gate)
        {
            index = calls.Count;
        }

        log?.Add($"Send({events.Length})");
        BeforeSend?.Invoke(index);

        var sent = events.ToArray();
        Plan plan;
        lock (gate)
        {
            plan = plans.Count > 0 ? plans.Dequeue() : new Plan(int.MaxValue, null, 0);
        }

        var inserted = Math.Min(plan.Exception is null ? plan.Count : plan.Applied, sent.Length);
        lock (gate)
        {
            calls.Add(new SentCall(index, sent, time.GetTimestamp(), inserted, plan.Exception is not null));
            foreach (var keyEvent in sent.AsSpan(0, inserted))
            {
                var id = (keyEvent.Mode, keyEvent.Mode == KeySendMode.ScanCode ? keyEvent.Key.ScanCode : keyEvent.Key.VirtualKey);
                if (keyEvent.IsKeyUp)
                {
                    down.Remove(id);
                }
                else
                {
                    down.Add(id);
                }
            }
        }

        if (plan.Exception is { } exception)
        {
            throw exception;
        }

        return inserted;
    }

    public void WarmUp() => Interlocked.Increment(ref warmUpCount);

    private void Enqueue(Plan plan)
    {
        lock (gate)
        {
            plans.Enqueue(plan);
        }
    }

    /// <summary>One Send: what was asked, when it went in, and how many of its events went in.</summary>
    public sealed record SentCall(int Index, IReadOnlyList<KeyEvent> Events, long Timestamp, int Inserted, bool Threw)
    {
        /// <summary>The events that went in: the first <see cref="Inserted"/>.</summary>
        public IEnumerable<KeyEvent> InsertedEvents => Events.Take(Inserted);
    }

    private readonly record struct Plan(int Count, Exception? Exception, int Applied);
}
