using RocketLeagueQuickChat.Domain.Chats;
using RocketLeagueQuickChat.Domain.Settings;

namespace RocketLeagueQuickChat.Infrastructure.Persistence.Mapping;

/// <summary>How ids, chats and themes are stored. The codes never change, whatever the enums' order.</summary>
internal static class StoredCodes
{
    /// <summary>"0F8FAD5B-D9CB-469F-A165-70867728950E": the only form a stored id may take.</summary>
    public static string IdText(Guid id) => id.ToString("D").ToUpperInvariant();

    /// <summary>True when <paramref name="text"/> is a non-empty Guid in exactly the form <see cref="IdText"/> writes.</summary>
    public static bool TryReadId(string? text, out Guid id) =>
        Guid.TryParseExact(text, "D", out id) && id != Guid.Empty && string.Equals(text, IdText(id), StringComparison.Ordinal);

    public static long ChannelCode(Channel channel) => channel switch
    {
        Channel.All => 0,
        Channel.Team => 1,
        Channel.Party => 2,
        _ => throw new ArgumentOutOfRangeException(nameof(channel), channel, null),
    };

    public static Channel? ChannelFrom(long code) => code switch
    {
        0 => Channel.All,
        1 => Channel.Team,
        2 => Channel.Party,
        _ => null,
    };

    public static long ThemeCode(Theme theme) => theme switch
    {
        Theme.System => 0,
        Theme.Light => 1,
        Theme.Dark => 2,
        _ => throw new ArgumentOutOfRangeException(nameof(theme), theme, null),
    };

    public static Theme? ThemeFrom(long code) => code switch
    {
        0 => Theme.System,
        1 => Theme.Light,
        2 => Theme.Dark,
        _ => null,
    };
}
