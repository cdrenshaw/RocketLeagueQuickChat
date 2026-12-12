using System.Security.AccessControl;
using System.Security.Principal;
using RocketLeagueQuickChat.Infrastructure.Windows.Startup;

namespace RocketLeagueQuickChat.Infrastructure.Windows.Tests.Startup;

public sealed class SingleInstanceGuardTests
{
    private readonly string name = $@"Local\RLQC-Test-{Guid.NewGuid():N}";

    // Compared, never opened. With a Global\ prefix, one signed-in player would keep another from starting the app.
    [Fact]
    public void The_real_name_belongs_to_this_Windows_session() =>
        Assert.Equal(@"Local\RLQC-dccfda72-ca51-4d2b-a66a-57cda5374517", InstanceNames.Mutex);

    [Fact]
    public void Only_the_first_gets_the_guard()
    {
        using var first = SingleInstanceGuard.TryAcquire(name);

        Assert.NotNull(first);
        Assert.Null(SingleInstanceGuard.TryAcquire(name));
    }

    // A second start that gets no answer tries once more, because the first may have been exiting.
    [Fact]
    public void Being_refused_leaves_nothing_behind_that_would_refuse_the_next_try()
    {
        var first = SingleInstanceGuard.TryAcquire(name);
        Assert.NotNull(first);
        Assert.Null(SingleInstanceGuard.TryAcquire(name));
        first.Dispose();

        using var retry = SingleInstanceGuard.TryAcquire(name);

        Assert.NotNull(retry);
    }

    // What the mutex of an instance started as administrator looks like from here.
    [Fact]
    public void A_mutex_that_isnt_ours_to_open_means_another_instance_is_running()
    {
        var security = new MutexSecurity();
        security.AddAccessRule(new MutexAccessRule(new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null), MutexRights.FullControl, AccessControlType.Allow));
        using var theirs = MutexAcl.Create(initiallyOwned: false, name, out _, security);

        Assert.Null(SingleInstanceGuard.TryAcquire(name));
    }

    [Fact]
    public void Letting_it_go_on_another_thread_lets_the_next_one_in()
    {
        var first = SingleInstanceGuard.TryAcquire(name);
        Assert.NotNull(first);
        var thread = new Thread(first.Dispose);
        thread.Start();
        thread.Join();

        using var second = SingleInstanceGuard.TryAcquire(name);

        Assert.NotNull(second);
    }

    // A mutex whose owner's thread ended would be abandoned. This one is never owned.
    [Fact]
    public void A_thread_that_ends_holding_the_guard_changes_nothing()
    {
        SingleInstanceGuard? first = null;
        var thread = new Thread(() => first = SingleInstanceGuard.TryAcquire(name));
        thread.Start();
        thread.Join();

        Assert.NotNull(first);
        Assert.Null(SingleInstanceGuard.TryAcquire(name));
        first.Dispose();
    }
}
