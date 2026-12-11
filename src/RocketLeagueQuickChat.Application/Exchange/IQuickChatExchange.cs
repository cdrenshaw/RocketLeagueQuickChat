namespace RocketLeagueQuickChat.Application.Exchange;

/// <summary>
/// Reads and writes export files. Called on the thread pool, never on the UI thread: the exchange service moves there
/// before its first call, so an implementation may complete synchronously.
/// </summary>
public interface IQuickChatExchange
{
    /// <summary>
    /// Reads an export file, checking its envelope in this order, each failure a <see cref="UserFacingException"/> with
    /// the <see cref="ExchangeFormat"/> message: too large, couldn't read, not an export, newer version (read before the
    /// items are parsed), then not an export again for a wrong shape or a field of the wrong JSON type. Values of the right
    /// type pass through unchecked, and so does the item count.
    /// </summary>
    Task<ExchangeDocument> ReadAsync(string path, CancellationToken cancellationToken);

    /// <summary>
    /// Writes <paramref name="document"/> to a temporary file beside <paramref name="path"/>, flushes it, then moves it over
    /// the target. IO and access failures are <see cref="UserFacingException"/>s with
    /// <see cref="ExchangeFormat.CouldNotWriteMessage"/>; a cancelled export leaves the target untouched.
    /// </summary>
    Task WriteAsync(string path, ExchangeDocument document, CancellationToken cancellationToken);
}
