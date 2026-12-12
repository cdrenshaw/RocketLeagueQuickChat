using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using RocketLeagueQuickChat.Application;
using RocketLeagueQuickChat.Application.Chats;
using RocketLeagueQuickChat.Application.Settings;
using RocketLeagueQuickChat.Domain.Chats;
using RocketLeagueQuickChat.Domain.Keys;
using RocketLeagueQuickChat.Domain.Settings;
using RocketLeagueQuickChat.Infrastructure.Persistence;
using RocketLeagueQuickChat.Infrastructure.Persistence.Mapping;
using RocketLeagueQuickChat.Infrastructure.Tests.Support;

namespace RocketLeagueQuickChat.Infrastructure.Tests.Persistence;

/// <summary>The quick chat repository over a real database file, migrated by the initializer.</summary>
public sealed class QuickChatRepositoryTests
{
    private const long Team = 1;

    private static readonly KeyChord F13 = new(VirtualKeys.F13);
    private static readonly KeyChord F24 = new(VirtualKeys.F24);
    private static readonly KeyChord CtrlF13 = new(VirtualKeys.F13, KeyModifiers.Control);

    public static TheoryData<string> Members => ["List", "Save", "SaveMany", "Delete", "ReplaceAll", "Get", "SaveSettings"];

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    // Listing

    [Fact]
    public async Task An_empty_database_lists_no_chats_and_nothing_unreadable()
    {
        await using var test = await TestDatabase.CreateAsync();

        var stored = await test.Get<IQuickChatRepository>().ListAsync(Token);

        Assert.Empty(stored.Chats);
        Assert.Equal(0, stored.Unreadable);
        Assert.Equal(0, stored.TriggersDropped);
    }

    [Fact]
    public async Task A_saved_quick_chat_reads_back_equal()
    {
        await using var test = await TestDatabase.CreateAsync();
        var chats = test.Get<IQuickChatRepository>();
        var chat = QuickChat.Create(Guid.NewGuid(), "What a save!", Channel.Party, CtrlF13, isEnabled: false, sortOrder: 4).Value;

        await chats.SaveAsync(chat, Token);
        var stored = await chats.ListAsync(Token);

        Assert.Equal([chat], stored.Chats);
        Assert.Equal(0, stored.Unreadable);
        Assert.Equal(0, stored.TriggersDropped);
    }

    [Fact]
    public async Task Saving_an_existing_id_updates_its_row()
    {
        await using var test = await TestDatabase.CreateAsync();
        var chats = test.Get<IQuickChatRepository>();
        var chat = Chat("GG", F13);
        var changed = QuickChat.Create(chat.Id, "Nice shot!", Channel.All, F24, isEnabled: false, sortOrder: 9).Value;
        await chats.SaveAsync(chat, Token);

        await chats.SaveAsync(changed, Token);

        Assert.Equal([changed], (await chats.ListAsync(Token)).Chats);
        Assert.Single(await test.RowsAsync());
    }

    [Fact]
    public async Task Listing_orders_by_sort_order_then_id()
    {
        await using var test = await TestDatabase.CreateAsync();
        var chats = test.Get<IQuickChatRepository>();
        var first = Chat("First", sortOrder: 0, id: Guid.Parse("A0000000-0000-0000-0000-000000000001"));
        var second = Chat("Second", sortOrder: 1, id: Guid.Parse("10000000-0000-0000-0000-000000000001"));
        var third = Chat("Third", sortOrder: 1, id: Guid.Parse("20000000-0000-0000-0000-000000000001"));
        var fourth = Chat("Fourth", sortOrder: 7, id: Guid.Parse("00000000-0000-0000-0000-000000000001"));

        // One call each, the higher id of the tie first: rows saved together are inserted in id order.
        await chats.SaveAsync(fourth, Token);
        await chats.SaveAsync(third, Token);
        await chats.SaveAsync(first, Token);
        await chats.SaveAsync(second, Token);

        var stored = await chats.ListAsync(Token);

        Assert.Equal([first, second, third, fourth], stored.Chats);
    }

    // Saving several

    [Fact]
    public async Task SaveMany_inserts_new_chats_updates_known_ones_and_leaves_the_rest()
    {
        await using var test = await TestDatabase.CreateAsync();
        var chats = test.Get<IQuickChatRepository>();
        var kept = Chat("Kept", F13, sortOrder: 0);
        var updated = Chat("Updated", sortOrder: 1);
        await chats.SaveManyAsync([kept, updated], Token);
        var changed = QuickChat.Create(updated.Id, "Changed", Channel.All, F24, isEnabled: false, sortOrder: 1).Value;
        var added = Chat("Added", sortOrder: 2);

        await chats.SaveManyAsync([changed, added], Token);

        Assert.Equal([kept, changed, added], (await chats.ListAsync(Token)).Chats);
    }

    [Fact]
    public async Task SaveMany_with_no_chats_does_nothing()
    {
        await using var test = await TestDatabase.CreateAsync();
        var chats = test.Get<IQuickChatRepository>();
        var chat = Chat("GG", F13);
        await chats.SaveAsync(chat, Token);

        await chats.SaveManyAsync([], Token);

        Assert.Equal([chat], (await chats.ListAsync(Token)).Chats);
    }

    [Fact]
    public async Task SaveMany_that_breaks_the_trigger_index_saves_none_of_them()
    {
        await using var test = await TestDatabase.CreateAsync();
        var chats = test.Get<IQuickChatRepository>();
        var chat = Chat("GG", F13);
        await chats.SaveAsync(chat, Token);

        await Assert.ThrowsAsync<DbUpdateException>(() => chats.SaveManyAsync([Chat("Fine", F24, sortOrder: 1), Chat("Clash", F13, sortOrder: 2)], Token));

        Assert.Equal([chat], (await chats.ListAsync(Token)).Chats);
    }

    [Fact]
    public async Task SaveMany_can_move_a_trigger_but_not_swap_two()
    {
        await using var test = await TestDatabase.CreateAsync();
        var chats = test.Get<IQuickChatRepository>();
        var a = Chat("A", F13, sortOrder: 0);
        var b = Chat("B", F24, sortOrder: 1);
        var c = Chat("C", F13, sortOrder: 2);
        await chats.SaveManyAsync([a, b], Token);

        // Move: F13 leaves A and goes to the new C, in one call.
        await chats.SaveManyAsync([a.WithoutTrigger(), c], Token);
        Assert.Equal([a.WithoutTrigger(), b, c], (await chats.ListAsync(Token)).Chats);

        // Swap: B and C trade F24 and F13, which the unique index refuses whatever the order.
        var bWithF13 = QuickChat.Create(b.Id, "B", Channel.Team, F13, isEnabled: true, sortOrder: 1).Value;
        var cWithF24 = QuickChat.Create(c.Id, "C", Channel.Team, F24, isEnabled: true, sortOrder: 2).Value;
        await Assert.ThrowsAsync<DbUpdateException>(() => chats.SaveManyAsync([bWithF13, cWithF24], Token));

        Assert.Equal([a.WithoutTrigger(), b, c], (await chats.ListAsync(Token)).Chats);
    }

    // Deleting

    [Fact]
    public async Task Deleting_removes_only_that_chat()
    {
        await using var test = await TestDatabase.CreateAsync();
        var chats = test.Get<IQuickChatRepository>();
        var deleted = Chat("Deleted", F13, sortOrder: 0);
        var kept = Chat("Kept", F24, sortOrder: 1);
        await chats.SaveManyAsync([deleted, kept], Token);

        await chats.DeleteAsync(deleted.Id, Token);

        Assert.Equal([kept], (await chats.ListAsync(Token)).Chats);
    }

    [Fact]
    public async Task Deleting_an_unknown_id_does_nothing()
    {
        await using var test = await TestDatabase.CreateAsync();
        var chats = test.Get<IQuickChatRepository>();
        var chat = Chat("GG", F13);
        await chats.SaveAsync(chat, Token);

        await chats.DeleteAsync(Guid.NewGuid(), Token);

        Assert.Equal([chat], (await chats.ListAsync(Token)).Chats);
    }

    [Fact]
    public async Task Deleting_never_touches_a_row_it_could_not_read()
    {
        await using var test = await TestDatabase.CreateAsync();
        var id = Guid.NewGuid();
        await test.AddRowsAsync(new QuickChatRow { Id = id.ToString("D"), Message = "Lower case", Channel = Team, IsEnabled = true });

        await test.Get<IQuickChatRepository>().DeleteAsync(id, Token);

        Assert.Equal(id.ToString("D"), Assert.Single(await test.RowsAsync()).Id);
    }

    // Replacing

    [Fact]
    public async Task ReplaceAll_replaces_every_chat()
    {
        await using var test = await TestDatabase.CreateAsync();
        var chats = test.Get<IQuickChatRepository>();
        await chats.SaveManyAsync([Chat("Old", F13, sortOrder: 0), Chat("Older", F24, sortOrder: 1)], Token);
        var first = Chat("New", F24, sortOrder: 0);
        var second = Chat("Newer", F13, sortOrder: 1);

        await chats.ReplaceAllAsync([first, second], Token);

        Assert.Equal([first, second], (await chats.ListAsync(Token)).Chats);
    }

    [Fact]
    public async Task ReplaceAll_with_no_chats_deletes_every_chat()
    {
        await using var test = await TestDatabase.CreateAsync();
        var chats = test.Get<IQuickChatRepository>();
        await chats.SaveManyAsync([Chat("Old", F13, sortOrder: 0), Chat("Older", F24, sortOrder: 1)], Token);
        await test.AddRowsAsync(new QuickChatRow { Id = "not-a-guid", Message = "Unreadable", Channel = Team, IsEnabled = true });

        await chats.ReplaceAllAsync([], Token);

        Assert.Empty(await test.RowsAsync());
    }

    [Fact]
    public async Task ReplaceAll_that_breaks_the_trigger_index_keeps_every_chat()
    {
        await using var test = await TestDatabase.CreateAsync();
        var chats = test.Get<IQuickChatRepository>();
        var first = Chat("Old", F13, sortOrder: 0);
        var second = Chat("Older", sortOrder: 1);
        await chats.SaveManyAsync([first, second], Token);

        await Assert.ThrowsAsync<DbUpdateException>(() => chats.ReplaceAllAsync([Chat("New", F24, sortOrder: 0), Chat("Clash", F24, sortOrder: 1)], Token));

        Assert.Equal([first, second], (await chats.ListAsync(Token)).Chats);
    }

    // Rows no quick chat can have

    [Fact]
    public async Task A_stored_message_that_breaks_a_current_rule_is_skipped_counted_and_its_trigger_cleared()
    {
        await using var test = await TestDatabase.CreateAsync();
        var id = StoredCodes.IdText(Guid.NewGuid());
        await test.AddRowsAsync(new QuickChatRow
        {
            Id = id,
            Message = new string('a', QuickChat.MaxMessageLength + 1),
            Channel = Team,
            Trigger = F13.Pack(),
            IsEnabled = true,
        });

        var stored = await test.Get<IQuickChatRepository>().ListAsync(Token);

        Assert.Empty(stored.Chats);
        Assert.Equal(1, stored.Unreadable);
        Assert.Equal(0, stored.TriggersDropped);
        var row = Assert.Single(await test.RowsAsync());
        Assert.Equal(id, row.Id);
        Assert.Null(row.Trigger);
    }

    [Theory]
    [InlineData("not-a-guid")]
    [InlineData("42")]
    [InlineData("0f8fad5b-d9cb-469f-a165-70867728950e")]
    public async Task A_row_whose_id_is_not_a_stored_guid_is_skipped_counted_and_its_trigger_cleared(string id)
    {
        await using var test = await TestDatabase.CreateAsync();
        var good = Chat("Fine", F24);
        await test.Get<IQuickChatRepository>().SaveAsync(good, Token);
        await test.AddRowsAsync(new QuickChatRow { Id = id, Message = "Odd", Channel = Team, Trigger = F13.Pack(), IsEnabled = true, SortOrder = 1 });

        var stored = await test.Get<IQuickChatRepository>().ListAsync(Token);

        Assert.Equal([good], stored.Chats);
        Assert.Equal(1, stored.Unreadable);
        Assert.Equal(0, stored.TriggersDropped);
        var rows = await test.RowsAsync();
        Assert.Null(rows.Single(r => r.Id == id).Trigger);
        Assert.Equal(F24.Pack(), rows.Single(r => r.Id != id).Trigger);
    }

    [Fact]
    public async Task A_stored_trigger_that_breaks_a_current_rule_loads_without_it_and_is_cleared()
    {
        await using var test = await TestDatabase.CreateAsync();
        var other = Chat("Fine", F13, sortOrder: 0);
        await test.Get<IQuickChatRepository>().SaveAsync(other, Token);
        var refused = Chat("Refused", sortOrder: 1);
        var row = QuickChatMapper.ToRow(refused);
        row.Trigger = new KeyChord(VirtualKeys.F12).Pack();
        await test.AddRowsAsync(row);

        var stored = await test.Get<IQuickChatRepository>().ListAsync(Token);

        Assert.Equal(1, stored.TriggersDropped);
        Assert.Equal(0, stored.Unreadable);
        Assert.Equal([other, refused], stored.Chats);
        Assert.Null(stored.Chats[1].Trigger);
        var rows = await test.RowsAsync();
        Assert.Null(rows.Single(r => r.Id == row.Id).Trigger);
        Assert.Equal(F13.Pack(), rows.Single(r => r.Id != row.Id).Trigger);
        Assert.Equal([3102, 3103], test.LoggerFor<EfQuickChatRepository>().EventIds);
    }

    [Fact]
    public async Task Text_in_the_trigger_column_loads_without_a_trigger_and_is_cleared()
    {
        await using var test = await TestDatabase.CreateAsync();
        var chat = Chat("GG", F13);
        await test.Get<IQuickChatRepository>().SaveAsync(chat, Token);
        await test.ExecuteSqlAsync($"UPDATE \"QuickChats\" SET \"Trigger\" = 'F2' WHERE \"Id\" = '{StoredCodes.IdText(chat.Id)}'");

        var stored = await test.Get<IQuickChatRepository>().ListAsync(Token);

        Assert.Equal(1, stored.TriggersDropped);
        Assert.Equal([chat.WithoutTrigger()], stored.Chats);
        Assert.Null(Assert.Single(await test.RowsAsync()).Trigger);
    }

    [Fact]
    public async Task A_row_with_an_unknown_chat_code_is_skipped_and_counted()
    {
        await using var test = await TestDatabase.CreateAsync();
        await test.AddRowsAsync(new QuickChatRow { Id = StoredCodes.IdText(Guid.NewGuid()), Message = "GG", Channel = 7, IsEnabled = true });

        var stored = await test.Get<IQuickChatRepository>().ListAsync(Token);

        Assert.Empty(stored.Chats);
        Assert.Equal(1, stored.Unreadable);
        Assert.Single(await test.RowsAsync());
    }

    [Fact]
    public async Task Skipped_chats_are_logged_by_id_and_never_by_message()
    {
        await using var test = await TestDatabase.CreateAsync();
        var secret = "A message only the player should see";
        var id = StoredCodes.IdText(Guid.NewGuid());
        await test.AddRowsAsync(new QuickChatRow { Id = id, Message = secret, Channel = 7, Trigger = F13.Pack(), IsEnabled = true });

        await test.Get<IQuickChatRepository>().ListAsync(Token);

        var entries = test.LoggerFor<EfQuickChatRepository>().Entries;
        Assert.Contains(entries, e => e.EventId.Id == 3101 && e.Message.Contains(id, StringComparison.Ordinal));
        Assert.DoesNotContain(entries, e => e.Message.Contains(secret, StringComparison.Ordinal));
    }

    // Storage failures

    [Theory]
    [MemberData(nameof(Members))]
    public async Task Every_write_to_a_read_only_database_is_a_user_facing_error_naming_the_file(string member)
    {
        await using var test = await TestDatabase.CreateAsync();
        var chats = test.Get<IQuickChatRepository>();
        var settings = test.Get<ISettingsRepository>();
        var chat = Chat("GG", F13);
        await chats.SaveAsync(chat, Token);
        await PlantRowsToRepairAsync(test);
        File.SetAttributes(test.Paths.DatabasePath, FileAttributes.ReadOnly);

        var exception = await Assert.ThrowsAsync<UserFacingException>(Call(member, chats, settings, chat, Token));

        Assert.Equal(StorageMessages.CouldNotUse(test.Paths.DatabasePath), exception.Message);
        Assert.NotNull(exception.InnerException);
        Assert.Equal("The database couldn't be used (SQLite error 8)", Assert.Single(StorageFailures(test)));
    }

    [Theory]
    [MemberData(nameof(Members))]
    public async Task A_data_file_moved_away_while_running_is_reported_and_not_created_again(string member)
    {
        await using var test = await TestDatabase.CreateAsync();
        var chats = test.Get<IQuickChatRepository>();
        var settings = test.Get<ISettingsRepository>();
        File.Move(test.Paths.DatabasePath, test.Paths.DatabasePath + ".moved");

        var exception = await Assert.ThrowsAsync<UserFacingException>(Call(member, chats, settings, Chat("GG", F13), Token));

        Assert.Equal(StorageMessages.CouldNotUse(test.Paths.DatabasePath), exception.Message);
        Assert.Equal("The database couldn't be used (SQLite error 14)", Assert.Single(StorageFailures(test)));
        Assert.False(File.Exists(test.Paths.DatabasePath));
    }

    [Fact]
    public async Task A_data_file_damaged_after_startup_is_reported_as_damaged()
    {
        await using var test = await TestDatabase.CreateAsync();
        await File.WriteAllTextAsync(test.Paths.DatabasePath, new string('x', 4096), Token);

        var exception = await Assert.ThrowsAsync<UserFacingException>(() => test.Get<IQuickChatRepository>().ListAsync(Token));

        Assert.Equal(StorageMessages.Damaged(test.Paths.DatabasePath), exception.Message);
    }

    // Cancellation

    [Theory]
    [MemberData(nameof(Members))]
    public async Task A_pre_cancelled_token_changes_nothing(string member)
    {
        await using var test = await TestDatabase.CreateAsync();
        var chats = test.Get<IQuickChatRepository>();
        var settings = test.Get<ISettingsRepository>();
        var chat = Chat("GG", F13);
        await chats.SaveAsync(chat, Token);
        await PlantRowsToRepairAsync(test);
        var before = await File.ReadAllBytesAsync(test.Paths.DatabasePath, Token);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(Call(member, chats, settings, chat, new CancellationToken(canceled: true)));

        Assert.Equal(before, await File.ReadAllBytesAsync(test.Paths.DatabasePath, Token));
    }

    [Fact]
    public async Task A_ReplaceAll_cancelled_after_the_delete_keeps_every_chat()
    {
        await using var test = await TestDatabase.CreateAsync();
        var original = Chat("GG", F13);
        await test.Get<IQuickChatRepository>().SaveAsync(original, Token);
        using var cancel = CancellationTokenSource.CreateLinkedTokenSource(Token);
        var options = new DbContextOptionsBuilder<QuickChatDbContext>()
            .UseSqlite(QuickChatDbContext.ConnectionStringFor(test.Paths.DatabasePath))
            .AddInterceptors(new CancelAfterDelete(cancel))
            .Options;
        var repository = new EfQuickChatRepository(new Factory(options), test.Paths, new ListLogger<EfQuickChatRepository>());

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => repository.ReplaceAllAsync([Chat("New")], cancel.Token));

        Assert.Equal([original], (await test.Get<IQuickChatRepository>().ListAsync(Token)).Chats);
    }

    private static QuickChat Chat(string message, KeyChord? trigger = null, int sortOrder = 0, Guid? id = null) =>
        QuickChat.Create(id ?? Guid.NewGuid(), message, Channel.Team, trigger, isEnabled: true, sortOrder).Value;

    /// <summary>The message of every 3005 entry, from either repository.</summary>
    private static IEnumerable<string> StorageFailures(TestDatabase test) =>
        test.LoggerFor<EfQuickChatRepository>().Entries.Select(e => (e.EventId.Id, e.Message))
            .Concat(test.LoggerFor<EfSettingsRepository>().Entries.Select(e => (e.EventId.Id, e.Message)))
            .Where(e => e.Id == 3005)
            .Select(e => e.Message);

    /// <summary>
    /// Gives List and Get something to write: an unreadable chat whose trigger List clears, and a theme Get resets.
    /// </summary>
    private static async Task PlantRowsToRepairAsync(TestDatabase test)
    {
        await test.AddRowsAsync(new QuickChatRow { Id = StoredCodes.IdText(Guid.NewGuid()), Message = "", Channel = Team, Trigger = F24.Pack(), IsEnabled = true });
        await test.ExecuteSqlAsync("UPDATE \"Settings\" SET \"Theme\" = 9");
    }

    private static Func<Task> Call(string member, IQuickChatRepository chats, ISettingsRepository settings, QuickChat chat, CancellationToken cancellationToken) =>
        member switch
        {
            "List" => () => chats.ListAsync(cancellationToken),
            "Save" => () => chats.SaveAsync(chat.WithEnabled(false), cancellationToken),
            "SaveMany" => () => chats.SaveManyAsync([chat.WithEnabled(false), Chat("New", sortOrder: 1)], cancellationToken),
            "Delete" => () => chats.DeleteAsync(chat.Id, cancellationToken),
            "ReplaceAll" => () => chats.ReplaceAllAsync([Chat("New")], cancellationToken),
            "Get" => () => settings.GetAsync(cancellationToken),
            "SaveSettings" => () => settings.SaveAsync(AppSettings.Default with { IsEnabled = false }, cancellationToken),
            _ => throw new ArgumentOutOfRangeException(nameof(member), member, null),
        };

    private sealed class Factory(DbContextOptions<QuickChatDbContext> options) : IDbContextFactory<QuickChatDbContext>
    {
        public QuickChatDbContext CreateDbContext() => new(options);
    }

    private sealed class CancelAfterDelete(CancellationTokenSource cancel) : DbCommandInterceptor
    {
        public override ValueTask<int> NonQueryExecutedAsync(
            DbCommand command, CommandExecutedEventData eventData, int result, CancellationToken cancellationToken = default)
        {
            if (command.CommandText.StartsWith("DELETE FROM \"QuickChats\"", StringComparison.Ordinal))
            {
                cancel.Cancel();
            }

            return ValueTask.FromResult(result);
        }
    }
}
