namespace RocketLeagueQuickChat.Application.Typing;

/// <summary>
/// Sends key events through SendInput, each as one INPUT_KEYBOARD mapped as <see cref="KeySendMode"/> documents. The
/// typing thread only.
/// </summary>
public interface IKeyInjector
{
    /// <summary>
    /// One SendInput call with every event; returns how many went in (0 to the span's length). Fewer than all is a partial
    /// insert, and 0 means input was blocked: both are values, never exceptions. Throws <see cref="ArgumentException"/>
    /// for an empty span, more than <see cref="TypingLimits.MaxEventsPerSend"/> events, or an extended key in
    /// <see cref="KeySendMode.ScanCode"/> mode.
    /// </summary>
    int Send(ReadOnlySpan<KeyEvent> events);

    /// <summary>Allocates buffers and binds the import without injecting anything (startup warm-up).</summary>
    void WarmUp();
}
