namespace RocketLeagueQuickChat.UI.Startup;

/// <summary>
/// Lets one copy of the app run. A second start asks the first to show its window, and ends. While the first is closing
/// it can do neither, so the second start keeps trying until it gets an answer or the first one's place.
/// </summary>
/// <param name="tryAcquire">This copy's hold on being the only one, or null while another has it.</param>
/// <param name="signal">Asks the running copy to show its window. False when it doesn't answer.</param>
/// <param name="time">The clock.</param>
/// <param name="wait">Waits between two tries.</param>
internal sealed class InstanceGate(Func<IDisposable?> tryAcquire, Func<bool> signal, TimeProvider time, Action<TimeSpan> wait)
{
    internal const string NotAnsweringMessage =
        "RL Quick Chat is already running but isn't answering. End RLQC.exe in Task Manager, then start it again.";

    /// <summary>The first copy stops within this, its last message included.</summary>
    internal static readonly TimeSpan Patience = TimeSpan.FromSeconds(10);

    internal static readonly TimeSpan Pause = TimeSpan.FromMilliseconds(250);

    public Entry Enter(StartOptions options, DataFolder data)
    {
        if (tryAcquire() is { } guard)
        {
            return new Entry(guard, 0, null);
        }

        // Started with Windows while already running: there is nothing to show.
        if (options.StartInTray)
        {
            return new Entry(null, 0, null);
        }

        // The running copy may have other data, so its window would be the wrong one.
        if (data.IsOverridden)
        {
            return new Entry(
                null,
                1,
                $"Another copy of RL Quick Chat is running. Exit it first to use the data in {data.Paths.DataFolder}.");
        }

        var started = time.GetTimestamp();
        while (true)
        {
            if (signal())
            {
                return new Entry(null, 0, null);
            }

            if (tryAcquire() is { } late)
            {
                return new Entry(late, 0, null);
            }

            if (time.GetElapsedTime(started) >= Patience)
            {
                return new Entry(null, 1, NotAnsweringMessage);
            }

            wait(Pause);
        }
    }

    /// <param name="Guard">Not null: this copy runs, and holds it to the end.</param>
    /// <param name="ExitCode">For a copy that doesn't run.</param>
    /// <param name="Message">For a copy that doesn't run: what to tell the player, if anything.</param>
    internal sealed record Entry(IDisposable? Guard, int ExitCode, string? Message);
}
