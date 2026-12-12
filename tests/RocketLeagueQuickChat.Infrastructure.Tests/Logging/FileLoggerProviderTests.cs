using System.Diagnostics;
using System.Text;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;
using RocketLeagueQuickChat.Infrastructure.Logging;
using RocketLeagueQuickChat.Infrastructure.Tests.Support;

namespace RocketLeagueQuickChat.Infrastructure.Tests.Logging;

public sealed class FileLoggerProviderTests : IDisposable
{
    private readonly TempFolder folder = new();
    private readonly FakeTimeProvider time = new(new DateTimeOffset(2026, 12, 11, 9, 0, 0, TimeSpan.Zero));
    private readonly AppPaths paths;

    public FileLoggerProviderTests()
    {
        paths = new AppPaths(folder.Path);
        time.SetLocalTimeZone(TimeZoneInfo.Utc);
    }

    public void Dispose() => folder.Dispose();

    [Fact]
    public void Logging_returns_without_touching_the_disk()
    {
        using var provider = CreateProvider(startWriter: false);

        var started = Stopwatch.GetTimestamp();
        Write(provider, LogLevel.Information, "entry");
        Write(provider, LogLevel.Error, "failed", new IOException("The disk is full"));
        var elapsed = Stopwatch.GetElapsedTime(started);

        // Nothing writes these entries, so a call that waited for its line would take the whole timeout.
        Assert.True(elapsed < FileLoggerProvider.CriticalWaitTimeout, $"The two entries took {elapsed}.");
        Assert.False(Directory.Exists(paths.LogsFolder));
    }

    [Fact]
    public void Nothing_is_written_on_the_thread_that_logs()
    {
        var exceptions = Enumerable.Range(0, 50).Select(_ => new ThreadRecordingException()).ToList();
        Thread thread;
        using (var provider = CreateProvider(capacity: 100))
        {
            // A thread of its own: a synchronization context on the test's thread could hide the fault.
            thread = new Thread(() =>
            {
                foreach (var exception in exceptions)
                {
                    Write(provider, LogLevel.Error, "failed", exception);
                    Thread.Sleep(2);                             // lets the writer go back to waiting for the next entry
                }
            });
            thread.Start();
            thread.Join();
        }

        Assert.All(exceptions, e => Assert.NotNull(e.DescribedOn));
        Assert.All(exceptions, e => Assert.NotSame(thread, e.DescribedOn));
    }

    [Fact]
    public void The_apps_own_log_hides_the_profile_folder()
    {
        using (var provider = new FileLoggerProvider(paths, time))
        {
            Write(provider, LogLevel.Information, Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "x"));
        }

        Assert.Equal([@"2026-12-11 09:00:00.000 +00:00 INF Test[7] %USERPROFILE%\x"], ReadLines());
    }

    [Fact]
    public void When_the_queue_is_full_entries_are_dropped_and_the_file_says_how_many()
    {
        using (var provider = CreateProvider(startWriter: false, capacity: 2))
        {
            for (var i = 0; i < 5; i++)
            {
                Write(provider, LogLevel.Information, $"entry {i}");
            }

            provider.StartWriter();
        }

        Assert.Equal(
            [
                "2026-12-11 09:00:00.000 +00:00 WRN 3 log entries were lost.",
                "2026-12-11 09:00:00.000 +00:00 INF Test[7] entry 0",
                "2026-12-11 09:00:00.000 +00:00 INF Test[7] entry 1",
            ],
            ReadLines());
    }

    [Fact]
    public void Disposing_writes_every_queued_entry()
    {
        using (var provider = CreateProvider(startWriter: false, capacity: 100))
        {
            for (var i = 0; i < 100; i++)
            {
                Write(provider, LogLevel.Information, $"café {i}");
            }

            provider.StartWriter();
        }

        Assert.Equal(Enumerable.Range(0, 100).Select(i => $"2026-12-11 09:00:00.000 +00:00 INF Test[7] café {i}"), ReadLines());
        Assert.False(File.ReadAllBytes(LogFile("20261211")).AsSpan().StartsWith(Encoding.UTF8.Preamble));
    }

    [Fact]
    public void Entries_below_Information_are_ignored()
    {
        using (var provider = CreateProvider())
        {
            var logger = provider.CreateLogger("Test");
            Assert.False(logger.IsEnabled(LogLevel.Trace));
            Assert.False(logger.IsEnabled(LogLevel.Debug));
            Assert.True(logger.IsEnabled(LogLevel.Information));
            Assert.True(logger.IsEnabled(LogLevel.Critical));
            Assert.False(logger.IsEnabled(LogLevel.None));

            Write(provider, LogLevel.Trace, "trace");
            Write(provider, LogLevel.Debug, "debug");
            Write(provider, LogLevel.None, "none");
            Write(provider, LogLevel.Information, "information");
        }

        Assert.Equal(["2026-12-11 09:00:00.000 +00:00 INF Test[7] information"], ReadLines());
    }

    [Fact]
    public void Each_local_day_gets_its_own_file()
    {
        // Eight hours behind UTC, where both entries fall on 12 December: only local time puts them on different days.
        time.SetLocalTimeZone(TimeZoneInfo.CreateCustomTimeZone("Test", TimeSpan.FromHours(-8), "Test", "Test"));
        time.SetUtcNow(new DateTimeOffset(2026, 12, 12, 7, 59, 59, TimeSpan.Zero));
        using (var provider = CreateProvider())
        {
            Write(provider, LogLevel.Information, "before midnight");
            time.Advance(TimeSpan.FromSeconds(1));
            Write(provider, LogLevel.Information, "after midnight");
        }

        Assert.Equal(["2026-12-11 23:59:59.000 -08:00 INF Test[7] before midnight"], ReadLines("20261211"));
        Assert.Equal(["2026-12-12 00:00:00.000 -08:00 INF Test[7] after midnight"], ReadLines("20261212"));
    }

    [Fact]
    public void Logging_after_dispose_does_nothing()
    {
        var provider = CreateProvider();
        Write(provider, LogLevel.Information, "before");
        provider.Dispose();

        Write(provider, LogLevel.Information, "after");
        var started = Stopwatch.GetTimestamp();
        Write(provider, LogLevel.Critical, "crashed");
        var elapsed = Stopwatch.GetElapsedTime(started);

        // An entry that had been queued would have waited the whole timeout, because nothing writes it any more.
        Assert.True(elapsed < FileLoggerProvider.CriticalWaitTimeout, $"The critical entry took {elapsed}.");
        Assert.Equal(["2026-12-11 09:00:00.000 +00:00 INF Test[7] before"], ReadLines());
    }

    [Fact]
    public void A_critical_entry_is_in_the_file_when_Log_returns()
    {
        using var provider = CreateProvider();

        Write(provider, LogLevel.Critical, "crashed");

        Assert.Equal(["2026-12-11 09:00:00.000 +00:00 CRT Test[7] crashed"], ReadLines());
    }

    [Fact]
    public void A_critical_entry_nothing_writes_waits_only_the_timeout()
    {
        using var provider = CreateProvider(startWriter: false);
        var thread = new Thread(() => Write(provider, LogLevel.Critical, "crashed")) { IsBackground = true };

        thread.Start();

        Assert.True(thread.Join(FileLoggerProvider.CriticalWaitTimeout + TimeSpan.FromSeconds(10)));
    }

    [Fact]
    public void An_exception_whose_description_throws_costs_nothing_on_the_calling_thread()
    {
        var exception = new IndescribableException();
        using (var provider = CreateProvider(startWriter: false))
        {
            Write(provider, LogLevel.Error, "failed", exception);
            Assert.Equal(0, exception.Descriptions);

            provider.StartWriter();
        }

        Assert.Equal(1, exception.Descriptions);
        Assert.Equal(
            [
                "2026-12-11 09:00:00.000 +00:00 ERR Test[7] failed",
                typeof(IndescribableException).FullName + " (describing it failed with System.InvalidOperationException)",
            ],
            ReadLines());
    }

    private static void Write(FileLoggerProvider provider, LogLevel level, string message, Exception? exception = null) =>
        provider.CreateLogger("Test").Log(level, 7, message, exception, (text, _) => text);

    private FileLoggerProvider CreateProvider(bool startWriter = true, int capacity = 16) => new(paths, time, [], capacity, startWriter);

    private string LogFile(string day) => Path.Combine(paths.LogsFolder, $"app-{day}.log");

    /// <summary>The day's lines, read the way another program can while the provider still has the file open.</summary>
    private string[] ReadLines(string day = "20261211")
    {
        using var stream = new FileStream(LogFile(day), FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd().Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries);
    }

    private sealed class ThreadRecordingException : Exception
    {
        private Thread? describedOn;

        /// <summary>The thread that asked for its text.</summary>
        public Thread? DescribedOn => Volatile.Read(ref describedOn);

        public override string ToString()
        {
            Volatile.Write(ref describedOn, Thread.CurrentThread);
            return "described";
        }
    }

    private sealed class IndescribableException : Exception
    {
        private int descriptions;

        /// <summary>How many times anything asked for its text.</summary>
        public int Descriptions => Volatile.Read(ref descriptions);

        public override string Message => throw Describing();

        public override string ToString() => throw Describing();

        private InvalidOperationException Describing()
        {
            _ = Interlocked.Increment(ref descriptions);
            return new InvalidOperationException("no text");
        }
    }
}
