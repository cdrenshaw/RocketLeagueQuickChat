namespace RocketLeagueQuickChat.Infrastructure.Exchange;

/// <summary>
/// The export file's JSON shape; property order is the file's order. Reading checks "app" and "schemaVersion" on the
/// JsonDocument first, so here SchemaVersion is a double: any number reads, and a whole one writes without a decimal point.
/// </summary>
internal sealed class ExportFileJson
{
    public double SchemaVersion { get; init; }

    public string? App { get; init; }

    public DateTimeOffset? ExportedAt { get; init; }

    public IReadOnlyList<ExportItemJson?>? QuickChats { get; init; }
}
