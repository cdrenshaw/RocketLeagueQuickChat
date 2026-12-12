using Microsoft.Extensions.Logging;

namespace RocketLeagueQuickChat.Infrastructure.Windows.Tests.Support;

/// <summary>Keeps every log entry, for tests that assert logging. Always enabled; thread-safe.</summary>
internal sealed class ListLogger<T> : ILogger<T>
{
    private readonly Lock gate = new();
    private readonly List<Entry> entries = [];

    public IReadOnlyList<Entry> Entries
    {
        get
        {
            lock (gate)
            {
                return [.. entries];
            }
        }
    }

    /// <summary>The ids of every entry, in order.</summary>
    public IReadOnlyList<int> EventIds => [.. Entries.Select(e => e.EventId.Id)];

    public IDisposable? BeginScope<TState>(TState state)
        where TState : notnull => null;

    public bool IsEnabled(LogLevel logLevel) => true;

    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
    {
        ArgumentNullException.ThrowIfNull(formatter);
        var entry = new Entry(logLevel, eventId, formatter(state, exception), exception);
        lock (gate)
        {
            entries.Add(entry);
        }
    }

    public sealed record Entry(LogLevel Level, EventId EventId, string Message, Exception? Exception);
}
