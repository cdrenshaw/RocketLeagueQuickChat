using RocketLeagueQuickChat.Domain.Chats;
using RocketLeagueQuickChat.Domain.Settings;

namespace RocketLeagueQuickChat.Application.Configuration;

/// <summary>The settings and quick chats in use, as one immutable value that any thread can read without a lock.</summary>
public sealed record ConfigurationSnapshot(AppSettings Settings, QuickChatSet Chats)
{
    /// <summary>Default settings and no quick chats. The disclosure isn't accepted, so nothing is ever armed.</summary>
    public static ConfigurationSnapshot Empty { get; } = new(AppSettings.Default, QuickChatSet.Empty);
}
