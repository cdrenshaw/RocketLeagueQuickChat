using RocketLeagueQuickChat.Domain.Keys;

namespace RocketLeagueQuickChat.Application.Typing;

/// <summary>
/// One key going down or up. Each is one INPUT element of a SendInput call, so each counts toward
/// <see cref="TypingLimits.MaxEventsPerBatch"/> and <see cref="TypingLimits.MaxEventsPerSend"/>.
/// </summary>
public readonly record struct KeyEvent(PhysicalKey Key, KeySendMode Mode, bool IsKeyUp)
{
    public static KeyEvent Down(PhysicalKey key, KeySendMode mode) => new(key, mode, IsKeyUp: false);

    public static KeyEvent Up(PhysicalKey key, KeySendMode mode) => new(key, mode, IsKeyUp: true);

    /// <summary>"down G (scan)", "up End (vk)": the key's <see cref="VirtualKeys.Name"/>, for readable assertion diffs.</summary>
    public override string ToString() =>
        $"{(IsKeyUp ? "up" : "down")} {VirtualKeys.Name(Key.VirtualKey)} ({(Mode == KeySendMode.ScanCode ? "scan" : "vk")})";
}
