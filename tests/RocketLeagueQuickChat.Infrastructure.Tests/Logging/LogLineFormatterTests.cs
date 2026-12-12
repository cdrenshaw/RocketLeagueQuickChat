using Microsoft.Extensions.Logging;
using RocketLeagueQuickChat.Infrastructure.Logging;

namespace RocketLeagueQuickChat.Infrastructure.Tests.Logging;

public sealed class LogLineFormatterTests
{
    private static readonly DateTimeOffset Nine = new(2026, 12, 11, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public void A_line_has_time_level_category_event_and_message()
    {
        var line = LogLineFormatter.Format(new LogEntry(Nine, LogLevel.Information, "Test.Category", 7, "entry", null), []);

        Assert.Equal("2026-12-11 09:00:00.000 +00:00 INF Test.Category[7] entry", line);
    }

    [Fact]
    public void An_exception_follows_on_the_next_lines()
    {
        var exception = new IOException("The disk is full", new TimeoutException("The drive didn't answer"));

        var line = LogLineFormatter.Format(new LogEntry(Nine, LogLevel.Warning, "Test.Category", 7, "entry", exception), []);

        Assert.Equal("2026-12-11 09:00:00.000 +00:00 WRN Test.Category[7] entry" + Environment.NewLine + exception, line);
        Assert.Contains("---> System.TimeoutException: The drive didn't answer", line, StringComparison.Ordinal);
    }

    [Fact]
    public void An_exception_whose_description_throws_is_named_by_its_type()
    {
        var line = LogLineFormatter.Format(new LogEntry(Nine, LogLevel.Error, "Test.Category", 7, "entry", new IndescribableException()), []);

        Assert.Equal(
            "2026-12-11 09:00:00.000 +00:00 ERR Test.Category[7] entry" + Environment.NewLine
            + typeof(IndescribableException).FullName + " (describing it failed with System.InvalidOperationException)",
            line);
    }

    [Fact]
    public void Profile_folders_are_written_as_variables()
    {
        var exception = new IOException(@"Could not find file 'C:\Profile\AppData\Roaming\RocketLeagueQuickChat\a' or 'c:\profile\b'");
        KeyValuePair<string, string>[] redactions =
        [
            KeyValuePair.Create(@"C:\Profile\AppData\Roaming", "%APPDATA%"),
            KeyValuePair.Create(@"C:\Profile", "%USERPROFILE%"),
        ];

        var line = LogLineFormatter.Format(new LogEntry(Nine, LogLevel.Error, "Test.Category", 7, @"Opening C:\PROFILE\c", exception), redactions);

        Assert.Contains(@"Opening %USERPROFILE%\c", line, StringComparison.Ordinal);
        Assert.Contains(@"'%APPDATA%\RocketLeagueQuickChat\a' or '%USERPROFILE%\b'", line, StringComparison.Ordinal);

        // The order above is the one the app uses: the longest folder first, so %APPDATA% wins over %USERPROFILE%.
        var current = LogLineFormatter.RedactionsForCurrentUser();
        Assert.Equal(current.OrderByDescending(r => r.Key.Length), current);
        Assert.Contains("%APPDATA%", current.Select(r => r.Value));
        Assert.Contains("%LOCALAPPDATA%", current.Select(r => r.Value));
        Assert.Contains("%USERPROFILE%", current.Select(r => r.Value));
    }

    private sealed class IndescribableException : Exception
    {
        public override string Message => throw new InvalidOperationException("no message");

        public override string ToString() => throw new InvalidOperationException("no text");
    }
}
