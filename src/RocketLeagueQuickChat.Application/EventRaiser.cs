namespace RocketLeagueQuickChat.Application;

/// <summary>
/// Raises an event so that one subscriber's bug can't break the code raising it: the typing engine must still release
/// its keys and clear its state, and the activity feed must still keep the entry, whatever a handler does.
/// </summary>
internal static class EventRaiser
{
    /// <summary>
    /// Calls each handler of the invocation list in its own try/catch. A throwing handler goes to
    /// <paramref name="onFailure"/>; the rest still run.
    /// </summary>
    public static void Raise<T>(EventHandler<T>? handler, object sender, T args, Action<Exception> onFailure)
    {
        if (handler is null)
        {
            return;
        }

        foreach (var subscriber in handler.GetInvocationList())
        {
            try
            {
                ((EventHandler<T>)subscriber)(sender, args);
            }
            catch (Exception exception)
            {
                onFailure(exception);
            }
        }
    }
}
