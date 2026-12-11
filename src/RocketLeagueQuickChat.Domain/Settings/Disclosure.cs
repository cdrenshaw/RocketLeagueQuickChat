namespace RocketLeagueQuickChat.Domain.Settings;

/// <summary>
/// The first-run notice that says what the app does and doesn't do. Nothing is typed until the player accepts the
/// current version. Raising <see cref="CurrentVersion"/> asks every player to read it again.
/// </summary>
public static class Disclosure
{
    public const int CurrentVersion = 1;
}
