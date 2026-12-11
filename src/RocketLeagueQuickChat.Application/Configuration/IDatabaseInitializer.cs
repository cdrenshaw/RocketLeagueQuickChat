namespace RocketLeagueQuickChat.Application.Configuration;

/// <summary>Prepares the database once at startup, before the configuration loads.</summary>
public interface IDatabaseInitializer
{
    /// <summary>
    /// Creates the data folder, applies migrations and seeds the settings row. Any failure throws
    /// <see cref="UserFacingException"/>; it never deletes the database.
    /// </summary>
    Task InitializeAsync(CancellationToken cancellationToken);
}
