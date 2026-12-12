using System.IO.Pipes;
using Microsoft.Extensions.Logging;
using Windows.Win32;

namespace RocketLeagueQuickChat.Infrastructure.Windows.Startup;

/// <summary>
/// How a second start of the app brings up the window of the first: it connects to a named pipe and sends one byte. Only
/// the same Windows user, at the same elevation, can connect, and the byte can only ever mean "show your window".
/// </summary>
public sealed class ActivationPipe : IDisposable
{
    private const byte ShowWindow = 1;

    /// <summary>How long a connected client may take to send its byte before it's dropped for the next one.</summary>
    private static readonly TimeSpan ReadTimeout = TimeSpan.FromSeconds(1);

    /// <summary>How long a second start waits in all: longer than a silent client can hold the pipe.</summary>
    internal static readonly TimeSpan SignalTimeout = TimeSpan.FromSeconds(2);

    private readonly ILogger<ActivationPipe> logger;
    private readonly string? name;
    private readonly CancellationTokenSource stopping = new();
    private Task? listening;
    private int disposed;

    public ActivationPipe(ILogger<ActivationPipe> logger)
        : this(logger, name: null)
    {
    }

    internal ActivationPipe(ILogger<ActivationPipe> logger, string? name)
    {
        this.logger = logger;
        this.name = name;
    }

    /// <summary>The app was started again. Raised on a thread pool thread; a handler must not block.</summary>
    public event EventHandler? Activated;

    /// <summary>
    /// In the second instance: asks the first to show its window, and lets it take the foreground. False when it doesn't
    /// answer within two seconds. Never throws for a pipe that's missing, busy or someone else's.
    /// </summary>
    public static bool SignalRunningInstance()
    {
        // Only a program the player has just started may pass the foreground on, so it must happen here, before the signal.
        // ASFW_ANY lets any program take it, until the player's next input. Naming the first instance alone would need its
        // process id and one more import, for a grant that is best effort either way.
        _ = PInvoke.AllowSetForegroundWindow(PInvoke.ASFW_ANY);
        return Signal(InstanceNames.Pipe, SignalTimeout);
    }

    /// <summary>In the first instance: listens until disposed. Once only; subscribe to <see cref="Activated"/> first.</summary>
    public void Start()
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref disposed) != 0, this);
        if (listening is not null)
        {
            throw new InvalidOperationException("The activation pipe has already been started.");
        }

        listening = Task.Run(() => ListenAsync(stopping.Token));
    }

    /// <summary>Stops listening. Idempotent.</summary>
    public void Dispose()
    {
        if (Interlocked.Exchange(ref disposed, 1) != 0)
        {
            return;
        }

        stopping.Cancel();

        // It never fails: ListenAsync catches everything.
        _ = listening?.Wait(ReadTimeout);
        stopping.Dispose();
    }

    internal static bool Signal(string name, TimeSpan timeout)
    {
        try
        {
            using var limit = new CancellationTokenSource(timeout);
            using var client = new NamedPipeClientStream(".", name, PipeDirection.Out, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
            client.Connect(timeout);

            // The pipe has no buffer, so this waits until the first instance reads the byte. One that hangs never does.
            client.WriteAsync(new[] { ShowWindow }, limit.Token).AsTask().GetAwaiter().GetResult();
            return true;
        }
        catch (Exception exception) when (exception is TimeoutException or OperationCanceledException or IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>A new pipe for each client, so a broken connection leaves nothing behind.</summary>
    private async Task ListenAsync(CancellationToken cancellationToken)
    {
        try
        {
            var pipeName = name ?? InstanceNames.Pipe;
            while (true)
            {
                var server = new NamedPipeServerStream(
                    pipeName,
                    PipeDirection.In,
                    maxNumberOfServerInstances: 1,
                    PipeTransmissionMode.Byte,
                    PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly | PipeOptions.FirstPipeInstance);
                await using (server.ConfigureAwait(false))
                {
                    if (await ReadsShowWindowAsync(server, cancellationToken).ConfigureAwait(false))
                    {
                        RaiseActivated();
                    }
                }
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Disposed.
        }
        catch (Exception exception)
        {
            StartupLog.CantListen(logger, exception);
        }
    }

    internal async Task<bool> ReadsShowWindowAsync(NamedPipeServerStream server, CancellationToken cancellationToken)
    {
        try
        {
            await server.WaitForConnectionAsync(cancellationToken).ConfigureAwait(false);
            using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            limit.CancelAfter(ReadTimeout);
            var message = new byte[1];
            return await server.ReadAsync(message, limit.Token).ConfigureAwait(false) == 1 && message[0] == ShowWindow;
        }
        catch (Exception exception) when (exception is IOException or OperationCanceledException && !cancellationToken.IsCancellationRequested)
        {
            // The client left, or sent nothing in time.
            StartupLog.ClientFailed(logger, exception);
            return false;
        }
    }

    private void RaiseActivated()
    {
        StartupLog.Activated(logger);
        try
        {
            Activated?.Invoke(this, EventArgs.Empty);
        }
        catch (Exception exception)
        {
            StartupLog.ActivatedHandlerFailed(logger, exception);
        }
    }
}
