namespace RocketLeagueQuickChat.Presentation.Common;

/// <summary>The way back to the UI thread for events raised on other threads.</summary>
public interface IUiDispatcher
{
    /// <summary>
    /// Queues <paramref name="action"/> for the UI thread and returns at once. From any thread, the UI thread included; never
    /// blocks or throws. Once the UI thread has ended, the action is dropped.
    /// </summary>
    void Post(Action action);
}
