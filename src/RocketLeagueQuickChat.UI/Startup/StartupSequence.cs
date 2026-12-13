using System.ComponentModel;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using RocketLeagueQuickChat.Application;
using RocketLeagueQuickChat.Application.Configuration;
using RocketLeagueQuickChat.Application.Engine;
using RocketLeagueQuickChat.Application.Input;
using RocketLeagueQuickChat.Infrastructure.Windows.Input;
using RocketLeagueQuickChat.Infrastructure.Windows.Startup;
using RocketLeagueQuickChat.Infrastructure.Windows.Typing;

namespace RocketLeagueQuickChat.UI.Startup;

/// <summary>
/// Starts the parts in the one order that works, and stops them in the one order that leaves no key down. The container
/// could do neither: it disposes by creation order. A hotkey exists last of all, and is among the first things to go.
/// </summary>
internal sealed class StartupSequence(
    IDatabaseInitializer database,
    ConfigurationLoader configuration,
    TypingWorkerThread typing,
    InputMessageLoop input,
    QuickChatEngine engine,
    InputConfigurationSync sync,
    ActivationPipe pipe,
    ILogger<StartupSequence> logger) : IHostedService
{
    internal const string NoInputMessage =
        "RL Quick Chat couldn't listen for your keys, so it can't start. Restart Windows, then try again.";

    private readonly Lock stopping = new();
    private bool isRunning;
    private bool hasStopped;

    /// <summary>On the thread pool. Never while <see cref="Stop"/> runs.</summary>
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        await database.InitializeAsync(cancellationToken).ConfigureAwait(false);
        await configuration.LoadAsync(cancellationToken).ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();

        typing.Start();
        try
        {
            input.Start();
        }
        catch (Win32Exception exception)
        {
            UiLog.StartFailed(logger, exception);
            throw new UserFacingException(NoInputMessage, exception);
        }

        // The engine handles presses from here, and the keys are registered from the next line on.
        engine.Start();
        sync.Start();
        Volatile.Write(ref isRunning, true);
    }

    /// <summary>On the thread pool, because the UI thread has to stay free for whatever the parts still post to it.</summary>
    public Task StopAsync(CancellationToken cancellationToken) => Task.Run(Stop, CancellationToken.None);

    /// <summary>
    /// Stops everything that started, and waits for it. A second call waits for the first. Call it on the UI thread only
    /// once that thread has nothing else to do.
    /// </summary>
    public void Stop()
    {
        // First and outside the lock: whoever asks, no further key is typed.
        engine.CancelTyping();
        lock (stopping)
        {
            if (hasStopped)
            {
                return;
            }

            hasStopped = true;
            pipe.Dispose();
            sync.Dispose();
            input.Stop();
            engine.Dispose();
            typing.Stop();
            UiLog.Stopped(logger);
        }
    }

    /// <summary>
    /// Windows is shutting down and gives the app five seconds. Ends the current message, lets go of every key and takes the
    /// hotkeys away, in at most 4.4 seconds. Does nothing during startup, when no key can have been typed yet.
    /// </summary>
    public void StopForWindows()
    {
        if (!Volatile.Read(ref isRunning))
        {
            return;
        }

        engine.CancelTyping();
        input.Stop();
        _ = engine.CancelAndWait(QuickChatEngine.ShutdownTimeout);
    }
}
