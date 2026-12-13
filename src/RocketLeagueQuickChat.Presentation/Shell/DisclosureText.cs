namespace RocketLeagueQuickChat.Presentation.Shell;

/// <summary>
/// The first-run notice. Nothing works until the player accepts it. If what it says changes in a way they should read again,
/// raise the disclosure version in the Domain too.
/// </summary>
public static class DisclosureText
{
    public const string Title = "Before you start";

    public static IReadOnlyList<DisclosureSection> Sections { get; } =
    [
        new("What it does",
        [
            "Listens for the keys you choose, checks which window is in front, and types through standard Windows input.",
        ]),
        new("What it doesn't do",
        [
            "It doesn't open or read the game's process, inject code, use drivers or overlays, run as administrator, or collect data. "
            + "The only network call is the update check on GitHub.",
        ]),
        new("Plain facts",
        [
            "Windows marks every key this app presses as synthetic, and the game and Easy Anti-Cheat can see that.",
            "Code signing shows who published this app. It is not approval from Epic, Psyonix or Easy Anti-Cheat.",
            "Psyonix has said gameplay macros break the Code of Conduct. This app only types chat messages, but there is no official "
            + "ruling on chat macros. Use it at your own risk.",
        ]),
    ];
}
