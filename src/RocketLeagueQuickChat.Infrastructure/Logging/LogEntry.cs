using Microsoft.Extensions.Logging;

namespace RocketLeagueQuickChat.Infrastructure.Logging;

/// <summary>
/// One queued entry. The exception stays an object: it's turned into text on the writer thread, because the first stack
/// trace a process renders can read symbol files from disk. <paramref name="Written"/> is set for a Critical entry, whose
/// caller waits for the line to reach the file.
/// </summary>
internal sealed record LogEntry(
    DateTimeOffset Timestamp, LogLevel Level, string Category, int EventId, string Message, Exception? Exception, TaskCompletionSource? Written = null);
