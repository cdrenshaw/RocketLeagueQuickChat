using RocketLeagueQuickChat.Application.Configuration;
using RocketLeagueQuickChat.Application.Tests.TestSupport;

namespace RocketLeagueQuickChat.Application.Tests.Configuration;

public class ActiveConfigurationTests
{
    private static readonly TimeSpan Bound = TimeSpan.FromSeconds(10);

    [Fact]
    public void It_starts_with_the_empty_snapshot()
    {
        using var configuration = new ActiveConfiguration();

        Assert.Same(ConfigurationSnapshot.Empty, configuration.Current);
        Assert.False(configuration.Current.Settings.IsDisclosureAccepted);
        Assert.Empty(configuration.Current.Chats.Chats);
    }

    [Fact]
    public async Task Publishing_replaces_Current_and_raises_Changed()
    {
        using var configuration = new ActiveConfiguration();
        List<(object? Sender, ConfigurationSnapshot Snapshot)> raised = [];
        configuration.Changed += (sender, snapshot) => raised.Add((sender, snapshot));
        var snapshot = TestChats.Snapshot(TestChats.Chat("GG", TestChats.F13));

        await TestConfiguration.Publish(configuration, snapshot);

        Assert.Same(snapshot, configuration.Current);
        var (sender, published) = Assert.Single(raised);
        Assert.Same(configuration, sender);
        Assert.Same(snapshot, published);
    }

    [Fact]
    public async Task Changed_is_raised_after_Current_is_updated()
    {
        using var configuration = new ActiveConfiguration();
        ConfigurationSnapshot? currentInHandler = null;
        configuration.Changed += (_, _) => currentInHandler = configuration.Current;
        var snapshot = TestChats.Snapshot(TestChats.Chat("GG", TestChats.F13));

        await TestConfiguration.Publish(configuration, snapshot);

        Assert.Same(snapshot, currentInHandler);
    }

    [Fact]
    public async Task Updates_run_one_at_a_time()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        using var configuration = new ActiveConfiguration();
        var first = await configuration.BeginUpdateAsync(cancellationToken);

        var waiting = configuration.BeginUpdateAsync(cancellationToken);

        Assert.False(waiting.IsCompleted);

        first.Dispose();
        using var second = await waiting.WaitAsync(Bound, cancellationToken);
        var snapshot = TestChats.Snapshot(TestChats.Chat("GG", TestChats.F13));
        second.Publish(snapshot);

        Assert.Same(snapshot, configuration.Current);
    }

    [Fact]
    public async Task Cancelling_a_waiting_update_throws_OperationCanceledException()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        using var configuration = new ActiveConfiguration();
        using var cancellation = new CancellationTokenSource();
        var first = await configuration.BeginUpdateAsync(cancellationToken);

        var waiting = configuration.BeginUpdateAsync(cancellation.Token);
        await cancellation.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => waiting.WaitAsync(Bound, cancellationToken));

        // The cancelled wait took nothing: once the first update ends, the next one starts.
        first.Dispose();
        using var next = await configuration.BeginUpdateAsync(cancellationToken).WaitAsync(Bound, cancellationToken);
        Assert.Same(ConfigurationSnapshot.Empty, next.Current);
    }

    [Fact]
    public async Task Publishing_after_the_update_ends_throws()
    {
        using var configuration = new ActiveConfiguration();
        var update = await configuration.BeginUpdateAsync(TestContext.Current.CancellationToken);
        update.Dispose();

        Assert.Throws<ObjectDisposedException>(() => update.Publish(TestChats.Snapshot()));
        Assert.Same(ConfigurationSnapshot.Empty, configuration.Current);
    }

    [Fact]
    public async Task Disposing_twice_is_harmless()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var configuration = new ActiveConfiguration();

        // An update released twice frees the gate once: the second update still holds it alone.
        var first = await configuration.BeginUpdateAsync(cancellationToken);
        first.Dispose();
        first.Dispose();
        var second = await configuration.BeginUpdateAsync(cancellationToken).WaitAsync(Bound, cancellationToken);
        Assert.False(configuration.BeginUpdateAsync(cancellationToken).IsCompleted);
        second.Dispose();

        configuration.Dispose();
        configuration.Dispose();
    }
}
