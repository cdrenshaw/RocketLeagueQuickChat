namespace RocketLeagueQuickChat.Application.Input;

/// <summary>
/// What the input thread must do to make the registered hotkeys match the desired ones. Apply
/// <see cref="Unregister"/> before <see cref="Register"/>, so a key moving between quick chats is free when it's
/// registered again. <see cref="ForgetFailed"/> are refused bindings no longer wanted, to drop from the failed set.
/// </summary>
public sealed record HotkeyChanges(
    IReadOnlyList<HotkeyBinding> Unregister,
    IReadOnlyList<HotkeyBinding> Register,
    IReadOnlyList<HotkeyBinding> ForgetFailed)
{
    /// <summary>Nothing to unregister, register or forget.</summary>
    public bool IsEmpty => Unregister.Count == 0 && Register.Count == 0 && ForgetFailed.Count == 0;
}
