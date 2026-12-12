using RocketLeagueQuickChat.Application.Input;
using RocketLeagueQuickChat.Domain.Settings;

namespace RocketLeagueQuickChat.Infrastructure.Windows.Input;

/// <summary>Reads the window in front and decides whether it's the game. Holds no state, so any thread may use it.</summary>
internal sealed class GameWindowClassifier(IWindowReader windows, IProcessDirectory processes)
{
    private static readonly string OwnExeName = Path.GetFileName(Environment.ProcessPath) ?? "";

    /// <summary>
    /// The window in front now. <paramref name="known"/> is the last one read: while the handle, thread and process are all
    /// the same its program is too, so the process snapshot is taken only when the window changes. The title, and so
    /// <see cref="ForegroundWindow.IsGame"/>, is read every time, because a game may set its title late.
    /// </summary>
    public ForegroundWindow Read(ForegroundWindow known, GameDetection detection)
    {
        var handle = windows.Foreground;
        if (handle == 0)
        {
            return ForegroundWindow.None;
        }

        var (threadId, processId) = windows.OwnerOf(handle);
        if (processId == 0)
        {
            return ForegroundWindow.None;
        }

        // Our own window first: reading its title would wait for the UI thread, which may be waiting for this one.
        var isMinimized = windows.IsMinimized(handle);
        if (processId == windows.OwnProcessId)
        {
            return new ForegroundWindow(handle, threadId, processId, OwnExeName, "", "", isMinimized, IsSelf: true, IsGame: false);
        }

        // An empty name means the snapshot failed, so it's tried again next time.
        var isKnown = handle == known.Handle && threadId == known.ThreadId && processId == known.ProcessId && known.ExeName.Length > 0;
        var exeName = isKnown ? known.ExeName : processes.ExeNameOf(processId);
        var window = new ForegroundWindow(
            handle, threadId, processId, exeName, windows.TitleOf(handle), windows.ClassNameOf(handle), isMinimized, IsSelf: false, IsGame: false);
        return Reclassify(window, detection);
    }

    /// <summary>The same window under new detection settings, from what was read already.</summary>
    public static ForegroundWindow Reclassify(ForegroundWindow window, GameDetection detection) =>
        window with
        {
            IsGame = window.CanReceiveTyping && detection.Matches(window.ExeName, window.Title),
        };

    /// <summary>Whether <paramref name="target"/> is in front and can receive typing, asked of Windows now.</summary>
    public bool IsInFront(ForegroundWindow target) =>
        target is { Handle: not 0, IsSelf: false }
        && windows.Foreground == target.Handle
        && windows.OwnerOf(target.Handle) == (target.ThreadId, target.ProcessId)
        && !windows.IsMinimized(target.Handle);

    /// <summary>Whether the window in front is another one than <paramref name="window"/>: one cheap call.</summary>
    public bool HasMovedFrom(ForegroundWindow window) => windows.Foreground != window.Handle;
}
