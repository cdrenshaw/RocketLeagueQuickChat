namespace RocketLeagueQuickChat.Application.Input;

/// <summary>
/// Whether the quick chat keys should be registered. The input thread evaluates it on every command, window change and
/// timer tick; the verdict also drives the status header and the tray.
/// </summary>
public static class ArmingRule
{
    /// <summary>
    /// Armed exactly when quick chats are on, setup is finished, at least one quick chat has a key, no key is being
    /// chosen, and the game is in front or the player listens everywhere. Otherwise the first reason in the status
    /// header's order: setup, keys, switched off, capturing, then the game not in front. Never
    /// <see cref="ArmingVerdict.NotRunning"/>, which only an input loop that isn't running reports.
    /// </summary>
    public static ArmingVerdict Evaluate(ArmingInputs inputs, bool hasBindings, bool captureInProgress, bool gameInFront)
    {
        if (!inputs.DisclosureAccepted)
        {
            return ArmingVerdict.SetupNotFinished;
        }

        if (!hasBindings)
        {
            return ArmingVerdict.NoKeys;
        }

        if (!inputs.IsEnabled)
        {
            return ArmingVerdict.SwitchedOff;
        }

        if (captureInProgress)
        {
            return ArmingVerdict.CapturingKey;
        }

        if (!inputs.OnlyWhenGameFocused)
        {
            return ArmingVerdict.ListeningEverywhere;
        }

        return gameInFront ? ArmingVerdict.Armed : ArmingVerdict.GameNotInFront;
    }

    /// <summary>The verdicts under which hotkeys are registered: <see cref="ArmingVerdict.Armed"/> and <see cref="ArmingVerdict.ListeningEverywhere"/>.</summary>
    public static bool IsArmed(ArmingVerdict verdict) => verdict is ArmingVerdict.Armed or ArmingVerdict.ListeningEverywhere;
}
