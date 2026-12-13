using Microsoft.Extensions.Logging;
using RocketLeagueQuickChat.Application.Chats;
using RocketLeagueQuickChat.Application.Configuration;

namespace RocketLeagueQuickChat.Application.Exchange;

/// <summary>
/// Exports the quick chats to a file and imports them from one. A preview writes nothing; an import plans again under
/// the update gate, against the latest quick chats, then stores and publishes the result. Each method moves to the
/// thread pool before it touches a file or the database, so a caller on the UI thread never does that work itself.
/// </summary>
public sealed class ExchangeService(
    IQuickChatExchange exchange,
    IQuickChatRepository chats,
    ActiveConfiguration configuration,
    TimeProvider time,
    ILogger<ExchangeService> logger)
{
    public const string NothingToImportMessage = "Nothing in this file can be imported, so your quick chats were left as they are.";

    /// <summary>"quick-chats-2026-12-11.json", from today's local date.</summary>
    public string SuggestedFileName() => ExchangeFormat.SuggestedFileName(DateOnly.FromDateTime(time.GetLocalNow().DateTime));

    /// <summary>Writes every quick chat, in list order, and returns how many.</summary>
    public async Task<int> ExportAsync(string path, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        await ThreadPoolHop.Yield();
        var current = configuration.Current;
        List<ExchangeItem> items = [.. current.Chats.Chats.Select(ExchangeFormat.ToItem)];
        var document = new ExchangeDocument(ExchangeFormat.CurrentSchemaVersion, time.GetUtcNow(), items);
        await exchange.WriteAsync(path, document, cancellationToken).ConfigureAwait(false);
        var count = items.Count;
        ExchangeLog.Exported(logger, count);
        return count;
    }

    /// <summary>
    /// Reads a file and plans both modes against the current quick chats. The file's problems, and a file with more than
    /// 200 quick chats, are <see cref="UserFacingException"/>s. Writes nothing.
    /// </summary>
    public async Task<ImportPreview> PreviewImportAsync(string path, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        await ThreadPoolHop.Yield();
        var document = await exchange.ReadAsync(path, cancellationToken).ConfigureAwait(false);
        var items = document.QuickChats.Count;
        var schemaVersion = document.SchemaVersion;
        ExchangeLog.ImportRead(logger, items, schemaVersion);

        var current = configuration.Current;
        var add = ImportPlanner.Plan(document, current, ImportMode.Add, Guid.NewGuid);
        var replace = ImportPlanner.Plan(document, current, ImportMode.Replace, Guid.NewGuid);
        return new ImportPreview(document, add, replace);
    }

    /// <summary>
    /// Imports <paramref name="document"/>, planned again against the latest quick chats. Add mode saves only the new quick
    /// chats, leaving rows the repository couldn't load alone; Replace mode replaces every row. Replace with nothing to
    /// import is a <see cref="UserFacingException"/> and never empties the list; Add with nothing new writes nothing.
    /// </summary>
    public async Task<ImportPlan> ImportAsync(ExchangeDocument document, ImportMode mode, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(document);

        await ThreadPoolHop.Yield();
        using var update = await configuration.BeginUpdateAsync(cancellationToken).ConfigureAwait(false);
        var current = update.Current;
        var plan = ImportPlanner.Plan(document, current, mode, Guid.NewGuid);
        if (plan.ImportedCount == 0)
        {
            return mode == ImportMode.Replace ? throw new UserFacingException(NothingToImportMessage) : plan;
        }

        if (mode == ImportMode.Add)
        {
            await chats.SaveManyAsync(plan.NewChats, cancellationToken).ConfigureAwait(false);
            update.Publish(current with { Chats = plan.Result });
        }
        else
        {
            await chats.ReplaceAllAsync(plan.Result.Chats, cancellationToken).ConfigureAwait(false);
            update.Publish(current with { Chats = plan.Result, NotLoadedCount = 0 });
        }

        var imported = plan.ImportedCount;
        var withoutKey = plan.WithoutKeyCount;
        var duplicates = plan.DuplicateCount;
        var rejected = plan.RejectedCount;
        ExchangeLog.Imported(logger, mode, imported, withoutKey, duplicates, rejected);
        return plan;
    }
}
