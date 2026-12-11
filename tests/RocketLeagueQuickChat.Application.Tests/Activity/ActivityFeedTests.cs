using Microsoft.Extensions.Time.Testing;
using RocketLeagueQuickChat.Application.Activity;
using RocketLeagueQuickChat.Application.Tests.Fakes;

namespace RocketLeagueQuickChat.Application.Tests.Activity;

public class ActivityFeedTests
{
    private readonly FakeTimeProvider time = new(new DateTimeOffset(2026, 6, 1, 12, 0, 0, TimeSpan.Zero));
    private readonly ListLogger<ActivityFeed> logger = new();

    [Fact]
    public void Entries_are_newest_first()
    {
        var feed = NewFeed();

        feed.Record(ActivityKind.Typed, "first");
        feed.Record(ActivityKind.Skipped, "second");
        feed.Record(ActivityKind.Stopped, "third");

        Assert.Equal(["third", "second", "first"], feed.Entries.Select(e => e.Text));
        Assert.Equal("third", feed.Latest?.Text);
    }

    [Fact]
    public void The_feed_keeps_only_the_latest_50()
    {
        var feed = NewFeed();

        for (var i = 1; i <= 60; i++)
        {
            feed.Record(ActivityKind.Typed, Text(i));
        }

        Assert.Equal(50, ActivityFeed.Capacity);
        Assert.Equal(Enumerable.Range(11, 50).Reverse().Select(Text), feed.Entries.Select(e => e.Text));
    }

    [Fact]
    public void Each_entry_is_stamped_with_the_clock()
    {
        var feed = NewFeed();

        var first = feed.Record(ActivityKind.Typed, "first");
        time.Advance(TimeSpan.FromSeconds(3));
        var second = feed.Record(ActivityKind.Warning, "second");

        Assert.Equal(new DateTimeOffset(2026, 6, 1, 12, 0, 0, TimeSpan.Zero), first.At);
        Assert.Equal(new DateTimeOffset(2026, 6, 1, 12, 0, 3, TimeSpan.Zero), second.At);
        Assert.Equal(ActivityKind.Warning, second.Kind);
    }

    [Fact]
    public void Recording_raises_Recorded_with_the_entry()
    {
        var feed = NewFeed();
        List<(object? Sender, ActivityEntry Entry)> raised = [];
        feed.Recorded += (sender, entry) => raised.Add((sender, entry));

        var recorded = feed.Record(ActivityKind.Skipped, "skipped");

        var (sender, entry) = Assert.Single(raised);
        Assert.Same(feed, sender);
        Assert.Same(recorded, entry);
        Assert.Same(recorded, feed.Latest);
    }

    [Fact]
    public void Latest_is_null_when_empty()
    {
        var feed = NewFeed();

        Assert.Null(feed.Latest);
        Assert.Empty(feed.Entries);
    }

    [Fact]
    public void Recording_from_many_threads_keeps_exactly_50()
    {
        const int threads = 8;
        const int perThread = 100;
        var feed = NewFeed();
        var raised = 0;
        feed.Recorded += (_, _) => Interlocked.Increment(ref raised);
        using var start = new ManualResetEventSlim();

        var workers = Enumerable.Range(0, threads)
            .Select(t => new Thread(() =>
            {
                start.Wait(TimeSpan.FromSeconds(10));
                for (var i = 0; i < perThread; i++)
                {
                    feed.Record(ActivityKind.Typed, $"{t}:{i}");
                }
            })
            {
                IsBackground = true,
            })
            .ToList();
        workers.ForEach(w => w.Start());
        start.Set();

        Assert.All(workers, w => Assert.True(w.Join(TimeSpan.FromSeconds(10)), "A recording thread didn't finish."));
        var entries = feed.Entries;
        Assert.Equal(ActivityFeed.Capacity, entries.Count);
        Assert.Equal(entries.Count, entries.Select(e => e.Text).Distinct().Count());
        Assert.Equal(threads * perThread, raised);
    }

    [Fact]
    public void Entries_is_a_snapshot_later_records_do_not_change()
    {
        var feed = NewFeed();
        feed.Record(ActivityKind.Typed, "first");

        var snapshot = feed.Entries;
        feed.Record(ActivityKind.Typed, "second");

        Assert.Equal("first", Assert.Single(snapshot).Text);
        Assert.Equal(2, feed.Entries.Count);
    }

    [Fact]
    public void A_throwing_handler_does_not_stop_the_record_or_the_other_handlers()
    {
        var feed = NewFeed();
        var later = 0;
        feed.Recorded += (_, _) => throw new InvalidOperationException("A subscriber's bug.");
        feed.Recorded += (_, _) => later++;

        var entry = feed.Record(ActivityKind.Typed, "typed");

        Assert.Same(entry, feed.Latest);
        Assert.Equal(1, later);
        var logged = Assert.Single(logger.Entries);
        Assert.Equal(1501, logged.EventId.Id);
        Assert.IsType<InvalidOperationException>(logged.Exception);
    }

    private static string Text(int i) => $"entry {i}";

    private ActivityFeed NewFeed() => new(time, logger);
}
