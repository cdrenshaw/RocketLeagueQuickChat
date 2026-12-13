namespace RocketLeagueQuickChat.Presentation.Shell;

/// <summary>A heading of the first-run notice and the points under it.</summary>
public sealed record DisclosureSection(string Heading, IReadOnlyList<string> Points);
