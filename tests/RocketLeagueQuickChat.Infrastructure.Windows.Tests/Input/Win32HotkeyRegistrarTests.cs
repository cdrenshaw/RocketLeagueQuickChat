using RocketLeagueQuickChat.Domain.Keys;
using RocketLeagueQuickChat.Infrastructure.Windows.Input;
using RocketLeagueQuickChat.Infrastructure.Windows.Tests.Support;
using Windows.Win32.UI.Input.KeyboardAndMouse;

namespace RocketLeagueQuickChat.Infrastructure.Windows.Tests.Input;

[Collection(DesktopTests.Collection)]
public sealed class Win32HotkeyRegistrarTests
{
    private const int AlreadyRegistered = 1409;
    private const int NotRegistered = 1419;

    // Hardly anything uses it, and it is held for a moment only.
    private static readonly KeyChord Unused = new(VirtualKeys.F24, KeyModifiers.Control | KeyModifiers.Alt | KeyModifiers.Shift);

    private readonly Win32HotkeyRegistrar registrar = new();

    // Our flags and Windows' put Ctrl and Alt the other way round.
    [Theory]
    [InlineData(KeyModifiers.None, 0x4000u)]
    [InlineData(KeyModifiers.Alt, 0x4001u)]
    [InlineData(KeyModifiers.Control, 0x4002u)]
    [InlineData(KeyModifiers.Shift, 0x4004u)]
    [InlineData(KeyModifiers.Control | KeyModifiers.Alt | KeyModifiers.Shift, 0x4007u)]
    public void Modifiers_are_mapped_by_name_and_a_held_key_never_repeats(KeyModifiers modifiers, uint expected) =>
        Assert.Equal((HOT_KEY_MODIFIERS)expected, Win32HotkeyRegistrar.ModifiersOf(modifiers));

    // It registers nothing, so it needs no desktop.
    [Fact]
    public void A_hotkey_Windows_doesnt_know_gives_its_error() =>
        Assert.Equal(NotRegistered, registrar.Unregister(1));

    [DesktopFact]
    public void Windows_gives_a_chord_to_one_holder_until_it_lets_go()
    {
        Assert.Equal(0, registrar.Register(1, Unused));
        try
        {
            Assert.Equal(AlreadyRegistered, registrar.Register(2, Unused));
            Assert.Equal(AlreadyRegistered, OnAnotherThread(() => registrar.Register(1, Unused)));
            Assert.Equal(NotRegistered, OnAnotherThread(() => registrar.Unregister(1)));
        }
        finally
        {
            Assert.Equal(0, registrar.Unregister(1));
        }

        Assert.Equal(NotRegistered, registrar.Unregister(1));
        Assert.Equal(0, registrar.Register(3, Unused));
        Assert.Equal(0, registrar.Unregister(3));
    }

    [DesktopFact]
    public void A_thread_that_ends_lets_its_chords_go()
    {
        Assert.Equal(0, OnAnotherThread(() => registrar.Register(1, Unused)));

        Assert.Equal(0, registrar.Register(1, Unused));
        Assert.Equal(0, registrar.Unregister(1));
    }

    private static int OnAnotherThread(Func<int> call)
    {
        var result = -1;
        var thread = new Thread(() => result = call());
        thread.Start();
        thread.Join();
        return result;
    }
}
