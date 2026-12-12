using Microsoft.EntityFrameworkCore;
using RocketLeagueQuickChat.Application.Settings;
using RocketLeagueQuickChat.Domain.Chats;
using RocketLeagueQuickChat.Domain.Keys;
using RocketLeagueQuickChat.Domain.Settings;
using RocketLeagueQuickChat.Domain.Typing;
using RocketLeagueQuickChat.Infrastructure.Persistence;
using RocketLeagueQuickChat.Infrastructure.Persistence.Mapping;
using RocketLeagueQuickChat.Infrastructure.Tests.Support;

namespace RocketLeagueQuickChat.Infrastructure.Tests.Persistence;

/// <summary>The settings repository over a real database file, migrated and seeded by the initializer.</summary>
public sealed class SettingsRepositoryTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Saved_settings_read_back_equal()
    {
        await using var test = await TestDatabase.CreateAsync();
        var settings = test.Get<ISettingsRepository>();
        var changed = AppSettings.Default with
        {
            IsEnabled = false,
            OnlyWhenGameFocused = false,
            ChannelKeys = ChannelKeyBindings.Create(VirtualKeys.U, VirtualKeys.A, VirtualKeys.F13).Value,
            Typing = TypingSettings.Create(40, 20, pressesOnly: false).Value,
            GameDetection = GameDetection.Create("OtherGame.exe", "Other Game").Value,
            Theme = Theme.Light,
            CheckForUpdates = false,
            DisclosureAcceptedVersion = 2,
            CloseNoticeShown = true,
        };

        await settings.SaveAsync(changed, Token);

        Assert.Equal(changed, await settings.GetAsync(Token));
    }

    [Fact]
    public async Task A_missing_settings_row_reads_as_the_defaults_and_is_written_again()
    {
        await using var test = await TestDatabase.CreateAsync();
        await using (var db = await Contexts(test).CreateDbContextAsync(Token))
        {
            await db.Settings.ExecuteDeleteAsync(Token);
        }

        var settings = await test.Get<ISettingsRepository>().GetAsync(Token);

        Assert.Equal(AppSettings.Default, settings);
        Assert.Contains(3202, test.LoggerFor<EfSettingsRepository>().EventIds);
        var row = await RowAsync(test);
        Assert.Equal(SettingsRow.SingleId, row.Id);
        var reread = SettingsMapper.FromRow(row);
        Assert.Equal(AppSettings.Default, reread.Settings);
        Assert.Empty(reread.ResetParts);
    }

    [Fact]
    public async Task A_bad_stored_part_falls_back_and_the_corrected_row_is_written_back()
    {
        await using var test = await TestDatabase.CreateAsync();
        await test.ExecuteSqlAsync("UPDATE \"Settings\" SET \"ChatOpenWaitMs\" = 5000, \"Theme\" = 9, \"IsEnabled\" = 0");

        var settings = await test.Get<ISettingsRepository>().GetAsync(Token);

        Assert.Equal(AppSettings.Default with { IsEnabled = false }, settings);
        var row = await RowAsync(test);
        Assert.Equal(25, row.ChatOpenWaitMs);
        Assert.Equal(0, row.Theme);
        Assert.False(row.IsEnabled);
        Assert.Equal(2, test.LoggerFor<EfSettingsRepository>().EventIds.Count(e => e == 3201));
    }

    private static IDbContextFactory<QuickChatDbContext> Contexts(TestDatabase test) => test.Get<IDbContextFactory<QuickChatDbContext>>();

    private static async Task<SettingsRow> RowAsync(TestDatabase test)
    {
        await using var db = await Contexts(test).CreateDbContextAsync(Token);
        return Assert.Single(await db.Settings.AsNoTracking().ToListAsync(Token));
    }
}
