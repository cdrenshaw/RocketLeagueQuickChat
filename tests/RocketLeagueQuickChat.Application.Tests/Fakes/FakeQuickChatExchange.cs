using RocketLeagueQuickChat.Application.Exchange;

namespace RocketLeagueQuickChat.Application.Tests.Fakes;

/// <summary>
/// Export files, in memory. Reading returns <see cref="Document"/>, or throws <see cref="ReadFailure"/>; writing records
/// the path and document in <see cref="Written"/>, or throws <see cref="WriteFailure"/>.
/// </summary>
internal sealed class FakeQuickChatExchange : IQuickChatExchange
{
    private readonly Lock sync = new();
    private readonly List<(string Path, ExchangeDocument Document)> written = [];
    private int readCount;

    public ExchangeDocument? Document { get; set; }

    public Exception? ReadFailure { get; set; }

    public Exception? WriteFailure { get; set; }

    public int ReadCount => Volatile.Read(ref readCount);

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

    public Task<ExchangeDocument> ReadAsync(string path, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Interlocked.Increment(ref readCount);
        if (ReadFailure is { } failure)
        {
            throw failure;
        }

        return Task.FromResult(Document ?? throw new InvalidOperationException("The test set no document to read."));
    }

    public Task WriteAsync(string path, ExchangeDocument document, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (WriteFailure is { } failure)
        {
            throw failure;
        }

        lock (sync)
        {
            written.Add((path, document));
        }

        return Task.CompletedTask;
    }
}
