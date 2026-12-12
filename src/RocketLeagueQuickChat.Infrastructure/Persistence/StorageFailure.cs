using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using RocketLeagueQuickChat.Application;

namespace RocketLeagueQuickChat.Infrastructure.Persistence;

/// <summary>What kind of failure the player can act on.</summary>
internal enum StorageProblem
{
    /// <summary>Not one the player can act on: it propagates as it is.</summary>
    None,

    /// <summary>The data file is locked, read-only, failing, full or out of reach.</summary>
    Fixable,

    /// <summary>The data file isn't a database, or its content is corrupt.</summary>
    Damaged,
}

/// <summary>Sorts storage failures, and runs each repository call so the ones the player can act on reach them in words.</summary>
internal static class StorageFailure
{
    // SQLite primary result codes (sqlite.org/rescode.html); SqliteException.SqliteErrorCode is the primary code.
    private const int Busy = 5;
    private const int ReadOnly = 8;
    private const int IoError = 10;
    private const int Corrupt = 11;
    private const int Full = 13;
    private const int CantOpen = 14;
    private const int NotADatabase = 26;

    /// <summary>
    /// The first SqliteException in the cause chain decides; file system exceptions are fixable. A
    /// <see cref="UserFacingException"/> was already sorted, so it's <see cref="StorageProblem.None"/>.
    /// </summary>
    public static StorageProblem Classify(Exception exception, out int code)
    {
        code = 0;
        if (exception is UserFacingException)
        {
            return StorageProblem.None;
        }

        for (var cause = exception; cause is not null; cause = cause.InnerException)
        {
            if (cause is SqliteException sqlite)
            {
                code = sqlite.SqliteErrorCode;
                return code switch
                {
                    Busy or ReadOnly or IoError or Full or CantOpen => StorageProblem.Fixable,
                    Corrupt or NotADatabase => StorageProblem.Damaged,
                    _ => StorageProblem.None,
                };
            }
        }

        return exception is IOException or UnauthorizedAccessException ? StorageProblem.Fixable : StorageProblem.None;
    }

    /// <summary>
    /// Runs <paramref name="work"/> on a context of its own. A failure the player can act on is logged and becomes a
    /// <see cref="UserFacingException"/> naming the file; anything else, cancellation included, propagates unchanged.
    /// </summary>
    public static async Task<T> RunAsync<T>(
        IDbContextFactory<QuickChatDbContext> contexts,
        AppPaths paths,
        ILogger logger,
        Func<QuickChatDbContext, Task<T>> work,
        CancellationToken cancellationToken)
    {
        try
        {
            await using var db = await contexts.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
            return await work(db).ConfigureAwait(false);
        }
        catch (Exception ex) when (Classify(ex, out var code) is var problem and not StorageProblem.None)
        {
            PersistenceLog.StorageFailed(logger, code, ex);
            var message = problem is StorageProblem.Damaged
                ? StorageMessages.Damaged(paths.DatabasePath)
                : StorageMessages.CouldNotUse(paths.DatabasePath);
            throw new UserFacingException(message, ex);
        }
    }
}

/// <summary>
/// The player-facing wording for storage failures. Each names the data file or its folder, and none suggests deleting
/// anything.
/// </summary>
internal static class StorageMessages
{
    public static string CouldNotUse(string databasePath) =>
        $"RL Quick Chat couldn't use its data file, {databasePath}. Check that the drive has free space, that you can change files in that folder and that no other program has the file open, then try again.";

    public static string CouldNotOpen(string databasePath, string detail) =>
        $"RL Quick Chat couldn't open its data file, {databasePath}. {detail} Nothing was deleted. Check that the drive has free space, that you can change files in that folder and that no other program has the file open, then start RL Quick Chat again.";

    public static string CouldNotPrepare(string databasePath, string detail) =>
        $"RL Quick Chat couldn't prepare its data file, {databasePath}. {detail} Nothing was deleted.";

    public static string Damaged(string databasePath) =>
        $"RL Quick Chat's data file is damaged: {databasePath}. Nothing was deleted. To start again with no quick chats, close RL Quick Chat and move that file to another folder; if you exported your quick chats, import them afterwards.";

    public static string NewerDatabase(string dataFolder) =>
        $"Your quick chats were saved by a newer version of RL Quick Chat. Install the latest version, then start it again. Nothing was deleted: your data is in {dataFolder}.";
}
