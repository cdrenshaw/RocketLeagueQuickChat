using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using RocketLeagueQuickChat.Application.Settings;
using RocketLeagueQuickChat.Domain.Settings;
using RocketLeagueQuickChat.Infrastructure.Persistence.Mapping;

namespace RocketLeagueQuickChat.Infrastructure.Persistence;

/// <summary>The settings in the one Settings row. Each call uses a context of its own; see <see cref="ISettingsRepository"/>.</summary>
internal sealed class EfSettingsRepository(
    IDbContextFactory<QuickChatDbContext> contexts, AppPaths paths, ILogger<EfSettingsRepository> logger) : ISettingsRepository
{
    public Task<AppSettings> GetAsync(CancellationToken cancellationToken) =>
        StorageFailure.RunAsync(contexts, paths, logger, db => ReadRowAsync(db, cancellationToken), cancellationToken);

    public Task SaveAsync(AppSettings settings, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return StorageFailure.RunAsync(contexts, paths, logger, db => WriteRowAsync(db, settings, cancellationToken), cancellationToken);
    }

    private async Task<AppSettings> ReadRowAsync(QuickChatDbContext db, CancellationToken cancellationToken)
    {
        var row = await db.Settings.SingleOrDefaultAsync(r => r.Id == SettingsRow.SingleId, cancellationToken).ConfigureAwait(false);
        if (row is null)
        {
            PersistenceLog.SettingsRowMissing(logger);
            db.Settings.Add(SettingsMapper.ToRow(AppSettings.Default));
            _ = await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            return AppSettings.Default;
        }

        var stored = SettingsMapper.FromRow(row);
        if (stored.ResetParts.Count > 0)
        {
            foreach (var part in stored.ResetParts)
            {
                PersistenceLog.SettingReset(logger, part);
            }

            SettingsMapper.CopyTo(stored.Settings, row);
            _ = await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }

        return stored.Settings;
    }

    private static async Task<int> WriteRowAsync(QuickChatDbContext db, AppSettings settings, CancellationToken cancellationToken)
    {
        var row = await db.Settings.SingleOrDefaultAsync(r => r.Id == SettingsRow.SingleId, cancellationToken).ConfigureAwait(false);
        if (row is null)
        {
            db.Settings.Add(SettingsMapper.ToRow(settings));
        }
        else
        {
            SettingsMapper.CopyTo(settings, row);
        }

        return await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }
}
