using RocketLeagueQuickChat.Domain.Chats;
using RocketLeagueQuickChat.Domain.Common;
using RocketLeagueQuickChat.Domain.Settings;

namespace RocketLeagueQuickChat.Application.Configuration;

/// <summary>The settings and quick chats in use, as one immutable value that any thread can read without a lock.</summary>
public sealed record ConfigurationSnapshot(AppSettings Settings, QuickChatSet Chats)
{
    /// <summary>Default settings and no quick chats. The disclosure isn't accepted, so nothing is ever armed.</summary>
    public static ConfigurationSnapshot Empty { get; } = new(AppSettings.Default, QuickChatSet.Empty);

    /// <summary>
    /// The chat keys with another one for <paramref name="channel"/>, or why that can't be: a rule of the Domain, another chat
    /// with that key, or a quick chat that is triggered by it.
    /// </summary>
    public Outcome<ChannelKeyBindings> WithChannelKey(Channel channel, ushort? key)
    {
        var keys = Settings.ChannelKeys.With(channel, key);
        return keys.IsValid ? Outcome.From(Chats.CheckChannelKeys(keys.Value), () => keys.Value) : keys;
    }
}
