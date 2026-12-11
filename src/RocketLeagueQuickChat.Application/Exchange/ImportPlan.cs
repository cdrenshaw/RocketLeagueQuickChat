using RocketLeagueQuickChat.Domain.Chats;

namespace RocketLeagueQuickChat.Application.Exchange;

/// <summary>
/// What an import would do. <see cref="ExistingCount"/>: the quick chats there before it. <see cref="Items"/>: one result
/// per file item, in file order. <see cref="Result"/>: the full list after the import. <see cref="NewChats"/>: the quick
/// chats it adds, in file order (all of <see cref="Result"/> in Replace mode).
/// </summary>
public sealed record ImportPlan(
    ImportMode Mode,
    int ExistingCount,
    IReadOnlyList<ImportItemResult> Items,
    QuickChatSet Result,
    IReadOnlyList<QuickChat> NewChats)
{
    /// <summary>The quick chats that come in, with or without their key.</summary>
    public int ImportedCount => NewChats.Count;

    public int WithoutKeyCount => Items.Count(i => i.Fate == ImportItemFate.ImportedWithoutKey);

    public int DuplicateCount => Items.Count(i => i.Fate == ImportItemFate.Duplicate);

    public int RejectedCount => Items.Count(i => i.Fate == ImportItemFate.Rejected);
}
