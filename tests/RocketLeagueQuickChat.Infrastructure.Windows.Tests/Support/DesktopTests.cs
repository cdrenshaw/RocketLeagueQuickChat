namespace RocketLeagueQuickChat.Infrastructure.Windows.Tests.Support;

internal static class DesktopTests
{
    public const string TypingMode = "type";

    /// <summary>Tests that take the keyboard, the foreground or a real hotkey run one at a time, with nothing beside them.</summary>
    public const string Collection = "Desktop";

    public static string? Mode { get; } = Environment.GetEnvironmentVariable("RLQC_DESKTOP_TESTS");
}

[CollectionDefinition(DesktopTests.Collection, DisableParallelization = true)]
public sealed class DesktopGroup;
