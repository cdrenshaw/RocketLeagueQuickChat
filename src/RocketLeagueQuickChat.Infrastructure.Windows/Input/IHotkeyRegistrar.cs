using RocketLeagueQuickChat.Domain.Keys;

namespace RocketLeagueQuickChat.Infrastructure.Windows.Input;

/// <summary>RegisterHotKey and UnregisterHotKey, behind a seam so <see cref="HotkeyTable"/> is tested without Windows.</summary>
internal interface IHotkeyRegistrar
{
    /// <summary>0 when registered, otherwise the Win32 error (1409 when another app holds the chord).</summary>
    int Register(int id, KeyChord chord);

    /// <summary>0 when unregistered, otherwise the Win32 error.</summary>
    int Unregister(int id);
}
