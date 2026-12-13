using Microsoft.Extensions.Time.Testing;
using RocketLeagueQuickChat.Application.Activity;
using RocketLeagueQuickChat.Application.Configuration;
using RocketLeagueQuickChat.Application.Tests.Fakes;
using RocketLeagueQuickChat.Application.Tests.TestSupport;
using RocketLeagueQuickChat.Domain.Keys;

namespace RocketLeagueQuickChat.Application.Tests.Configuration;

public sealed class ConfigurationLoaderTests : IDisposable
{
    private readonly FakeSettingsRepository settings = new() { Stored = TestChats.Settings };
    private readonly FakeQuickChatRepository chats = new();
    private readonly ActiveConfiguration configuration = new();
    private readonly ActivityFeed activity = new(new FakeTimeProvider(), new ListLogger<ActivityFeed>());
    private readonly ListLogger<ConfigurationLoader> logger = new();
    private readonly ConfigurationLoader loader;

    public ConfigurationLoaderTests() => loader = new ConfigurationLoader(settings, chats, configuration, activity, logger);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private IReadOnlyList<string> Texts => [.. activity.Entries.Select(e => e.Text)];

    public void Dispose() => configuration.Dispose();

    [Fact]
    public async Task Loading_publishes_settings_and_chats()
    {
        var second = TestChats.Chat("Nice shot!", TestChats.F14, sortOrder: 3);
        var first = TestChats.Chat("GG", TestChats.F13, sortOrder: 1);
        chats.Seed(second, first);

        await loader.LoadAsync(Token);

        Assert.Same(TestChats.Settings, configuration.Current.Settings);
        Assert.Equal([first, second], configuration.Current.Chats.Chats);
        Assert.Empty(activity.Entries);
        Assert.DoesNotContain(chats.Calls, c => c.StartsWith("Save", StringComparison.Ordinal));
        Assert.Contains(1401, logger.EventIds);
    }

    [Fact]
    public async Task Loading_called_from_the_UI_thread_reads_the_repositories_on_the_thread_pool()
    {
        chats.Seed(TestChats.Chat("GG", TestChats.F13));

        // The gate is free, so without a move to the thread pool the repositories would run on the calling thread.
        await CallerThread.Start(() => loader.LoadAsync(Token)).WaitAsync(TimeSpan.FromSeconds(10), Token);

        Assert.Equal(1, settings.GetCount);
        Assert.Equal(["ListAsync"], chats.Calls);
        Assert.Equal(0, settings.CallsOffThreadPool);
        Assert.Equal(0, chats.CallsOffThreadPool);
    }

    [Fact]
    public async Task Loading_raises_Changed_once()
    {
        chats.Seed(TestChats.Chat("GG", TestChats.F13));
        var raised = 0;
        configuration.Changed += (_, _) => raised++;

        await loader.LoadAsync(Token);

        Assert.Equal(1, raised);
    }

    [Fact]
    public async Task Clashing_stored_keys_are_dropped_saved_back_and_reported()
    {
        var first = TestChats.Chat("GG", TestChats.F13, sortOrder: 0);
        var sameKey = TestChats.Chat("Nice shot!", TestChats.F13, sortOrder: 1);
        var chatKey = TestChats.Chat("What a save!", new KeyChord(VirtualKeys.T), sortOrder: 2);
        var fine = TestChats.Chat("Thanks!", TestChats.F14, sortOrder: 3);
        chats.Seed(first, sameKey, chatKey, fine);

        await loader.LoadAsync(Token);

        var loaded = configuration.Current.Chats.Chats;
        Assert.Equal([first.Id, sameKey.Id, chatKey.Id, fine.Id], loaded.Select(c => c.Id));
        Assert.Equal([TestChats.F13, null, null, TestChats.F14], loaded.Select(c => c.Trigger));
        Assert.Equal([true, false, false, true], loaded.Select(c => c.IsEnabled));
        Assert.Equal([sameKey.WithoutTrigger().WithEnabled(false), chatKey.WithoutTrigger().WithEnabled(false)], chats.LastSaveMany);
        Assert.Equal(["2 quick chats lost their key because it clashed with another"], Texts);
        Assert.Equal(ActivityKind.Warning, Assert.Single(activity.Entries).Kind);
        Assert.Contains(1402, logger.EventIds);
    }

    [Fact]
    public async Task More_than_200_stored_chats_load_the_first_200_and_the_rest_lose_their_keys()
    {
        var stored = Enumerable.Range(0, 203)
            .Select(i => TestChats.Chat($"Chat {i}", i >= 200 ? new KeyChord((ushort)(VirtualKeys.F13 + i - 200)) : null, sortOrder: i))
            .ToList();
        chats.Seed(stored);

        await loader.LoadAsync(Token);

        Assert.Equal(stored.Take(200).Select(c => c.Id), configuration.Current.Chats.Chats.Select(c => c.Id));
        var rest = chats.LastSaveMany;
        Assert.NotNull(rest);
        Assert.Equal(stored.Skip(200).Select(c => c.Id), rest.Select(c => c.Id));
        Assert.All(rest, c => Assert.Null(c.Trigger));
        Assert.All(rest, c => Assert.False(c.IsEnabled));
        Assert.Equal(203, chats.Stored.Count);
        Assert.DoesNotContain(chats.Stored, c => c.Trigger is not null);
        var repaired = Assert.Single(logger.Entries, e => e.EventId.Id == 1402);
        Assert.Equal("Stored quick chats broke a rule: 0 lost their key, 3 were left out", repaired.Message);
        Assert.Equal(3, configuration.Current.NotLoadedCount);
    }

    [Fact]
    public async Task Chats_the_repository_could_not_load_are_reported()
    {
        chats.Seed(TestChats.Chat("GG", TestChats.F13));
        chats.Unreadable = 1;

        await loader.LoadAsync(Token);

        Assert.Equal(["1 quick chat couldn't be loaded because it breaks a newer rule"], Texts);
        Assert.Single(configuration.Current.Chats.Chats);
        Assert.Equal(1, configuration.Current.NotLoadedCount);
        Assert.Contains(1403, logger.EventIds);
    }

    [Fact]
    public async Task Keys_the_repository_dropped_are_reported()
    {
        chats.Seed(TestChats.Chat("GG"));
        chats.TriggersDropped = 2;

        await loader.LoadAsync(Token);

        Assert.Equal(["2 quick chats lost their key because it clashed with another"], Texts);
        Assert.DoesNotContain(1402, logger.EventIds);
    }

    [Fact]
    public async Task A_repository_failure_propagates_and_publishes_nothing()
    {
        chats.Seed(TestChats.Chat("GG", TestChats.F13));
        chats.FailNext(new IOException("The disk went away."));
        var raised = 0;
        configuration.Changed += (_, _) => raised++;

        await Assert.ThrowsAsync<IOException>(() => loader.LoadAsync(Token));

        Assert.Same(ConfigurationSnapshot.Empty, configuration.Current);
        Assert.Equal(0, raised);

        // The gate was released: a later load succeeds.
        await loader.LoadAsync(Token);
        Assert.Single(configuration.Current.Chats.Chats);
    }

    [Fact]
    public async Task A_failed_repair_write_propagates_and_publishes_nothing()
    {
        var first = TestChats.Chat("GG", TestChats.F13, sortOrder: 0);
        var sameKey = TestChats.Chat("Nice shot!", TestChats.F13, sortOrder: 1);
        chats.Seed(first, sameKey);
        chats.FailOn("SaveManyAsync", new IOException("The disk is full."));
        var raised = 0;
        configuration.Changed += (_, _) => raised++;

        await Assert.ThrowsAsync<IOException>(() => loader.LoadAsync(Token));

        Assert.Equal(["ListAsync", "SaveManyAsync(1)"], chats.Calls);
        Assert.Same(ConfigurationSnapshot.Empty, configuration.Current);
        Assert.Equal(0, raised);
        Assert.Equal([first, sameKey], chats.Stored);
        Assert.DoesNotContain(1401, logger.EventIds);

        // The gate was released: a later load repairs, saves and publishes.
        await loader.LoadAsync(Token);
        Assert.Equal([TestChats.F13, null], configuration.Current.Chats.Chats.Select(c => c.Trigger));
        Assert.Equal(1, raised);
    }
}
