using System.Runtime.Versioning;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;
using RocketLeagueQuickChat.Infrastructure.Logging;
using RocketLeagueQuickChat.Infrastructure.Tests.Support;

namespace RocketLeagueQuickChat.Infrastructure.Tests.Logging;

public sealed class LogFileWriterTests
{
    private const string LimitLine = "2026-12-11 09:00:00.000 +00:00 WRN The log reached its daily size limit; later entries today are dropped.";

    // Room for one entry written by WriteEntries, but not for two.
    private const long NearlyFull = LogFileWriter.MaxFileBytes - 356;

    private readonly FakeTimeProvider time = new(new DateTimeOffset(2026, 12, 11, 9, 0, 0, TimeSpan.Zero));

    public LogFileWriterTests() => time.SetLocalTimeZone(TimeZoneInfo.Utc);

    [Fact]
    public void A_folder_that_cannot_be_written_loses_entries_and_says_so_once_writing_resumes()
    {
        using var folder = new TempFolder();
        var paths = new AppPaths(folder.Path);
        Directory.CreateDirectory(paths.DataFolder);
        File.WriteAllText(paths.LogsFolder, "a file where the folder should be");
        using (var writer = new LogFileWriter(paths.LogsFolder, []))
        {
            WriteEntries(writer, "lost", count: 2);
            Assert.Equal(2, writer.Lost);

            File.Delete(paths.LogsFolder);
            WriteEntries(writer, "written", count: 2);
            Assert.Equal(0, writer.Lost);
        }

        Assert.Equal(
            [
                "2026-12-11 09:00:00.000 +00:00 WRN 2 log entries were lost.",
                "2026-12-11 09:00:00.000 +00:00 INF C[1] written",
                "2026-12-11 09:00:00.000 +00:00 INF C[1] written",
            ],
            File.ReadAllLines(LogFile(paths, "20261211")));
    }

    [Fact]
    public void A_full_daily_file_stops_growing_and_says_so()
    {
        using var folder = new TempFolder();
        var paths = new AppPaths(folder.Path);
        var today = CreateNearlyFullFile(paths);
        using (var writer = new LogFileWriter(paths.LogsFolder, []))
        {
            WriteEntries(writer, "entry entry entry entry entry entry entry entry", count: 3);
            Assert.Equal(2, writer.Lost);

            time.Advance(TimeSpan.FromDays(1));
            WriteEntries(writer, "next day", count: 1);
            Assert.Equal(0, writer.Lost);
        }

        Assert.InRange(new FileInfo(today).Length, NearlyFull, LogFileWriter.MaxFileBytes);
        Assert.Equal(
            "2026-12-11 09:00:00.000 +00:00 INF C[1] entry entry entry entry entry entry entry entry" + Environment.NewLine
            + LimitLine + Environment.NewLine,
            File.ReadAllText(today).TrimStart('\0'));
        Assert.Equal(
            ["2026-12-12 09:00:00.000 +00:00 WRN 2 log entries were lost.", "2026-12-12 09:00:00.000 +00:00 INF C[1] next day"],
            File.ReadAllLines(LogFile(paths, "20261212")));
    }

    [Fact]
    public void A_file_filled_by_an_earlier_run_today_takes_no_more_entries()
    {
        using var folder = new TempFolder();
        var paths = new AppPaths(folder.Path);
        var today = CreateNearlyFullFile(paths);
        using (var earlier = new LogFileWriter(paths.LogsFolder, []))
        {
            WriteEntries(earlier, "entry entry entry entry entry entry entry entry", count: 2);
        }

        var filled = new FileInfo(today).Length;
        using (var writer = new LogFileWriter(paths.LogsFolder, []))
        {
            WriteEntries(writer, "x", count: 1);
            Assert.Equal(1, writer.Lost);
        }

        Assert.Equal(filled, new FileInfo(today).Length);
        Assert.EndsWith(LimitLine + Environment.NewLine, File.ReadAllText(today), StringComparison.Ordinal);
    }

    [Fact]
    [SupportedOSPlatform("windows")]
    public void Entries_the_disk_refuses_are_counted_and_reported()
    {
        using var folder = new TempFolder();
        var paths = new AppPaths(folder.Path);
        using (var writer = new LogFileWriter(paths.LogsFolder, []))
        {
            WriteEntries(writer, "first", count: 1);

            // Locking the whole range lets the file open but refuses every write, as a full disk does.
            using (var other = new FileStream(
                LogFile(paths, "20261211"), FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite | FileShare.Delete))
            {
                other.Lock(0, long.MaxValue);
                WriteEntries(writer, "refused", count: 3);
                Assert.Equal(3, writer.Lost);
                other.Unlock(0, long.MaxValue);
            }

            WriteEntries(writer, "last", count: 1);
            Assert.Equal(0, writer.Lost);
        }

        Assert.Equal(
            [
                "2026-12-11 09:00:00.000 +00:00 INF C[1] first",
                "2026-12-11 09:00:00.000 +00:00 WRN 3 log entries were lost.",
                "2026-12-11 09:00:00.000 +00:00 INF C[1] last",
            ],
            File.ReadAllLines(LogFile(paths, "20261211")));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_log_deleted_while_open_is_created_again(bool withFolder)
    {
        using var folder = new TempFolder();
        var paths = new AppPaths(folder.Path);
        using (var writer = new LogFileWriter(paths.LogsFolder, []))
        {
            WriteEntries(writer, "first", count: 1);
            if (withFolder)
            {
                Directory.Delete(paths.LogsFolder, recursive: true);
            }
            else
            {
                File.Delete(LogFile(paths, "20261211"));
            }

            WriteEntries(writer, "second", count: 1);
            Assert.Equal(0, writer.Lost);
        }

        Assert.Equal(["2026-12-11 09:00:00.000 +00:00 INF C[1] second"], File.ReadAllLines(LogFile(paths, "20261211")));
    }

    [Fact]
    public void Opening_a_days_file_prunes_the_old_ones()
    {
        using var folder = new TempFolder();
        var paths = new AppPaths(folder.Path);
        Directory.CreateDirectory(paths.LogsFolder);
        for (var day = 1; day <= 10; day++)
        {
            File.WriteAllText(LogFile(paths, $"202612{day:00}"), "");
        }

        using (var writer = new LogFileWriter(paths.LogsFolder, []))
        {
            WriteEntries(writer, "entry", count: 1);
        }

        Assert.Equal(
            Enumerable.Range(5, 7).Select(day => $"app-202612{day:00}.log"),
            Directory.EnumerateFiles(paths.LogsFolder).Select(path => Path.GetFileName(path)).Order(StringComparer.Ordinal));
    }

    private static string LogFile(AppPaths paths, string day) => Path.Combine(paths.LogsFolder, $"app-{day}.log");

    private static string CreateNearlyFullFile(AppPaths paths)
    {
        Directory.CreateDirectory(paths.LogsFolder);
        var path = LogFile(paths, "20261211");
        File.WriteAllBytes(path, new byte[NearlyFull]);
        return path;
    }

    private void WriteEntries(LogFileWriter writer, string message, int count)
    {
        for (var i = 0; i < count; i++)
        {
            writer.Write(new LogEntry(time.GetLocalNow(), LogLevel.Information, "C", 1, message, null), droppedBefore: 0);
        }
    }
}
