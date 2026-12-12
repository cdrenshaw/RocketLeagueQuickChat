using RocketLeagueQuickChat.Application.Typing;
using Windows.Win32;

namespace RocketLeagueQuickChat.Infrastructure.Windows.Typing;

/// <summary>
/// Keys as they are right now, our own injected ones included. Windows also answers "up" when it won't tell: while a
/// program running as administrator is in front, or the desktop is locked. <see cref="SendInputInjector"/> gets nothing
/// through there either, so nothing is typed, but a hotkey that comes back while its key is held can fire again.
/// </summary>
public sealed class Win32KeyboardState : IKeyboardState
{
    /// <summary>The high bit, which is the sign. The low bit, "pressed since the last call", is unreliable and ignored.</summary>
    public bool IsDown(ushort virtualKey) => MeansDown(PInvoke.GetAsyncKeyState(virtualKey));

    internal static bool MeansDown(short state) => state < 0;
}
