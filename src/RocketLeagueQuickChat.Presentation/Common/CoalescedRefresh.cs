namespace RocketLeagueQuickChat.Presentation.Common;

/// <summary>
/// Asks for a refresh on the UI thread from any thread. Requests made before it runs become one. The refresh reads the
/// latest state itself rather than what an event carried, so events can't be applied out of order.
/// </summary>
internal sealed class CoalescedRefresh(IUiDispatcher dispatcher, Action refresh)
{
    private int isPending;

    public void Request()
    {
        if (Interlocked.Exchange(ref isPending, 1) == 0)
        {
            dispatcher.Post(Run);
        }
    }

    // Cleared before reading, so a change made during the refresh asks for another.
    private void Run()
    {
        _ = Interlocked.Exchange(ref isPending, 0);
        refresh();
    }
}
