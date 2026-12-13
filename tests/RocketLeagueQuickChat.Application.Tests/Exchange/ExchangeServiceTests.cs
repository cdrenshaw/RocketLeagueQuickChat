using Microsoft.Extensions.Time.Testing;
using RocketLeagueQuickChat.Application.Configuration;
using RocketLeagueQuickChat.Application.Exchange;
using RocketLeagueQuickChat.Application.Tests.Fakes;
using RocketLeagueQuickChat.Application.Tests.TestSupport;
using RocketLeagueQuickChat.Domain.Chats;
using RocketLeagueQuickChat.Domain.Keys;

namespace RocketLeagueQuickChat.Application.Tests.Exchange;

public sealed class ExchangeServiceTests : IDisposable
{
    private const string ExportPath = @"C:\exports\quick-chats.json";

    private static readonly DateTimeOffset Now = new(2026, 12, 11, 23, 30, 0, TimeSpan.Zero);

    private readonly FakeQuickChatExchange exchange = new();
    private readonly FakeQuickChatRepository chats = new();
    private readonly ActiveConfiguration configuration = new();
    private readonly FakeTimeProvider time = new(Now);
    private readonly ListLogger<ExchangeService> logger = new();
    private readonly ExchangeService service;

    public ExchangeServiceTests() => service = new ExchangeService(exchange, chats, configuration, time, logger);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public void Dispose() => configuration.Dispose();

    [Fact]
    public async Task Export_writes_every_chat_in_order_with_lowercase_channels_and_key_names()
    {
        var second = TestChats.Chat("Nice shot!", channel: Channel.All, enabled: false, sortOrder: 2);
        var first = TestChats.Chat("GG", new KeyChord(VirtualKeys.F13, KeyModifiers.Control), Channel.Team, sortOrder: 1);
        await Use(second, first);

        var count = await service.ExportAsync(ExportPath, Token);

        Assert.Equal(2, count);
        var (path, document) = Assert.Single(exchange.Written);
        Assert.Equal(ExportPath, path);
        Assert.Equal(
            [new ExchangeItem("GG", "team", "Ctrl+F13", true), new ExchangeItem("Nice shot!", "all", null, false)],
            document.QuickChats);
        Assert.Contains(2201, logger.EventIds);
    }

    [Fact]
    public async Task Export_stamps_the_time_and_schema_version()
    {
        await Use(TestChats.Chat("GG", TestChats.F13));

        _ = await service.ExportAsync(ExportPath, Token);

        var document = Assert.Single(exchange.Written).Document;
        Assert.Equal(ExchangeFormat.CurrentSchemaVersion, document.SchemaVersion);
        Assert.Equal(Now, document.ExportedAt);
    }

    [Fact]
    public void The_suggested_file_name_uses_the_local_date()
    {
        // 23:30 UTC on 11 December is already 12 December ten hours east.
        time.SetLocalTimeZone(TimeZoneInfo.CreateCustomTimeZone("Test+10", TimeSpan.FromHours(10), "Test+10", "Test+10"));

        Assert.Equal("quick-chats-2026-12-12.json", service.SuggestedFileName());
    }

    [Fact]
    public async Task Preview_plans_both_modes_and_writes_nothing()
    {
        var existing = TestChats.Chat("GG", TestChats.F13);
        var before = await Use(existing);
        exchange.Document = Document(new ExchangeItem("GG", "all", "F13", true), new ExchangeItem("Nice shot!", "team", "F14", true));

        var preview = await service.PreviewImportAsync(ExportPath, Token);

        Assert.Same(exchange.Document, preview.Document);
        Assert.Equal((ImportMode.Add, 1, 1, 1), (preview.Add.Mode, preview.Add.ExistingCount, preview.Add.ImportedCount, preview.Add.DuplicateCount));
        Assert.Equal((ImportMode.Replace, 1, 2, 0), (preview.Replace.Mode, preview.Replace.ExistingCount, preview.Replace.ImportedCount, preview.Replace.DuplicateCount));
        Assert.Empty(chats.Calls);
        Assert.Empty(exchange.Written);
        Assert.Same(before, configuration.Current);
        Assert.Contains(2203, logger.EventIds);
    }

    [Fact]
    public async Task A_file_with_more_than_200_items_fails_the_preview()
    {
        await Use();
        exchange.Document = Document([.. Enumerable.Range(0, ExchangeFormat.MaxQuickChats + 1).Select(i => new ExchangeItem($"Chat {i}", "all", null, true))]);

        var exception = await Assert.ThrowsAsync<UserFacingException>(() => service.PreviewImportAsync(ExportPath, Token));

        Assert.Equal(ExchangeFormat.TooManyMessage, exception.Message);
        Assert.Empty(chats.Calls);
    }

    [Fact]
    public async Task Importing_in_add_mode_saves_only_the_new_chats_and_publishes()
    {
        var existing = TestChats.Chat("GG", TestChats.F13, sortOrder: 0);
        await Use(existing);
        var document = Document(new ExchangeItem("Nice shot!", "team", "F14", true), new ExchangeItem("Thanks!", "all", null, true));

        var plan = await service.ImportAsync(document, ImportMode.Add, Token);

        Assert.Equal(["SaveManyAsync(2)"], chats.Calls);
        Assert.Equal(plan.NewChats, chats.LastSaveMany);
        Assert.Null(chats.LastReplaceAll);
        Assert.Same(plan.Result, configuration.Current.Chats);
        Assert.Equal(["GG", "Nice shot!", "Thanks!"], configuration.Current.Chats.Chats.Select(c => c.Message));
        var logged = Assert.Single(logger.Entries, e => e.EventId.Id == 2202);
        Assert.Equal("Imported in Add mode: 2 in, 0 without a key, 0 duplicates, 0 rejected", logged.Message);
    }

    [Fact]
    public async Task Importing_in_replace_mode_replaces_everything()
    {
        await Use(TestChats.Chat("GG", TestChats.F13, sortOrder: 0), TestChats.Chat("Old", sortOrder: 1));
        var document = Document(new ExchangeItem("Nice shot!", "team", "F13", true));

        var plan = await service.ImportAsync(document, ImportMode.Replace, Token);

        Assert.Equal(["ReplaceAllAsync(1)"], chats.Calls);
        Assert.Equal(plan.Result.Chats, chats.LastReplaceAll);
        Assert.Equal(["Nice shot!"], configuration.Current.Chats.Chats.Select(c => c.Message));
        Assert.Equal(TestChats.F13, configuration.Current.Chats.Chats[0].Trigger);
        Assert.Equal(["Nice shot!"], chats.Stored.Select(c => c.Message));
    }

    [Theory]
    [InlineData(ImportMode.Add)]
    [InlineData(ImportMode.Replace)]
    public async Task An_import_that_fails_to_store_publishes_nothing(ImportMode mode)
    {
        var existing = TestChats.Chat("GG", TestChats.F13, sortOrder: 0);
        var before = await Use(existing);
        var document = Document(new ExchangeItem("Nice shot!", "team", "F14", true));
        var raised = 0;
        configuration.Changed += (_, _) => raised++;
        chats.FailNext(new IOException("The disk is full."));

        await Assert.ThrowsAsync<IOException>(() => service.ImportAsync(document, mode, Token));

        Assert.Same(before, configuration.Current);
        Assert.Equal(0, raised);
        Assert.Equal([existing], chats.Stored);
        Assert.DoesNotContain(2202, logger.EventIds);

        // The gate was released: a later import goes through.
        var plan = await service.ImportAsync(document, mode, Token);
        Assert.Same(plan.Result, configuration.Current.Chats);
        Assert.Equal(1, raised);
    }

    [Theory]
    [InlineData("Export")]
    [InlineData("Preview")]
    [InlineData("ImportAdd")]
    [InlineData("ImportReplace")]
    public async Task A_call_from_the_UI_thread_reaches_the_file_and_the_database_on_the_thread_pool(string operation)
    {
        await Use(TestChats.Chat("GG", TestChats.F13, sortOrder: 0));
        var document = Document(new ExchangeItem("Nice shot!", "team", "F14", true));
        exchange.Document = document;
        Func<Task> call = operation switch
        {
            "Export" => () => service.ExportAsync(ExportPath, Token),
            "Preview" => () => service.PreviewImportAsync(ExportPath, Token),
            "ImportAdd" => () => service.ImportAsync(document, ImportMode.Add, Token),
            "ImportReplace" => () => service.ImportAsync(document, ImportMode.Replace, Token),
            _ => throw new ArgumentOutOfRangeException(nameof(operation), operation, null),
        };

        // Nothing here waits, so without a move to the thread pool every port would run on the calling thread.
        await CallerThread.Start(call).WaitAsync(TimeSpan.FromSeconds(10), Token);

        Assert.Equal(1, exchange.Written.Count + exchange.ReadCount + chats.Calls.Count);
        Assert.Equal(0, exchange.CallsOffThreadPool);
        Assert.Equal(0, chats.CallsOffThreadPool);
    }

    [Fact]
    public async Task Import_replans_against_the_latest_chats()
    {
        await Use();
        exchange.Document = Document(new ExchangeItem("GG", "all", "F13", true));
        var preview = await service.PreviewImportAsync(ExportPath, Token);
        Assert.Equal(ImportItemFate.Imported, Assert.Single(preview.Add.Items).Fate);

        // Meanwhile the player gives F13 to another quick chat.
        var taken = TestChats.Chat("Nice shot!", TestChats.F13);
        await TestConfiguration.Publish(configuration, TestChats.Snapshot(taken));
        var plan = await service.ImportAsync(preview.Document, ImportMode.Add, Token);

        var item = Assert.Single(plan.Items);
        Assert.Equal(ImportItemFate.ImportedWithoutKey, item.Fate);
        Assert.Equal("F13 is already used by \"Nice shot!\".", item.Reason);
        Assert.Equal(TestChats.F13, configuration.Current.Chats.Find(taken.Id)?.Trigger);
    }

    /// <summary>Replacing deletes what couldn't be loaded too. Adding leaves it where it is.</summary>
    [Theory]
    [InlineData(ImportMode.Add, 2)]
    [InlineData(ImportMode.Replace, 0)]
    public async Task Only_replacing_ends_what_could_not_be_loaded(ImportMode mode, int left)
    {
        await TestConfiguration.Publish(configuration, TestChats.Snapshot() with { NotLoadedCount = 2 });

        _ = await service.ImportAsync(Document(new ExchangeItem("GG", "all", "F13", true)), mode, Token);

        Assert.Equal(left, configuration.Current.NotLoadedCount);
        Assert.Single(configuration.Current.Chats.Chats);
    }

    [Fact]
    public async Task Replace_with_nothing_importable_throws_and_keeps_the_chats()
    {
        var before = await Use(TestChats.Chat("GG", TestChats.F13));
        var document = Document(new ExchangeItem(null, "all", null, true), new ExchangeItem("Nice shot!", "global", null, true));

        var exception = await Assert.ThrowsAsync<UserFacingException>(() => service.ImportAsync(document, ImportMode.Replace, Token));

        Assert.Equal(ExchangeService.NothingToImportMessage, exception.Message);
        Assert.Empty(chats.Calls);
        Assert.Same(before, configuration.Current);
    }

    [Fact]
    public async Task Add_with_nothing_new_writes_nothing()
    {
        var before = await Use(TestChats.Chat("GG", TestChats.F13));
        var document = Document(new ExchangeItem("GG", "all", "F13", true));

        var plan = await service.ImportAsync(document, ImportMode.Add, Token);

        Assert.Equal(0, plan.ImportedCount);
        Assert.Equal(1, plan.DuplicateCount);
        Assert.Empty(chats.Calls);
        Assert.Same(before, configuration.Current);
    }

    [Fact]
    public async Task A_file_problem_from_the_port_reaches_the_caller_unchanged()
    {
        await Use();
        var problem = new UserFacingException(ExchangeFormat.NewerVersionMessage);
        exchange.ReadFailure = problem;

        var exception = await Assert.ThrowsAsync<UserFacingException>(() => service.PreviewImportAsync(ExportPath, Token));

        Assert.Same(problem, exception);
    }

    private static ExchangeDocument Document(params ExchangeItem[] items) => new(1, null, items);

    /// <summary>Publishes the test settings with <paramref name="existing"/> and stores them; returns the snapshot.</summary>
    private async Task<ConfigurationSnapshot> Use(params QuickChat[] existing)
    {
        var snapshot = TestChats.Snapshot(existing);
        chats.Seed(existing);
        await TestConfiguration.Publish(configuration, snapshot);
        return snapshot;
    }
}
