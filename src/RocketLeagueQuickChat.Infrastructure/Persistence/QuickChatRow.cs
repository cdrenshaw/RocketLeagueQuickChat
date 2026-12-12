namespace RocketLeagueQuickChat.Infrastructure.Persistence;

/// <summary>
/// A stored quick chat. The id is text and the integer columns are long, so any value a hand-edited row holds still reads;
/// the mapper decides what a quick chat can be.
/// </summary>
internal sealed class QuickChatRow
{
    /// <summary>The quick chat's Guid as <see cref="Mapping.StoredCodes.IdText"/> writes it.</summary>
    public string Id { get; set; } = "";

    public string Message { get; set; } = "";

    public long Channel { get; set; }

    public long? Trigger { get; set; }

    public bool IsEnabled { get; set; }

    public long SortOrder { get; set; }
}
