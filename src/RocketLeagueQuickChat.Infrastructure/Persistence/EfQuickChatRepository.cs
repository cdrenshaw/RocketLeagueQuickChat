using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using RocketLeagueQuickChat.Application.Chats;
using RocketLeagueQuickChat.Domain.Chats;
using RocketLeagueQuickChat.Infrastructure.Persistence.Mapping;

namespace RocketLeagueQuickChat.Infrastructure.Persistence;

/// <summary>The quick chats in SQLite. Each call uses a context of its own; see <see cref="IQuickChatRepository"/>.</summary>
internal sealed class EfQuickChatRepository(
    IDbContextFactory<QuickChatDbContext> contexts, AppPaths paths, ILogger<EfQuickChatRepository> logger) : IQuickChatRepository
{
    public Task<StoredQuickChats> ListAsync(CancellationToken cancellationToken) =>
        StorageFailure.RunAsync(contexts, paths, logger, db => ListRowsAsync(db, cancellationToken), cancellationToken);

    /// <summary>Only delegates, so a failure is logged and wrapped once, by <see cref="SaveManyAsync"/>.</summary>
    public Task SaveAsync(QuickChat chat, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(chat);
        return SaveManyAsync([chat], cancellationToken);
    }

    public Task SaveManyAsync(IReadOnlyList<QuickChat> chats, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(chats);
        return chats.Count == 0
            ? Task.CompletedTask
            : StorageFailure.RunAsync(contexts, paths, logger, db => SaveRowsAsync(db, chats, cancellationToken), cancellationToken);
    }

    public Task DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        var idText = StoredCodes.IdText(id);
        return StorageFailure.RunAsync(
            contexts, paths, logger, db => db.QuickChats.Where(r => r.Id == idText).ExecuteDeleteAsync(cancellationToken), cancellationToken);
    }

    public Task ReplaceAllAsync(IReadOnlyList<QuickChat> chats, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(chats);
        return StorageFailure.RunAsync(contexts, paths, logger, db => ReplaceRowsAsync(db, chats, cancellationToken), cancellationToken);
    }

    private async Task<StoredQuickChats> ListRowsAsync(QuickChatDbContext db, CancellationToken cancellationToken)
    {
        var rows = await db.QuickChats.AsNoTracking()
            .OrderBy(r => r.SortOrder).ThenBy(r => r.Id)
            .ToListAsync(cancellationToken).ConfigureAwait(false);

        List<QuickChat> chats = [];
        List<string> clear = [];
        var unreadable = 0;
        var dropped = 0;
        foreach (var row in rows)
        {
            var stored = QuickChatMapper.FromRow(row);
            if (stored.Chat is not { } chat)
            {
                unreadable++;
                PersistenceLog.ChatSkipped(logger, row.Id);
                if (row.Trigger is not null)
                {
                    clear.Add(row.Id);
                }

                continue;
            }

            chats.Add(chat);
            if (stored.TriggerDropped)
            {
                dropped++;
                PersistenceLog.TriggerDropped(logger, row.Id);
                clear.Add(row.Id);
            }
        }

        if (clear.Count > 0)
        {
            // Matched by the id text as stored, so a row whose id can't be read is still cleared.
            var cleared = await db.QuickChats.Where(r => clear.Contains(r.Id))
                .ExecuteUpdateAsync(s => s.SetProperty(r => r.Trigger, (long?)null), cancellationToken).ConfigureAwait(false);
            PersistenceLog.TriggersCleared(logger, cleared);
        }

        return new StoredQuickChats(chats, unreadable, dropped);
    }

    private static async Task<int> SaveRowsAsync(QuickChatDbContext db, IReadOnlyList<QuickChat> chats, CancellationToken cancellationToken)
    {
        List<string> ids = [.. chats.Select(c => StoredCodes.IdText(c.Id))];
        var existing = await db.QuickChats.Where(r => ids.Contains(r.Id))
            .ToDictionaryAsync(r => r.Id, StringComparer.Ordinal, cancellationToken).ConfigureAwait(false);
        foreach (var chat in chats)
        {
            if (existing.TryGetValue(StoredCodes.IdText(chat.Id), out var row))
            {
                QuickChatMapper.CopyTo(chat, row);
            }
            else
            {
                db.QuickChats.Add(QuickChatMapper.ToRow(chat));
            }
        }

        // One SaveChanges: EF's own transaction makes it all or nothing.
        return await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    private static async Task<int> ReplaceRowsAsync(QuickChatDbContext db, IReadOnlyList<QuickChat> chats, CancellationToken cancellationToken)
    {
        // ExecuteDelete runs at once, so the delete and the inserts share an explicit transaction. Leaving without the
        // commit (an exception, a cancellation) disposes it, which rolls both back.
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
        _ = await db.QuickChats.ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
        db.QuickChats.AddRange(chats.Select(QuickChatMapper.ToRow));
        var saved = await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
        return saved;
    }
}
