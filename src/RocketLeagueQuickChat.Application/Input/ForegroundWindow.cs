namespace RocketLeagueQuickChat.Application.Input;

/// <summary>
/// The window in front, as far as any program can see it: its handle, thread and process ids, its program's file name,
/// its title and its class name. <see cref="IsGame"/> is false when <see cref="IsMinimized"/>. For RL Quick Chat's own
/// window, <see cref="IsSelf"/> is true and <see cref="Title"/> and <see cref="ClassName"/> are empty (never read).
/// </summary>
public sealed record ForegroundWindow(
    nint Handle,
    uint ThreadId,
    uint ProcessId,
    string ExeName,
    string Title,
    string ClassName,
    bool IsMinimized,
    bool IsSelf,
    bool IsGame)
{
    /// <summary>No window in front, or not known yet.</summary>
    public static ForegroundWindow None { get; } = new(0, 0, 0, "", "", "", false, false, false);

    /// <summary>A window is there, isn't minimized, and isn't RL Quick Chat's own.</summary>
    public bool CanReceiveTyping => Handle != 0 && !IsMinimized && !IsSelf;

    /// <summary>
    /// The same handle in the same process. A handle can be reused once its window closes, so the handle alone isn't
    /// enough.
    /// </summary>
    public bool IsSameWindowAs(ForegroundWindow other)
    {
        ArgumentNullException.ThrowIfNull(other);
        return Handle == other.Handle && ProcessId == other.ProcessId;
    }
}
