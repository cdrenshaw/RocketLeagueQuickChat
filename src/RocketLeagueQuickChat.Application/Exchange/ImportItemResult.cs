namespace RocketLeagueQuickChat.Application.Exchange;

/// <summary>
/// What happens to item <see cref="Number"/> of the file, counted from 1. <see cref="Label"/> is the quick chat's label,
/// or "Item n" when the item has no message. <see cref="Reason"/> says why it's rejected, skipped or comes in without its
/// key; null when it comes in as it is. <see cref="ChatId"/> is the new quick chat's id when it comes in.
/// </summary>
public sealed record ImportItemResult(int Number, string Label, ImportItemFate Fate, string? Reason, Guid? ChatId);
