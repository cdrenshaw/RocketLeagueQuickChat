using RocketLeagueQuickChat.Application.Input;
using RocketLeagueQuickChat.Domain.Keys;

namespace RocketLeagueQuickChat.Infrastructure.Windows.Tests.Support;

internal static class TestBindings
{
    /// <summary>Quick chats on, set up, and listening only while the game is in front.</summary>
    public static readonly ArmingInputs InGame = new(IsEnabled: true, DisclosureAccepted: true, OnlyWhenGameFocused: true);

    /// <summary>Quick chats on, set up, and listening whatever is in front.</summary>
    public static readonly ArmingInputs Everywhere = InGame with { OnlyWhenGameFocused = false };

    public static readonly KeyChord F13 = new(VirtualKeys.F13);
    public static readonly KeyChord F14 = new((ushort)(VirtualKeys.F13 + 1));
    public static readonly KeyChord CtrlF13 = new(VirtualKeys.F13, KeyModifiers.Control);

    /// <summary>A binding whose quick chat id is a Guid made from <paramref name="number"/>, which is its first group.</summary>
    public static HotkeyBinding Bind(int number, KeyChord chord) => new(new Guid(number, 0, 0, new byte[8]), chord);
}
