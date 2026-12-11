using RocketLeagueQuickChat.Application.Input;

namespace RocketLeagueQuickChat.Application.Tests.TestSupport;

/// <summary>Windows in front for tests.</summary>
internal static class TestWindows
{
    /// <summary>The game: handle 0x100, process 42, thread 7.</summary>
    public static ForegroundWindow Game { get; } =
        new(0x100, 7, 42, "RocketLeague.exe", "Rocket League", "GameWindow", false, false, true);

    public static ForegroundWindow Notepad { get; } =
        new(0x200, 8, 43, "notepad.exe", "Untitled - Notepad", "Notepad", false, false, false);

    /// <summary>RL Quick Chat's own window: its title and class are never read.</summary>
    public static ForegroundWindow Self { get; } =
        new(0x300, 9, 50, "RLQC.exe", "", "", false, IsSelf: true, IsGame: false);

    /// <summary>The game, minimized: no longer the game in front, and it can't take typing.</summary>
    public static ForegroundWindow Minimized { get; } = Game with { IsMinimized = true, IsGame = false };
}
