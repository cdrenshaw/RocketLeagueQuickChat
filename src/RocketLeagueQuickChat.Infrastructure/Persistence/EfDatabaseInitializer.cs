using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using RocketLeagueQuickChat.Application;
using RocketLeagueQuickChat.Application.Configuration;
using RocketLeagueQuickChat.Domain.Settings;
using RocketLeagueQuickChat.Infrastructure.Persistence.Mapping;

namespace RocketLeagueQuickChat.Infrastructure.Persistence;

/// <summary>Creates the data folder, refuses a newer database, migrates and seeds; see <see cref="IDatabaseInitializer"/>.</summary>
internal sealed class EfDatabaseInitializer(
    IDbContextFactory<QuickChatDbContext> contexts, AppPaths paths, ILogger<EfDatabaseInitializer> logger) : IDatabaseInitializer
{
    public async Task InitializeAsync(CancellationToken cancellationToken)
    {
        try
        {
            Directory.CreateDirectory(paths.DataFolder);                             // SQLite can't create folders
            await using var db = await contexts.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

            // Only startup may create the file: a later call that finds it gone must fail, not start an empty one.
            db.Database.SetConnectionString(QuickChatDbContext.ConnectionStringFor(paths.DatabasePath, SqliteOpenMode.ReadWriteCreate));

            var known = db.Database.GetMigrations().ToHashSet(StringComparer.Ordinal);
            var applied = (await db.Database.GetAppliedMigrationsAsync(cancellationToken).ConfigureAwait(false)).ToList();
            var unknown = applied.Where(id => !known.Contains(id)).Order(StringComparer.Ordinal).ToList();
            if (unknown.Count > 0)                                                    // MigrateAsync would accept it silently
            {
                var count = unknown.Count;
                var newest = unknown[^1];
                PersistenceLog.NewerDatabase(logger, count, newest);
                throw new UserFacingException(StorageMessages.NewerDatabase(paths.DataFolder));
            }

            if (File.Exists(paths.DatabasePath))
            {
                await ClearStaleMigrationLockAsync(db, cancellationToken).ConfigureAwait(false);
            }

            var pending = known.Count - applied.Count;
            await db.Database.MigrateAsync(cancellationToken).ConfigureAwait(false);    // never inside a transaction

            var seeded = !await db.Settings.AnyAsync(r => r.Id == SettingsRow.SingleId, cancellationToken).ConfigureAwait(false);
            if (seeded)
            {
                db.Settings.Add(SettingsMapper.ToRow(AppSettings.Default));         // defaults come from Domain code (ADR 0004)
                _ = await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            }

            PersistenceLog.Ready(logger, pending, seeded);
        }
        catch (Exception ex) when (ex is not UserFacingException && !(ex is OperationCanceledException && cancellationToken.IsCancellationRequested))
        {
            PersistenceLog.InitializeFailed(logger, ex);
            var detail = ex.GetBaseException().Message;
            var message = StorageFailure.Classify(ex, out _) switch
            {
                StorageProblem.Damaged => StorageMessages.Damaged(paths.DatabasePath),
                StorageProblem.Fixable => StorageMessages.CouldNotOpen(paths.DatabasePath, detail),
                _ => StorageMessages.CouldNotPrepare(paths.DatabasePath, detail),
            };
            throw new UserFacingException(message, ex);
        }
    }

    // EF Core 9+ holds a lock row while it migrates. One left by a run that stopped mid-migration makes MigrateAsync wait
    // forever; EF's SQLite docs give this DELETE as the fix. The caller makes sure only one copy of the app runs (see
    // IDatabaseInitializer), so any row here is stale.
    private async Task ClearStaleMigrationLockAsync(QuickChatDbContext db, CancellationToken cancellationToken)
    {
        var tables = await db.Database
            .SqlQuery<int>($"SELECT COUNT(*) AS \"Value\" FROM sqlite_master WHERE type = 'table' AND name = '__EFMigrationsLock'")
            .SingleAsync(cancellationToken).ConfigureAwait(false);
        if (tables == 0)
        {
            return;
        }

        var rows = await db.Database.ExecuteSqlRawAsync("DELETE FROM \"__EFMigrationsLock\"", cancellationToken).ConfigureAwait(false);
        if (rows > 0)
        {
            PersistenceLog.StaleLockCleared(logger, rows);
        }
    }
}
