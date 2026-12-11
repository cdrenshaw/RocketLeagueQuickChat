namespace RocketLeagueQuickChat.Application.Exchange;

/// <summary>
/// One quick chat in an export file, with the values as found, of the right JSON types; importing checks them.
/// <see cref="Channel"/> is "all", "team" or "party"; <see cref="Trigger"/> is a key chord's text, such as "Ctrl+F13".
/// </summary>
public sealed record ExchangeItem(string? Message, string? Channel, string? Trigger, bool? Enabled);
