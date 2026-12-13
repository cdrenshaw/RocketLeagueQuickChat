using RocketLeagueQuickChat.Application.Exchange;

namespace RocketLeagueQuickChat.Application.Tests.Fakes;

/// <summary>
/// Export files, in memory. Reading returns <see cref="Document"/>, or throws <see cref="ReadFailure"/>; writing records
/// the path and document in <see cref="Written"/>, or throws <see cref="WriteFailure"/>. <see cref="CallsOffThreadPool"/>
/// counts calls made on a thread that isn't a thread pool thread.
/// </summary>
internal sealed class FakeQuickChatExchange : IQuickChatExchange
{
    private readonly Lock sync = new();
    private readonly List<(string Path, ExchangeDocument Document)> written = [];
    private int readCount;
    private int callsOffThreadPool;

    public ExchangeDocument? Document { get; set; }

    public Exception? ReadFailure { get; set; }

    public Exception? WriteFailure { get; set; }

    /// <summary>When set, every call waits for it before doing anything else.</summary>
    public TaskCompletionSource? Gate { get; set; }

    public int ReadCount => Volatile.Read(ref readCount);

    /// <summary>Calls made on a thread that isn't a thread pool thread: in the app, the UI thread.</summary>
    public int CallsOffThreadPool => Volatile.Read(ref callsOffThreadPool);

    public IReadOnlyList<(string Path, ExchangeDocument Document)> Written
    {
        get
        {
            lock (sync)
            {
                return [.. written];
            }
        }
    }

    public async Task<ExchangeDocument> ReadAsync(string path, CancellationToken cancellationToken)
    {
        await EnterAsync(cancellationToken);
        Interlocked.Increment(ref readCount);
        if (ReadFailure is { } failure)
        {
            throw failure;
        }

        return Document ?? throw new InvalidOperationException("The test set no document to read.");
    }

    public async Task WriteAsync(string path, ExchangeDocument document, CancellationToken cancellationToken)
    {
        await EnterAsync(cancellationToken);
        if (WriteFailure is { } failure)
        {
            throw failure;
        }

        lock (sync)
        {
            written.Add((path, document));
        }
    }

    private async Task EnterAsync(CancellationToken cancellationToken)
    {
        if (!Thread.CurrentThread.IsThreadPoolThread)
        {
            Interlocked.Increment(ref callsOffThreadPool);
        }

        if (Gate is { } gate)
        {
            await gate.Task.WaitAsync(cancellationToken);
        }

        cancellationToken.ThrowIfCancellationRequested();
    }
}
