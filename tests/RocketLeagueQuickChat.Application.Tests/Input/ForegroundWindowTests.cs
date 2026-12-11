using RocketLeagueQuickChat.Application.Input;

namespace RocketLeagueQuickChat.Application.Tests.Input;

public class ForegroundWindowTests
{
    private static readonly ForegroundWindow Game =
        new(0x100, 7, 42, "RocketLeague.exe", "Rocket League", "GameWindow", false, false, true);

    [Fact]
    public void The_same_handle_and_process_is_the_same_window()
    {
        var retitled = Game with { Title = "Rocket League (paused)", ThreadId = 8 };

        Assert.True(Game.IsSameWindowAs(retitled));
    }

    [Fact]
    public void A_reused_handle_in_another_process_is_a_different_window()
    {
        var reused = Game with { ProcessId = 43, ExeName = "notepad.exe", IsGame = false };

        Assert.False(Game.IsSameWindowAs(reused));
    }

    [Fact]
    public void Another_window_of_the_same_process_is_a_different_window() =>
        Assert.False(Game.IsSameWindowAs(Game with { Handle = 0x101 }));

    [Fact]
    public void A_minimized_window_cannot_receive_typing()
    {
        Assert.True(Game.CanReceiveTyping);
        Assert.False((Game with { IsMinimized = true, IsGame = false }).CanReceiveTyping);
    }

    [Fact]
    public void RL_Quick_Chat_itself_cannot_receive_typing()
    {
        var self = new ForegroundWindow(0x200, 9, 50, "RLQC.exe", "", "", false, IsSelf: true, IsGame: false);

        Assert.False(self.CanReceiveTyping);
    }

    [Fact]
    public void No_window_cannot_receive_typing()
    {
        Assert.False(ForegroundWindow.None.CanReceiveTyping);
        Assert.False((Game with { Handle = 0 }).CanReceiveTyping);
    }
}
