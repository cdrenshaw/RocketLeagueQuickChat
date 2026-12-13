using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using RocketLeagueQuickChat.Application;
using RocketLeagueQuickChat.Application.Chats;
using RocketLeagueQuickChat.Application.Configuration;
using RocketLeagueQuickChat.Application.Settings;
using RocketLeagueQuickChat.Domain.Chats;
using RocketLeagueQuickChat.Domain.Keys;
using RocketLeagueQuickChat.Domain.Settings;
using RocketLeagueQuickChat.Infrastructure.Persistence;
using RocketLeagueQuickChat.Infrastructure.Persistence.Mapping;
using RocketLeagueQuickChat.Infrastructure.Tests.Support;

namespace RocketLeagueQuickChat.Infrastructure.Tests.Persistence;

public sealed class DatabaseInitializerTests
{
    // Stands in for the detail, so a test can check the wording before it.
    private const string Detail = "\u0001";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private static string Before(string message) => message[..message.IndexOf(Detail, StringComparison.Ordinal)];

    [Fact]
    public async Task Initializing_creates_the_data_folder_and_the_database()
    {
        await using var test = await TestDatabase.CreateAsync(initialize: false);
        Assert.False(Directory.Exists(test.Paths.DataFolder));

        await test.Get<IDatabaseInitializer>().InitializeAsync(Token);

        Assert.True(File.Exists(test.Paths.DatabasePath));
        await using var db = await test.Get<IDbContextFactory<QuickChatDbContext>>().CreateDbContextAsync(Token);
        var ready = Assert.Single(test.LoggerFor<EfDatabaseInitializer>().Entries);
        Assert.Equal(3001, ready.EventId.Id);
        Assert.Equal($"Database ready: {db.Database.GetMigrations().Count()} migrations applied, settings row seeded: True", ready.Message);
    }

    // A first start stopped before its first migration was stored leaves a file with no tables.
    [Fact]
    public async Task An_empty_database_file_is_prepared()
    {
        await using var test = await TestDatabase.CreateAsync(initialize: false);
        Directory.CreateDirectory(test.Paths.DataFolder);
        await File.WriteAllBytesAsync(test.Paths.DatabasePath, [], Token);

        await test.Get<IDatabaseInitializer>().InitializeAsync(Token);

        Assert.Equal(AppSettings.Default, await test.Get<ISettingsRepository>().GetAsync(Token));
        Assert.Equal([3001], test.LoggerFor<EfDatabaseInitializer>().EventIds);
    }

    [Fact]
    public async Task Initializing_seeds_the_settings_row_from_the_Domain_defaults()
    {
        await using var test = await TestDatabase.CreateAsync();

        await using var db = await test.Get<IDbContextFactory<QuickChatDbContext>>().CreateDbContextAsync(Token);
        var row = Assert.Single(await db.Settings.AsNoTracking().ToListAsync(Token));
        var stored = SettingsMapper.FromRow(row);

        Assert.Equal(SettingsRow.SingleId, row.Id);
        Assert.Equal(AppSettings.Default, stored.Settings);
        Assert.Empty(stored.ResetParts);
    }

    [Fact]
    public async Task Initializing_again_keeps_every_chat_and_setting()
    {
        await using var test = await TestDatabase.CreateAsync();
        var chat = QuickChat.Create(Guid.NewGuid(), "GG", Channel.Team, new KeyChord(VirtualKeys.F13), isEnabled: true, sortOrder: 0).Value;
        var settings = AppSettings.Default with { IsEnabled = false, Theme = Theme.Dark };
        await test.Get<IQuickChatRepository>().SaveAsync(chat, Token);
        await test.Get<ISettingsRepository>().SaveAsync(settings, Token);

        await test.Get<IDatabaseInitializer>().InitializeAsync(Token);

        Assert.Equal([chat], (await test.Get<IQuickChatRepository>().ListAsync(Token)).Chats);
        Assert.Equal(settings, await test.Get<ISettingsRepository>().GetAsync(Token));
        var ready = test.LoggerFor<EfDatabaseInitializer>().Entries.Last(e => e.EventId.Id == 3001);
        Assert.Equal("Database ready: 0 migrations applied, settings row seeded: False", ready.Message);
    }

    [Fact]
    public async Task A_stale_migration_lock_is_cleared_before_migrating()
    {
        await using var test = await TestDatabase.CreateAsync();
        await test.ExecuteSqlAsync("INSERT INTO \"__EFMigrationsLock\" (\"Id\", \"Timestamp\") VALUES (1, '2026-01-01')");
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(Token);
        timeout.CancelAfter(TimeSpan.FromSeconds(10));

        await test.Get<IDatabaseInitializer>().InitializeAsync(timeout.Token);

        Assert.Contains(3002, test.LoggerFor<EfDatabaseInitializer>().EventIds);
    }

    [Fact]
    public async Task A_database_from_a_newer_version_is_refused_and_left_unchanged()
    {
        await using var test = await TestDatabase.CreateAsync();
        await test.ExecuteSqlAsync("INSERT INTO \"__EFMigrationsHistory\" VALUES ('29991231000000_Future', '99.0.0')");
        var before = await File.ReadAllBytesAsync(test.Paths.DatabasePath, Token);

        var exception = await Assert.ThrowsAsync<UserFacingException>(() => test.Get<IDatabaseInitializer>().InitializeAsync(Token));

        Assert.Equal(StorageMessages.NewerDatabase(test.Paths.DataFolder), exception.Message);
        Assert.Equal(before, await File.ReadAllBytesAsync(test.Paths.DatabasePath, Token));
        Assert.Contains(3004, test.LoggerFor<EfDatabaseInitializer>().EventIds);
    }

    [Fact]
    public async Task A_file_that_is_not_a_database_is_reported_as_damaged_and_kept()
    {
        await using var test = await TestDatabase.CreateAsync(initialize: false);
        Directory.CreateDirectory(test.Paths.DataFolder);
        await File.WriteAllTextAsync(test.Paths.DatabasePath, "Not a database, just text long enough to fill SQLite's header and more.", Token);
        var before = await File.ReadAllBytesAsync(test.Paths.DatabasePath, Token);

        var exception = await Assert.ThrowsAsync<UserFacingException>(() => test.Get<IDatabaseInitializer>().InitializeAsync(Token));

        Assert.Equal(StorageMessages.Damaged(test.Paths.DatabasePath), exception.Message);
        Assert.Equal(before, await File.ReadAllBytesAsync(test.Paths.DatabasePath, Token));
    }

    [Fact]
    public async Task A_read_only_database_is_reported_and_left_unchanged()
    {
        await using var test = await TestDatabase.CreateAsync();
        var before = await File.ReadAllBytesAsync(test.Paths.DatabasePath, Token);
        File.SetAttributes(test.Paths.DatabasePath, FileAttributes.ReadOnly);
        try
        {
            var exception = await Assert.ThrowsAsync<UserFacingException>(() => test.Get<IDatabaseInitializer>().InitializeAsync(Token));

            Assert.StartsWith(Before(StorageMessages.CouldNotOpen(test.Paths.DatabasePath, Detail)) + "SQLite Error 8", exception.Message, StringComparison.Ordinal);
            Assert.Equal(before, await File.ReadAllBytesAsync(test.Paths.DatabasePath, Token));
        }
        finally
        {
            File.SetAttributes(test.Paths.DatabasePath, FileAttributes.Normal);
        }
    }

    [Fact]
    public async Task A_data_folder_that_cannot_be_created_is_reported_with_its_path()
    {
        using var folder = new TempFolder();
        Directory.CreateDirectory(folder.Path);
        var file = Path.Combine(folder.Path, "file");
        await File.WriteAllTextAsync(file, "x", Token);
        var paths = new AppPaths(Path.Combine(file, "data"));
        await using var services = new ServiceCollection()
            .AddSingleton(typeof(ILogger<>), typeof(ListLogger<>))
            .AddInfrastructure(paths, "https://github.com/owner/repository")
            .BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });

        var exception = await Assert.ThrowsAsync<UserFacingException>(() => services.GetRequiredService<IDatabaseInitializer>().InitializeAsync(Token));

        Assert.StartsWith(Before(StorageMessages.CouldNotOpen(paths.DatabasePath, Detail)), exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Cancelling_initialization_throws_OperationCanceledException()
    {
        await using var test = await TestDatabase.CreateAsync(initialize: false);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => test.Get<IDatabaseInitializer>().InitializeAsync(new CancellationToken(canceled: true)));
    }

    [Fact]
    public async Task A_cancellation_the_token_did_not_cause_is_a_failure()
    {
        using var folder = new TempFolder();
        var paths = new AppPaths(folder.Path);
        var logger = new ListLogger<EfDatabaseInitializer>();
        var initializer = new EfDatabaseInitializer(new CancellingFactory(), paths, logger);

        var exception = await Assert.ThrowsAsync<UserFacingException>(() => initializer.InitializeAsync(Token));

        Assert.StartsWith(Before(StorageMessages.CouldNotPrepare(paths.DatabasePath, Detail)), exception.Message, StringComparison.Ordinal);
        Assert.IsType<OperationCanceledException>(exception.InnerException);
        Assert.Equal([3003], logger.EventIds);
    }

    [Fact]
    public async Task The_database_file_is_closed_between_calls()
    {
        await using var test = await TestDatabase.CreateAsync();
        var chats = test.Get<IQuickChatRepository>();
        await chats.SaveAsync(QuickChat.Create(Guid.NewGuid(), "GG", Channel.All, null, isEnabled: true, sortOrder: 0).Value, Token);
        await chats.ListAsync(Token);

        using (new FileStream(test.Paths.DatabasePath, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
        }

        Assert.Equal([AppPaths.DatabaseFileName], Directory.EnumerateFiles(test.Paths.DataFolder).Select(Path.GetFileName));
    }

    /// <summary>Fails the way a timeout inside EF would: an OperationCanceledException the caller's token didn't cause.</summary>
    private sealed class CancellingFactory : IDbContextFactory<QuickChatDbContext>
    {
        public QuickChatDbContext CreateDbContext() => throw new OperationCanceledException();
    }
}
