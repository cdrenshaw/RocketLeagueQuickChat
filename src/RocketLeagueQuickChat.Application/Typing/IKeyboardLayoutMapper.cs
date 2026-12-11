namespace RocketLeagueQuickChat.Application.Typing;

/// <summary>
/// Finds the keyboard layout a window's thread uses. Called on the typing thread (typing, warm-up) and the UI thread
/// (the editor preview). Thread-safe; never throws.
/// </summary>
public interface IKeyboardLayoutMapper
{
    /// <summary>
    /// The layout of the given window thread (the game's). <paramref name="threadId"/> 0 means the calling thread's layout,
    /// and so does a thread that no longer exists.
    /// </summary>
    IKeyLayout LayoutFor(uint threadId);
}
