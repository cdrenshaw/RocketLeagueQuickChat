namespace RocketLeagueQuickChat.Application.Configuration;

/// <summary>
/// Prepares the database once at startup, before the configuration loads. The UI's startup sequence calls it on the
/// thread pool; nothing in Application calls it. Call it only once this is known to be the only running copy of the app:
/// it clears a migration lock left by an earlier run, and would clear one a running copy still holds.
/// </summary>
public interface IDatabaseInitializer
{
    /// <summary>
    /// Creates the data folder, applies migrations and seeds the settings row. Any failure throws
    /// <see cref="UserFacingException"/>; it never deletes the database.
    /// </summary>
    Task InitializeAsync(CancellationToken cancellationToken);
}
