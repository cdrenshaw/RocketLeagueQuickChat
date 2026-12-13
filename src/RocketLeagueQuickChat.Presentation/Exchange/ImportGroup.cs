using RocketLeagueQuickChat.Application.Exchange;

namespace RocketLeagueQuickChat.Presentation.Exchange;

/// <summary>Items of an import file that the same thing happens to, each with its reason.</summary>
public sealed record ImportGroup(string Heading, IReadOnlyList<ImportItemResult> Items);
