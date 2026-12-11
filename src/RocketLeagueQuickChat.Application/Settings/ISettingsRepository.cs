using RocketLeagueQuickChat.Domain.Settings;

namespace RocketLeagueQuickChat.Application.Settings;

/// <summary>The stored settings. Threads, errors and cancellation are as for the quick chat repository.</summary>
public interface ISettingsRepository
{
    /// <summary>
    /// The stored settings. Never throws for row content: a stored part that fails its Domain check falls back to that
    /// part's default, and the corrected row is written back.
    /// </summary>
    Task<AppSettings> GetAsync(CancellationToken cancellationToken);

    Task SaveAsync(AppSettings settings, CancellationToken cancellationToken);
}
