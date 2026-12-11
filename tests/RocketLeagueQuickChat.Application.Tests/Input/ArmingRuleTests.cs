using RocketLeagueQuickChat.Application.Input;
using RocketLeagueQuickChat.Domain.Settings;

namespace RocketLeagueQuickChat.Application.Tests.Input;

public class ArmingRuleTests
{
    /// <summary>Every combination of the six inputs: enabled, setup finished, only in game, bindings, capturing, game in front.</summary>
    public static TheoryData<bool, bool, bool, bool, bool, bool> AllInputs
    {
        get
        {
            var data = new TheoryData<bool, bool, bool, bool, bool, bool>();
            for (var bits = 0; bits < 64; bits++)
            {
                data.Add((bits & 1) != 0, (bits & 2) != 0, (bits & 4) != 0, (bits & 8) != 0, (bits & 16) != 0, (bits & 32) != 0);
            }

            return data;
        }
    }

    [Theory]
    [MemberData(nameof(AllInputs))]
    public void Armed_only_when_every_condition_holds(
        bool isEnabled,
        bool disclosureAccepted,
        bool onlyWhenGameFocused,
        bool hasBindings,
        bool captureInProgress,
        bool gameInFront)
    {
        var verdict = ArmingRule.Evaluate(
            new ArmingInputs(isEnabled, disclosureAccepted, onlyWhenGameFocused),
            hasBindings,
            captureInProgress,
            gameInFront);

        var expected = isEnabled && disclosureAccepted && hasBindings && !captureInProgress && (!onlyWhenGameFocused || gameInFront);
        Assert.Equal(expected, ArmingRule.IsArmed(verdict));
        Assert.Equal(FirstReason(isEnabled, disclosureAccepted, onlyWhenGameFocused, hasBindings, captureInProgress, gameInFront), verdict);
    }

    [Theory]
    [MemberData(nameof(AllInputs))]
    public void Setup_not_finished_wins_over_everything(
        bool isEnabled,
        bool disclosureAccepted,
        bool onlyWhenGameFocused,
        bool hasBindings,
        bool captureInProgress,
        bool gameInFront)
    {
        var verdict = ArmingRule.Evaluate(
            new ArmingInputs(isEnabled, disclosureAccepted, onlyWhenGameFocused),
            hasBindings,
            captureInProgress,
            gameInFront);

        Assert.Equal(!disclosureAccepted, verdict == ArmingVerdict.SetupNotFinished);
    }

    [Fact]
    public void No_keys_comes_before_switched_off()
    {
        var off = new ArmingInputs(IsEnabled: false, DisclosureAccepted: true, OnlyWhenGameFocused: true);

        Assert.Equal(ArmingVerdict.NoKeys, ArmingRule.Evaluate(off, hasBindings: false, captureInProgress: true, gameInFront: true));
        Assert.Equal(ArmingVerdict.SwitchedOff, ArmingRule.Evaluate(off, hasBindings: true, captureInProgress: false, gameInFront: true));
    }

    [Fact]
    public void Switched_off_comes_before_capturing()
    {
        var off = new ArmingInputs(IsEnabled: false, DisclosureAccepted: true, OnlyWhenGameFocused: false);

        Assert.Equal(ArmingVerdict.SwitchedOff, ArmingRule.Evaluate(off, hasBindings: true, captureInProgress: true, gameInFront: true));
    }

    /// <summary>
    /// The player usually records a key in the app's own window, with the game behind it: capturing still comes before the
    /// game not being in front, and before listening everywhere.
    /// </summary>
    [Theory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(false, false)]
    public void Capturing_a_key_disarms(bool onlyWhenGameFocused, bool gameInFront)
    {
        var on = new ArmingInputs(IsEnabled: true, DisclosureAccepted: true, OnlyWhenGameFocused: onlyWhenGameFocused);

        var verdict = ArmingRule.Evaluate(on, hasBindings: true, captureInProgress: true, gameInFront);

        Assert.Equal(ArmingVerdict.CapturingKey, verdict);
        Assert.False(ArmingRule.IsArmed(verdict));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Listening_everywhere_ignores_the_game_when_gating_is_off(bool gameInFront)
    {
        var everywhere = new ArmingInputs(IsEnabled: true, DisclosureAccepted: true, OnlyWhenGameFocused: false);

        var verdict = ArmingRule.Evaluate(everywhere, hasBindings: true, captureInProgress: false, gameInFront);

        Assert.Equal(ArmingVerdict.ListeningEverywhere, verdict);
        Assert.True(ArmingRule.IsArmed(verdict));
    }

    [Fact]
    public void Game_not_in_front_only_when_gated()
    {
        var gated = new ArmingInputs(IsEnabled: true, DisclosureAccepted: true, OnlyWhenGameFocused: true);

        var away = ArmingRule.Evaluate(gated, hasBindings: true, captureInProgress: false, gameInFront: false);
        var inFront = ArmingRule.Evaluate(gated, hasBindings: true, captureInProgress: false, gameInFront: true);

        Assert.Equal(ArmingVerdict.GameNotInFront, away);
        Assert.False(ArmingRule.IsArmed(away));
        Assert.Equal(ArmingVerdict.Armed, inFront);
        Assert.True(ArmingRule.IsArmed(inFront));
    }

    [Fact]
    public void Arming_inputs_come_from_settings()
    {
        var settings = AppSettings.Default with
        {
            IsEnabled = false,
            OnlyWhenGameFocused = false,
            DisclosureAcceptedVersion = Disclosure.CurrentVersion,
        };

        Assert.Equal(new ArmingInputs(IsEnabled: false, DisclosureAccepted: true, OnlyWhenGameFocused: false), ArmingInputs.From(settings));
        Assert.Equal(new ArmingInputs(IsEnabled: true, DisclosureAccepted: false, OnlyWhenGameFocused: true), ArmingInputs.From(AppSettings.Default));
    }

    /// <summary>The design's order, written out independently: the first reason that holds is the verdict.</summary>
    private static ArmingVerdict FirstReason(
        bool isEnabled,
        bool disclosureAccepted,
        bool onlyWhenGameFocused,
        bool hasBindings,
        bool captureInProgress,
        bool gameInFront) =>
        !disclosureAccepted ? ArmingVerdict.SetupNotFinished
        : !hasBindings ? ArmingVerdict.NoKeys
        : !isEnabled ? ArmingVerdict.SwitchedOff
        : captureInProgress ? ArmingVerdict.CapturingKey
        : !onlyWhenGameFocused ? ArmingVerdict.ListeningEverywhere
        : gameInFront ? ArmingVerdict.Armed
        : ArmingVerdict.GameNotInFront;
}
