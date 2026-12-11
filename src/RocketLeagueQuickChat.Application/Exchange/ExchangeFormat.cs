using System.Globalization;
using RocketLeagueQuickChat.Domain.Chats;

namespace RocketLeagueQuickChat.Application.Exchange;

/// <summary>
/// The export file's names, limits and messages. The JSON shape itself stays in Infrastructure; Application sees only
/// <see cref="ExchangeDocument"/>.
/// </summary>
public static class ExchangeFormat
{
    /// <summary>The file's "app" value.</summary>
    public const string AppName = "RocketLeagueQuickChat";

    public const int CurrentSchemaVersion = 1;

    public const int MaxFileBytes = 1024 * 1024;

    public const int MaxQuickChats = QuickChatSet.MaxCount;

    public const string NotAnExportMessage = "This file isn't a quick chat export from RL Quick Chat.";

    public const string TooLargeMessage = "This file is too big to be a quick chat export. Exports are under 1 MB.";

    public const string NewerVersionMessage =
        "This file was made by a newer version of RL Quick Chat. Update the app, then import it again.";

    public const string CouldNotReadMessage = "Couldn't open this file. Check that it still exists and that you can read it.";

    public const string CouldNotWriteMessage = "Couldn't save the file. Check that you can save to that folder, then try again.";

    public static string TooManyMessage { get; } = string.Create(
        CultureInfo.InvariantCulture,
        $"This file has more than {MaxQuickChats} quick chats. RL Quick Chat holds up to {MaxQuickChats}.");

    /// <summary>"all", "team" or "party".</summary>
    public static string ChannelName(Channel channel) => channel switch
    {
        Channel.All => "all",
        Channel.Team => "team",
        Channel.Party => "party",
        _ => throw new ArgumentOutOfRangeException(nameof(channel), channel, null),
    };

    /// <summary>Reads a <see cref="ChannelName"/>, trimmed and ignoring letter case. Numbers and other names don't parse.</summary>
    public static bool TryParseChannel(string? name, out Channel channel)
    {
        var text = name?.Trim();
        foreach (var candidate in Enum.GetValues<Channel>())
        {
            if (string.Equals(text, ChannelName(candidate), StringComparison.OrdinalIgnoreCase))
            {
                channel = candidate;
                return true;
            }
        }

        channel = default;
        return false;
    }

    public static ExchangeItem ToItem(QuickChat chat)
    {
        ArgumentNullException.ThrowIfNull(chat);
        return new ExchangeItem(chat.Message, ChannelName(chat.Channel), chat.Trigger?.ToString(), chat.IsEnabled);
    }

    /// <summary>"quick-chats-2026-12-11.json", with the date written the same way on every machine.</summary>
    public static string SuggestedFileName(DateOnly date) =>
        string.Create(CultureInfo.InvariantCulture, $"quick-chats-{date:yyyy-MM-dd}.json");
}
