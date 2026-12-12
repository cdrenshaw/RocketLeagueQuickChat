using System.Collections.Concurrent;
using System.Threading.Channels;
using Microsoft.Extensions.Logging;

namespace RocketLeagueQuickChat.Infrastructure.Logging;

/// <summary>
/// Writes Information and above to logs\app-yyyyMMdd.log on a background task, keeping the 7 newest files. Logging never
/// touches the disk on the calling thread, which may be the typing thread: entries go into a bounded queue, and when it's
/// full they're dropped and counted. The one exception is Critical, used only by the host's crash handler, whose caller
/// waits up to <see cref="CriticalWaitTimeout"/> for its line to reach the file.
/// </summary>
internal sealed class FileLoggerProvider : ILoggerProvider
{
    public const LogLevel MinimumLevel = LogLevel.Information;
    internal const int DefaultCapacity = 4096;
    internal static readonly TimeSpan DisposeTimeout = TimeSpan.FromSeconds(2);
    internal static readonly TimeSpan CriticalWaitTimeout = TimeSpan.FromSeconds(1);

    private readonly TimeProvider time;
    private readonly Channel<LogEntry> queue;
    private readonly ConcurrentDictionary<string, FileLogger> loggers = new(StringComparer.Ordinal);
    private readonly LogFileWriter writer;
    private Task? loop;
    private int dropped;
    private int disposed;

    public FileLoggerProvider(AppPaths paths, TimeProvider time)
        : this(paths, time, LogLineFormatter.RedactionsForCurrentUser(), DefaultCapacity, startWriter: true)
    {
    }

    internal FileLoggerProvider(
        AppPaths paths, TimeProvider time, IReadOnlyList<KeyValuePair<string, string>> redactions, int capacity, bool startWriter)
    {
        ArgumentNullException.ThrowIfNull(paths);
        ArgumentNullException.ThrowIfNull(time);
        this.time = time;
        writer = new LogFileWriter(paths.LogsFolder, redactions);
        queue = Channel.CreateBounded<LogEntry>(
            new BoundedChannelOptions(capacity)
            {
                FullMode = BoundedChannelFullMode.DropWrite,
                SingleReader = true,
                SingleWriter = false,

                // The reader's continuation never runs on the thread that logged.
                AllowSynchronousContinuations = false,
            },
            _ => Interlocked.Increment(ref dropped));
        if (startWriter)
        {
            StartWriter();
        }
    }

    public ILogger CreateLogger(string categoryName) => loggers.GetOrAdd(categoryName, name => new FileLogger(name, this));

    /// <summary>Stops taking entries, then waits up to <see cref="DisposeTimeout"/> for the queue to reach the file.</summary>
    public void Dispose()
    {
        if (Interlocked.Exchange(ref disposed, 1) == 1)
        {
            return;
        }

        _ = queue.Writer.TryComplete();
        if (loop is null)
        {
            writer.Dispose();
        }
        else
        {
            _ = loop.Wait(DisposeTimeout);                       // the loop can't fault: LogFileWriter never throws
        }
    }

    internal void StartWriter() => loop ??= Task.Run(WriteLoopAsync);

    internal void Enqueue(LogLevel level, string category, int eventId, string message, Exception? exception)
    {
        var written = level == LogLevel.Critical ? new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously) : null;
        if (queue.Writer.TryWrite(new LogEntry(time.GetLocalNow(), level, category, eventId, message, exception, written)))
        {
            _ = written?.Task.Wait(CriticalWaitTimeout);
        }
    }

    private async Task WriteLoopAsync()
    {
        var reader = queue.Reader;
        while (await reader.WaitToReadAsync().ConfigureAwait(false))
        {
            while (reader.TryRead(out var entry))
            {
                writer.Write(entry, Interlocked.Exchange(ref dropped, 0));
                _ = entry.Written?.TrySetResult();
            }
        }

        writer.Dispose();
    }
}
