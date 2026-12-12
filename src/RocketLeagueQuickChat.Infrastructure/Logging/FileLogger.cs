using Microsoft.Extensions.Logging;

namespace RocketLeagueQuickChat.Infrastructure.Logging;

/// <summary>Queues entries for <see cref="FileLoggerProvider"/>. Scopes aren't written.</summary>
internal sealed class FileLogger(string category, FileLoggerProvider provider) : ILogger
{
    public IDisposable? BeginScope<TState>(TState state)
        where TState : notnull => null;

    public bool IsEnabled(LogLevel logLevel) => logLevel is >= FileLoggerProvider.MinimumLevel and < LogLevel.None;

    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
    {
        ArgumentNullException.ThrowIfNull(formatter);
        if (IsEnabled(logLevel))
        {
            provider.Enqueue(logLevel, category, eventId.Id, formatter(state, exception), exception);
        }
    }
}
