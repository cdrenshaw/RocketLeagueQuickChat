using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using RocketLeagueQuickChat.Application.Chats;
using RocketLeagueQuickChat.Domain.Chats;
using RocketLeagueQuickChat.Domain.Keys;
using RocketLeagueQuickChat.Infrastructure.Persistence;
using RocketLeagueQuickChat.Infrastructure.Tests.Support;

namespace RocketLeagueQuickChat.Infrastructure.Tests.Persistence;

public sealed class MigrationTests
{
    private const int Constraint = 19;
    private const int ConstraintCheck = 275;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private static QuickChat Chat(string message, KeyChord? trigger = null) =>
        QuickChat.Create(Guid.NewGuid(), message, Channel.Team, trigger, isEnabled: true, sortOrder: 0).Value;

    // ADR 0004: a test fails when the model changes without a migration.
    [Fact]
    public void The_model_has_no_changes_missing_from_a_migration()
    {
        using var db = new DesignTimeQuickChatDbContextFactory().CreateDbContext([]);

        Assert.False(db.Database.HasPendingModelChanges());
    }

    [Fact]
    public async Task Migrating_an_empty_folder_creates_the_quick_chat_and_settings_tables()
    {
        await using var test = await TestDatabase.CreateAsync();

        await using var db = await test.Get<IDbContextFactory<QuickChatDbContext>>().CreateDbContextAsync(Token);
        var tables = await db.Database
            .SqlQuery<string>($"SELECT name AS \"Value\" FROM sqlite_master WHERE type = 'table'")
            .ToListAsync(Token);
        var applied = await db.Database.GetAppliedMigrationsAsync(Token);

        Assert.Contains("QuickChats", tables);
        Assert.Contains("Settings", tables);
        Assert.Equal(db.Database.GetMigrations(), applied);
    }

    [Fact]
    public async Task Two_chats_can_have_no_trigger_but_not_the_same_one()
    {
        await using var test = await TestDatabase.CreateAsync();
        var chats = test.Get<IQuickChatRepository>();
        var first = Chat("GG");
        var second = Chat("Nice shot!");
        var third = Chat("What a save!", new KeyChord(VirtualKeys.F13));
        await chats.SaveAsync(first, Token);
        await chats.SaveAsync(second, Token);
        await chats.SaveAsync(third, Token);

        var exception = await Assert.ThrowsAsync<DbUpdateException>(() => chats.SaveAsync(Chat("Thanks!", new KeyChord(VirtualKeys.F13)), Token));

        var sqlite = Assert.IsType<SqliteException>(exception.InnerException);
        Assert.Equal(Constraint, sqlite.SqliteErrorCode);
        Assert.Equal(3, (await test.RowsAsync()).Count);
    }

    [Fact]
    public async Task The_settings_table_refuses_a_second_row()
    {
        await using var test = await TestDatabase.CreateAsync();

        var exception = await Assert.ThrowsAsync<SqliteException>(() => test.ExecuteSqlAsync(
            """
            INSERT INTO "Settings" ("Id", "IsEnabled", "OnlyWhenGameFocused", "AllChatKey", "TeamChatKey", "PartyChatKey",
                "ChatOpenWaitMs", "BatchPauseMs", "PressesOnly", "GameProcessName", "GameTitlePrefix", "Theme",
                "CheckForUpdates", "DisclosureAcceptedVersion", "CloseNoticeShown")
            VALUES (2, 1, 1, 84, 89, NULL, 25, 10, 1, 'RocketLeague.exe', 'Rocket League', 0, 1, 0, 0)
            """));

        Assert.Equal(Constraint, exception.SqliteErrorCode);
        Assert.Equal(ConstraintCheck, exception.SqliteExtendedErrorCode);
    }
}
