using RocketLeagueQuickChat.Domain.Chats;
using RocketLeagueQuickChat.Domain.Settings;
using RocketLeagueQuickChat.Domain.Typing;

namespace RocketLeagueQuickChat.Domain.Tests.Settings;

public class AppSettingsTests
{
    [Fact]
    public void Defaults_are_on_gated_to_the_game_with_default_keys_and_timing_and_nothing_accepted_yet()
    {
        var settings = AppSettings.Default;

        Assert.True(settings.IsEnabled);
        Assert.True(settings.OnlyWhenGameFocused);
        Assert.Equal(ChannelKeyBindings.Default, settings.ChannelKeys);
        Assert.Equal(TypingProfile.Default, settings.Typing);
        Assert.Equal(TextMethod.KeyPresses, settings.TextMethod);
        Assert.Equal(GameDetection.Default, settings.GameDetection);
        Assert.Equal(Theme.System, settings.Theme);
        Assert.True(settings.CheckForUpdates);
        Assert.Equal(0, settings.DisclosureAcceptedVersion);
        Assert.False(settings.IsDisclosureAccepted);
        Assert.False(settings.CloseNoticeShown);
    }

    [Fact]
    public void Accepting_the_current_disclosure_counts_as_accepted()
    {
        var settings = AppSettings.Default with { DisclosureAcceptedVersion = Disclosure.CurrentVersion };

        Assert.True(settings.IsDisclosureAccepted);
    }

    [Fact]
    public void A_changed_setting_makes_a_different_value_and_leaves_the_default_alone()
    {
        var dark = AppSettings.Default with { Theme = Theme.Dark };

        Assert.NotEqual(AppSettings.Default, dark);
        Assert.Equal(Theme.System, AppSettings.Default.Theme);
        Assert.Equal(AppSettings.Default, dark with { Theme = Theme.System });
    }

    [Fact]
    public void Settings_with_equal_typing_profiles_are_equal() =>
        Assert.Equal(AppSettings.Default, AppSettings.Default with { Typing = TypingProfile.Default.With(TimingStep.KeyHold, 70, 130).Value });

    [Fact]
    public void Values_outside_a_settings_range_are_rejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => AppSettings.Default with { Theme = (Theme)9 });
        Assert.Throws<ArgumentOutOfRangeException>(() => AppSettings.Default with { TextMethod = (TextMethod)9 });
        Assert.Throws<ArgumentOutOfRangeException>(() => AppSettings.Default with { DisclosureAcceptedVersion = -1 });
        Assert.Throws<ArgumentNullException>(() => AppSettings.Default with { ChannelKeys = null! });
        Assert.Throws<ArgumentNullException>(() => AppSettings.Default with { Typing = null! });
        Assert.Throws<ArgumentNullException>(() => AppSettings.Default with { GameDetection = null! });
    }
}
