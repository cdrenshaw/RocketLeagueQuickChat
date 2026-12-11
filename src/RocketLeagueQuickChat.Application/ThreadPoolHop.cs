using System.Runtime.CompilerServices;

namespace RocketLeagueQuickChat.Application;

/// <summary>
/// Moves the rest of an async method to the thread pool. The services and the loader await it before their first call to
/// a persistence, exchange or update port, because their callers (ViewModels) are on the UI thread, and an await alone
/// doesn't leave it: the update gate is taken at once when it's free, and SQLite's async methods complete synchronously.
/// So EF Core, SQLite and file I/O never run on the thread that called the service.
/// </summary>
internal static class ThreadPoolHop
{
    /// <summary>
    /// Always yields, even on a thread pool thread, and resumes on the thread pool without the caller's context: the
    /// <c>ConfigureAwait(false)</c> of every other await in Application, with a forced yield.
    /// </summary>
    public static ConfiguredTaskAwaitable Yield() => Task.CompletedTask.ConfigureAwait(ConfigureAwaitOptions.ForceYielding);
}
