using RocketLeagueQuickChat.Infrastructure.Logging;
using RocketLeagueQuickChat.Infrastructure.Tests.Support;

namespace RocketLeagueQuickChat.Infrastructure.Tests.Logging;

public sealed class LogRetentionTests
{
    private static readonly DateOnly Today = new(2026, 12, 11);

    [Fact]
    public void Only_the_seven_newest_daily_files_are_kept()
    {
        using var folder = new TempFolder();
        CreateFiles(
            folder.Path,
            "app-20261203.log", "app-20261204.log", "app-20261205.log", "app-20261206.log", "app-20261207.log",
            "app-20261208.log", "app-20261209.log", "app-20261210.log", "app-20261211.log", "app-garbage.log", "notes.txt");

        LogRetention.Prune(folder.Path, Today);

        Assert.Equal(
            [
                "app-20261205.log", "app-20261206.log", "app-20261207.log", "app-20261208.log", "app-20261209.log",
                "app-20261210.log", "app-20261211.log", "app-garbage.log", "notes.txt",
            ],
            FilesIn(folder.Path));
    }

    [Fact]
    public void A_file_dated_after_today_is_kept()
    {
        using var folder = new TempFolder();
        CreateFiles(
            folder.Path,
            "app-20261204.log", "app-20261205.log", "app-20261206.log", "app-20261207.log", "app-20261208.log",
            "app-20261209.log", "app-20261210.log", "app-20261211.log", "app-20261212.log");

        LogRetention.Prune(folder.Path, Today);

        // It isn't one of the seven either: those are the newest up to today.
        Assert.Equal(
            [
                "app-20261205.log", "app-20261206.log", "app-20261207.log", "app-20261208.log", "app-20261209.log",
                "app-20261210.log", "app-20261211.log", "app-20261212.log",
            ],
            FilesIn(folder.Path));
    }

    [Fact]
    public void A_file_that_cannot_be_deleted_does_not_keep_older_ones()
    {
        using var folder = new TempFolder();
        CreateFiles(folder.Path, [.. Enumerable.Range(1, 11).Select(day => $"app-202612{day:00}.log")]);

        // Another program has it open and doesn't share deleting.
        using (new FileStream(Path.Combine(folder.Path, "app-20261204.log"), FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
        {
            LogRetention.Prune(folder.Path, Today);
        }

        Assert.Equal(Enumerable.Range(4, 8).Select(day => $"app-202612{day:00}.log"), FilesIn(folder.Path));
    }

    private static void CreateFiles(string folder, params string[] names)
    {
        Directory.CreateDirectory(folder);
        foreach (var name in names)
        {
            File.WriteAllText(Path.Combine(folder, name), "");
        }
    }

    private static IEnumerable<string> FilesIn(string folder) =>
        Directory.EnumerateFiles(folder).Select(path => Path.GetFileName(path)).Order(StringComparer.Ordinal);
}
