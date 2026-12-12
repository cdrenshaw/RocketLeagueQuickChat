namespace RocketLeagueQuickChat.Infrastructure.Windows.Input;

/// <summary>
/// What any program can read about a window, behind a seam so <see cref="GameWindowClassifier"/> is tested without a
/// desktop. Every member is safe on any thread and never throws.
/// </summary>
internal interface IWindowReader
{
    /// <summary>The window in front, or 0.</summary>
    nint Foreground { get; }

    uint OwnProcessId { get; }

    /// <summary>The window's thread and process, or zeros when it no longer exists.</summary>
    (uint ThreadId, uint ProcessId) OwnerOf(nint window);

    bool IsMinimized(nint window);

    /// <summary>
    /// The start of the title, up to 256 characters. Never call it for this process's own windows: Windows would send them a message,
    /// and wait for the UI thread to answer it.
    /// </summary>
    string TitleOf(nint window);

    string ClassNameOf(nint window);
}
