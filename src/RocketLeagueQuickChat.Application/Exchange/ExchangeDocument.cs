namespace RocketLeagueQuickChat.Application.Exchange;

/// <summary>
/// An export file's content. <see cref="SchemaVersion"/> has already been checked to be 1 to
/// <see cref="ExchangeFormat.CurrentSchemaVersion"/>; it's kept for logging.
/// </summary>
public sealed record ExchangeDocument(int SchemaVersion, DateTimeOffset? ExportedAt, IReadOnlyList<ExchangeItem> QuickChats);
