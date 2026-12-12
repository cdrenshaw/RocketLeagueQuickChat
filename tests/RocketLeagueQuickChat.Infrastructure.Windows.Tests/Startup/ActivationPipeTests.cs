using System.Diagnostics;
using System.IO.Pipes;
using System.Security.AccessControl;
using System.Security.Principal;
using RocketLeagueQuickChat.Infrastructure.Windows.Startup;
using RocketLeagueQuickChat.Infrastructure.Windows.Tests.Support;
using Windows.Win32;

namespace RocketLeagueQuickChat.Infrastructure.Windows.Tests.Startup;

public sealed class ActivationPipeTests : IDisposable
{
    private static readonly TimeSpan Generous = TimeSpan.FromSeconds(5);

    private readonly string name = $"RLQC-Test-{Guid.NewGuid():N}";
    private readonly ListLogger<ActivationPipe> logger = new();
    private readonly ActivationPipe pipe;
    private readonly SemaphoreSlim activated = new(0);

    public ActivationPipeTests()
    {
        pipe = new ActivationPipe(logger, name);
        pipe.Activated += (_, _) => activated.Release();
    }

    public void Dispose()
    {
        pipe.Dispose();
        activated.Dispose();
    }

    [Fact]
    public void Every_start_of_the_app_asks_for_the_window_once()
    {
        pipe.Start();

        for (var i = 0; i < 5; i++)
        {
            Assert.True(ActivationPipe.Signal(name, Generous));
            Assert.True(activated.Wait(Generous, TestContext.Current.CancellationToken));
        }

        Assert.Equal(0, activated.CurrentCount);
    }

    [Fact]
    public void Nobody_listening_is_a_no_within_the_limit()
    {
        var start = Stopwatch.GetTimestamp();

        Assert.False(ActivationPipe.Signal(name, TimeSpan.FromMilliseconds(200)));

        Assert.True(Stopwatch.GetElapsedTime(start) < TimeSpan.FromSeconds(2));
    }

    [Fact]
    public void A_first_instance_that_never_reads_is_a_no_within_the_limit()
    {
        using var hung = Server();
        var answer = true;
        var signaling = new Thread(() => answer = ActivationPipe.Signal(name, TimeSpan.FromMilliseconds(200))) { IsBackground = true };

        signaling.Start();

        Assert.True(signaling.Join(Generous));
        Assert.False(answer);
    }

    [Fact]
    public async Task A_first_instance_that_goes_away_is_a_no()
    {
        using var server = Server();
        var leaving = server.WaitForConnectionAsync(TestContext.Current.CancellationToken).ContinueWith(_ => server.Dispose(), TaskScheduler.Default);

        Assert.False(ActivationPipe.Signal(name, Generous));
        await leaving.WaitAsync(Generous, TestContext.Current.CancellationToken);
    }

    // What the pipe of an instance started as administrator looks like from here.
    [Fact]
    public void A_pipe_that_isnt_ours_is_a_no()
    {
        var security = new PipeSecurity();
        security.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null), PipeAccessRights.FullControl, AccessControlType.Allow));
        using var theirs = NamedPipeServerStreamAcl.Create(name, PipeDirection.In, 1, PipeTransmissionMode.Byte, PipeOptions.None, 0, 0, security);

        Assert.False(ActivationPipe.Signal(name, TimeSpan.FromMilliseconds(200)));
    }

    [Fact]
    public void Only_this_Windows_user_may_connect()
    {
        pipe.Start();
        using var client = Connect();

        var rules = client.GetAccessControl().GetAccessRules(includeExplicit: true, includeInherited: true, typeof(SecurityIdentifier));

        using var identity = WindowsIdentity.GetCurrent();
        Assert.NotEmpty(rules);
        Assert.All(rules.Cast<PipeAccessRule>(), rule => Assert.Equal(identity.Owner, rule.IdentityReference));
    }

    [Fact]
    public void A_client_that_leaves_or_says_something_else_is_ignored()
    {
        pipe.Start();
        using (var silent = Connect())
        {
        }

        using (var other = Connect())
        {
            other.WriteByte(2);
        }

        Assert.True(ActivationPipe.Signal(name, Generous));
        Assert.True(activated.Wait(Generous, TestContext.Current.CancellationToken));

        // One client at a time: once the next one is in, everything from those before it has been raised.
        using var next = Connect();
        Assert.Equal(0, activated.CurrentCount);
    }

    // It can come and go between the pipe's creation and the wait for it.
    [Fact]
    public async Task A_client_that_left_before_the_wait_is_only_logged()
    {
        using var server = Server();
        using (var gone = Connect())
        {
        }

        Assert.False(await pipe.ReadsShowWindowAsync(server, TestContext.Current.CancellationToken));
        Assert.Equal([4203], logger.EventIds);
    }

    [Fact]
    public void A_client_that_says_nothing_holds_the_pipe_for_a_second_at_most()
    {
        pipe.Start();
        using var silent = Connect();

        // The real second start waits no longer than this.
        Assert.True(ActivationPipe.Signal(name, ActivationPipe.SignalTimeout));

        Assert.True(activated.Wait(Generous, TestContext.Current.CancellationToken));
        Assert.Contains(4203, logger.EventIds);
    }

    [Fact]
    public void A_handler_that_throws_doesnt_stop_the_listening()
    {
        pipe.Activated += (_, _) => throw new InvalidOperationException("A handler's bug.");
        pipe.Start();

        Assert.True(ActivationPipe.Signal(name, Generous));
        Assert.True(ActivationPipe.Signal(name, Generous));

        Assert.True(activated.Wait(Generous, TestContext.Current.CancellationToken));
        Assert.True(activated.Wait(Generous, TestContext.Current.CancellationToken));
        Assert.Contains(4204, logger.EventIds);
    }

    [Fact]
    public void A_name_someone_else_took_is_logged_and_not_listened_on()
    {
        using var squatter = new NamedPipeServerStream(name, PipeDirection.In, 1);

        pipe.Start();

        Assert.True(SpinWait.SpinUntil(() => logger.EventIds.Contains(4202), Generous));
    }

    [Fact]
    public void Disposing_stops_the_listening()
    {
        pipe.Start();
        Assert.True(ActivationPipe.Signal(name, Generous));

        pipe.Dispose();
        pipe.Dispose();

        // The name is free again, and a normal exit isn't a failure.
        using (var next = Server())
        {
        }

        Assert.DoesNotContain(logger.EventIds, id => id is 4202 or 4203);
        _ = Assert.Throws<ObjectDisposedException>(pipe.Start);
    }

    // At exit, Dispose runs on the UI thread, which is what a handler that broke the rule may be waiting for.
    [Fact]
    public void A_handler_that_blocks_doesnt_keep_the_app_from_exiting()
    {
        using var entered = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        pipe.Activated += (_, _) =>
        {
            entered.Set();
            release.Wait();
        };
        pipe.Start();
        Assert.True(ActivationPipe.Signal(name, Generous));
        Assert.True(entered.Wait(Generous, TestContext.Current.CancellationToken));

        var disposing = new Thread(pipe.Dispose) { IsBackground = true };
        disposing.Start();
        var returned = disposing.Join(Generous);
        release.Set();
        disposing.Join();

        Assert.True(returned);
    }

    [Fact]
    public void It_starts_once()
    {
        pipe.Start();

        _ = Assert.Throws<InvalidOperationException>(pipe.Start);
    }

    [Fact]
    public void The_real_name_carries_this_Windows_session()
    {
        Assert.True(PInvoke.ProcessIdToSessionId((uint)Environment.ProcessId, out var session));
        Assert.Equal($"RLQC-{session}-dccfda72-ca51-4d2b-a66a-57cda5374517", InstanceNames.Pipe);
    }

    /// <summary>A first instance's pipe, as the app creates it, that only the test reads.</summary>
    private NamedPipeServerStream Server() =>
        new(name, PipeDirection.In, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly | PipeOptions.FirstPipeInstance);

    private NamedPipeClientStream Connect()
    {
        var client = new NamedPipeClientStream(".", name, PipeDirection.Out, PipeOptions.CurrentUserOnly);
        client.Connect(Generous);
        return client;
    }
}
