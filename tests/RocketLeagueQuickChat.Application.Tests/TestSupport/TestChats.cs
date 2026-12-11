using RocketLeagueQuickChat.Application.Configuration;
using RocketLeagueQuickChat.Domain.Chats;
using RocketLeagueQuickChat.Domain.Keys;
using RocketLeagueQuickChat.Domain.Settings;

namespace RocketLeagueQuickChat.Application.Tests.TestSupport;

/// <summary>Quick chats and snapshots for tests. <see cref="Settings"/> is the defaults with setup finished.</summary>
internal static class TestChats
{
    public static KeyChord F13 { get; } = new(VirtualKeys.F13);

    public static KeyChord F14 { get; } = new((ushort)(VirtualKeys.F13 + 1));

    public static KeyChord F15 { get; } = new((ushort)(VirtualKeys.F13 + 2));

    /// <summary>The default settings with the disclosure accepted, so presses are handled.</summary>
    public static AppSettings Settings { get; } = AppSettings.Default with { DisclosureAcceptedVersion = Disclosure.CurrentVersion };

    public static QuickChat Chat(string message, KeyChord? trigger = null, Channel channel = Channel.All, bool enabled = true, int sortOrder = 0) =>
        QuickChat.Create(Guid.NewGuid(), message, channel, trigger, enabled, sortOrder).Value;

    public static ConfigurationSnapshot Snapshot(params QuickChat[] chats) => Snapshot(Settings, chats);

    public static ConfigurationSnapshot Snapshot(AppSettings settings, params QuickChat[] chats)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return new ConfigurationSnapshot(settings, QuickChatSet.Create(chats, settings.ChannelKeys).Value);
    }
}
