using RocketLeagueQuickChat.Domain.Settings;

namespace RocketLeagueQuickChat.Application.Input;

/// <summary>The settings that decide whether hotkeys are registered at all.</summary>
public readonly record struct ArmingInputs(bool IsEnabled, bool DisclosureAccepted, bool OnlyWhenGameFocused)
{
    public static ArmingInputs From(AppSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return new(settings.IsEnabled, settings.IsDisclosureAccepted, settings.OnlyWhenGameFocused);
    }
}
