using RocketLeagueQuickChat.Domain.Chats;
using RocketLeagueQuickChat.Domain.Typing;

namespace RocketLeagueQuickChat.Domain.Settings;

/// <summary>
/// Everything the player can set, apart from the quick chats themselves. Change it with <c>with</c>; each property
/// rejects a value outside its range, and the composite settings are valid by construction. Start with Windows isn't
/// here: the registry is its only record.
/// </summary>
public sealed record AppSettings
{
    private AppSettings()
    {
    }

    public static AppSettings Default { get; } = new();

    /// <summary>The master switch. Off, no key triggers anything.</summary>
    public bool IsEnabled { get; init; } = true;

    /// <summary>Triggers work only while the game is in front. Off, they work in every app.</summary>
    public bool OnlyWhenGameFocused { get; init; } = true;

    public ChannelKeyBindings ChannelKeys
    {
        get;
        init => field = value ?? throw new ArgumentNullException(nameof(value));
    } = ChannelKeyBindings.Default;

    public TypingProfile Typing
    {
        get;
        init => field = value ?? throw new ArgumentNullException(nameof(value));
    } = TypingProfile.Default;

    public TextMethod TextMethod
    {
        get;
        init => field = Enum.IsDefined(value) ? value : throw new ArgumentOutOfRangeException(nameof(value), value, null);
    } = TextMethod.KeyPresses;

    public GameDetection GameDetection
    {
        get;
        init => field = value ?? throw new ArgumentNullException(nameof(value));
    } = GameDetection.Default;

    public Theme Theme
    {
        get;
        init => field = Enum.IsDefined(value) ? value : throw new ArgumentOutOfRangeException(nameof(value), value, null);
    } = Theme.System;

    public bool CheckForUpdates { get; init; } = true;

    /// <summary>The <see cref="Disclosure"/> version the player last accepted; 0 before the first.</summary>
    public int DisclosureAcceptedVersion
    {
        get;
        init => field = value >= 0 ? value : throw new ArgumentOutOfRangeException(nameof(value), value, null);
    }

    /// <summary>Whether the player has seen the notice that closing the window leaves the app in the tray.</summary>
    public bool CloseNoticeShown { get; init; }

    public bool IsDisclosureAccepted => DisclosureAcceptedVersion >= Disclosure.CurrentVersion;
}
