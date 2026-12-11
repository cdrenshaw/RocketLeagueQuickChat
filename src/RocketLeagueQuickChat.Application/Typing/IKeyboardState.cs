namespace RocketLeagueQuickChat.Application.Typing;

/// <summary>Whether a key is physically down right now. Safe on any thread; never throws.</summary>
public interface IKeyboardState
{
    /// <summary>The high bit of GetAsyncKeyState. Side-specific virtual keys, such as LeftShift, are supported.</summary>
    bool IsDown(ushort virtualKey);
}
