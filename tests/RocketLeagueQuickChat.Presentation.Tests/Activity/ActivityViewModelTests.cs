using System.Globalization;
using RocketLeagueQuickChat.Application.Activity;
using RocketLeagueQuickChat.Presentation.Tests.TestSupport;

namespace RocketLeagueQuickChat.Presentation.Tests.Activity;

public sealed class ActivityViewModelTests
{
    [Fact]
    public async Task The_newest_comes_first()
    {
        using var app = await Harness.StartAsync();
        Assert.Null(app.Activity.Latest);

        Record(app, "one", "two");
        app.Ui.Run();
        Record(app, "three");
        app.Ui.Run();

        Assert.Equal(["three", "two", "one"], app.Activity.Lines.Select(l => l.Text));
        Assert.Equal("three", app.Activity.Latest!.Text);
    }

    [Fact]
    public async Task Lines_already_shown_stay_the_same_lines()
    {
        using var app = await Harness.StartAsync();
        Record(app, "one");
        app.Ui.Run();
        var first = app.Activity.Lines[0];

        // The same words at the same time: still a different line.
        Record(app, "one");
        app.Ui.Run();

        Assert.Equal(2, app.Activity.Lines.Count);
        Assert.Same(first, app.Activity.Lines[1]);
    }

    [Fact]
    public async Task It_keeps_no_more_than_the_feed_does()
    {
        using var app = await Harness.StartAsync();
        Record(app, "old");
        app.Ui.Run();

        Record(app, [.. Enumerable.Range(0, ActivityFeed.Capacity - 1).Select(i => i.ToString(CultureInfo.InvariantCulture))]);
        app.Ui.Run();
        Assert.Equal("old", app.Activity.Lines[^1].Text);

        Record(app, "new");
        app.Ui.Run();
        Assert.Equal(ActivityFeed.Capacity, app.Activity.Lines.Count);
        Assert.Equal("0", app.Activity.Lines[^1].Text);

        // More than a whole feed at once: nothing shown is in it any more.
        Record(app, [.. Enumerable.Repeat("again", ActivityFeed.Capacity + 5)]);
        app.Ui.Run();
        Assert.All(app.Activity.Lines, l => Assert.Equal("again", l.Text));
        Assert.Equal(ActivityFeed.Capacity, app.Activity.Lines.Count);
    }

    [Fact]
    public async Task Times_are_the_players_own()
    {
        using var app = await Harness.StartAsync();
        app.Time.SetLocalTimeZone(TimeZoneInfo.CreateCustomTimeZone("test", TimeSpan.FromHours(5), "test", "test"));

        Record(app, "one");
        app.Ui.Run();

        var expected = new DateTime(2026, 1, 2, 8, 4, 5, DateTimeKind.Unspecified).ToString("T", CultureInfo.CurrentCulture);
        Assert.Equal(expected, app.Activity.Latest!.Time);
    }

    private static void Record(Harness app, params string[] texts)
    {
        foreach (var text in texts)
        {
            _ = app.Feed.Record(ActivityKind.Typed, text);
        }
    }
}
