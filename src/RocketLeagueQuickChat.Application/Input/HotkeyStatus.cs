namespace RocketLeagueQuickChat.Application.Input;

/// <summary>
/// What the input thread is doing with the hotkeys, for the status header and the tray: the arming verdict, how many
/// hotkeys are registered, and the bindings Windows refused.
/// </summary>
public sealed record HotkeyStatus(ArmingVerdict Verdict, int Registered, IReadOnlyList<HotkeyBinding> Failed)
{
    /// <summary>Before the input loop has started, and after it has stopped or ended by itself.</summary>
    public static HotkeyStatus Initial { get; } = new(ArmingVerdict.NotRunning, 0, []);
}
