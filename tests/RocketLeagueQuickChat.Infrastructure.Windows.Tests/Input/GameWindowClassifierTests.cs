using RocketLeagueQuickChat.Application.Input;
using RocketLeagueQuickChat.Domain.Settings;
using RocketLeagueQuickChat.Infrastructure.Windows.Input;
using RocketLeagueQuickChat.Infrastructure.Windows.Tests.Support;

namespace RocketLeagueQuickChat.Infrastructure.Windows.Tests.Input;

public sealed class GameWindowClassifierTests
{
    private readonly FakeWindows windows = new() { Foreground = FakeWindows.Game };
    private readonly GameWindowClassifier classifier;

    public GameWindowClassifierTests() => classifier = new GameWindowClassifier(windows, windows);

    [Fact]
    public void The_game_is_recognized_by_its_program_and_title()
    {
        var game = Read();

        Assert.Equal(
            new ForegroundWindow(FakeWindows.Game, 1, 200, "RocketLeague.exe", "Rocket League (64-bit, DX11, Cooked)", "Class10", IsMinimized: false, IsSelf: false, IsGame: true),
            game);
    }

    [Fact]
    public void Another_program_or_another_title_is_not_the_game()
    {
        windows.Foreground = FakeWindows.Browser;
        Assert.False(Read().IsGame);

        windows.Foreground = FakeWindows.Game;
        windows[FakeWindows.Game] = windows[FakeWindows.Game] with { Title = "Crash report" };
        Assert.False(Read().IsGame);
    }

    [Fact]
    public void A_minimized_game_is_not_the_game()
    {
        windows[FakeWindows.Game] = windows[FakeWindows.Game] with { IsMinimized = true };

        var window = Read();

        Assert.True(window.IsMinimized);
        Assert.False(window.IsGame);
    }

    [Fact]
    public void No_window_in_front_and_one_that_just_closed_are_none()
    {
        windows.Foreground = 0;
        Assert.Same(ForegroundWindow.None, Read());

        windows.Foreground = 999;
        Assert.Same(ForegroundWindow.None, Read());
    }

    // The fake fails the test if our own window's title or class is read.
    [Fact]
    public void Our_own_window_is_known_by_its_process_and_its_title_is_never_read()
    {
        windows.Foreground = FakeWindows.Own;

        var window = Read();

        Assert.True(window.IsSelf);
        Assert.Equal(("", "", false), (window.Title, window.ClassName, window.IsGame));
        Assert.Equal(Path.GetFileName(Environment.ProcessPath), window.ExeName);
        Assert.Equal(0, windows.Snapshots);
    }

    [Fact]
    public void The_process_list_is_read_once_while_the_window_stays()
    {
        var first = Read();

        _ = classifier.Read(first, GameDetection.Default);

        Assert.Equal(1, windows.Snapshots);
    }

    [Theory]
    [InlineData(9u, 200u)]
    [InlineData(1u, 209u)]
    public void A_reused_handle_is_looked_up_again(uint threadId, uint processId)
    {
        var first = Read();
        windows[FakeWindows.Game] = new FakeWindows.Window(threadId, processId, "other.exe", "Rocket League");

        var second = classifier.Read(first, GameDetection.Default);

        Assert.Equal("other.exe", second.ExeName);
        Assert.False(second.IsGame);
        Assert.Equal(2, windows.Snapshots);
    }

    [Fact]
    public void A_title_set_late_makes_it_the_game_without_another_look_at_the_process_list()
    {
        windows[FakeWindows.Game] = windows[FakeWindows.Game] with { Title = "" };
        var first = Read();
        windows[FakeWindows.Game] = windows[FakeWindows.Game] with { Title = "Rocket League" };

        var second = classifier.Read(first, GameDetection.Default);

        Assert.False(first.IsGame);
        Assert.True(second.IsGame);
        Assert.Equal(1, windows.Snapshots);
    }

    [Fact]
    public void A_program_that_wasnt_found_is_looked_up_again()
    {
        var missing = Read() with { ExeName = "" };

        Assert.Equal("RocketLeague.exe", classifier.Read(missing, GameDetection.Default).ExeName);
    }

    [Fact]
    public void New_settings_judge_a_window_by_what_was_read_already()
    {
        var game = Read();
        var detection = GameDetection.Create("browser.exe", "").Value;

        Assert.False(GameWindowClassifier.Reclassify(game, detection).IsGame);
        Assert.True(GameWindowClassifier.Reclassify(game with { ExeName = "BROWSER.EXE" }, detection).IsGame);
        Assert.False(GameWindowClassifier.Reclassify(ForegroundWindow.None, detection).IsGame);
        Assert.Equal(1, windows.Snapshots);
    }

    [Fact]
    public void A_target_is_in_front_only_while_everything_about_it_still_holds()
    {
        var game = Read();
        Assert.True(classifier.IsInFront(game));

        Assert.False(classifier.IsInFront(game with { ThreadId = 9 }));
        Assert.False(classifier.IsInFront(game with { ProcessId = 9 }));
        Assert.False(classifier.IsInFront(game with { IsSelf = true }));

        windows[FakeWindows.Game] = windows[FakeWindows.Game] with { IsMinimized = true };
        Assert.False(classifier.IsInFront(game));

        windows[FakeWindows.Game] = windows[FakeWindows.Game] with { IsMinimized = false };
        Assert.True(classifier.IsInFront(game));

        windows.Foreground = FakeWindows.Browser;
        Assert.False(classifier.IsInFront(game));

        windows.Foreground = 0;
        Assert.False(classifier.IsInFront(ForegroundWindow.None));
    }

    private ForegroundWindow Read() => classifier.Read(ForegroundWindow.None, GameDetection.Default);
}
