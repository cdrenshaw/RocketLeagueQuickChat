namespace RocketLeagueQuickChat.Infrastructure.Exchange;

internal sealed class ExportItemJson
{
    public string? Message { get; init; }

    public string? Channel { get; init; }

    public string? Trigger { get; init; }

    public bool? Enabled { get; init; }
}
