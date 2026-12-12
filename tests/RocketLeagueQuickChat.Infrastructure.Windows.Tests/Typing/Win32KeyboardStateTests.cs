using RocketLeagueQuickChat.Infrastructure.Windows.Typing;

namespace RocketLeagueQuickChat.Infrastructure.Windows.Tests.Typing;

/// <summary>How Windows' answer is read. That a held key reads as down takes a real key press, so it isn't tested here.</summary>
public sealed class Win32KeyboardStateTests
{
    [Theory]
    [InlineData(0, false)]
    [InlineData(1, false)]
    [InlineData(short.MinValue, true)]
    [InlineData(short.MinValue + 1, true)]
    public void Only_the_high_bit_means_down(int state, bool isDown) =>
        Assert.Equal(isDown, Win32KeyboardState.MeansDown((short)state));

    // 0x0E is a code Windows leaves unassigned.
    [Fact]
    public void A_key_no_keyboard_has_is_up() => Assert.False(new Win32KeyboardState().IsDown(0x0E));
}
