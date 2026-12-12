using System.Globalization;
using RocketLeagueQuickChat.Application.Activity;
using RocketLeagueQuickChat.Application.Engine;
using RocketLeagueQuickChat.Application.Typing;
using RocketLeagueQuickChat.Domain.Keys;

namespace RocketLeagueQuickChat.Application.Tests.Activity;

public class ActivityTextTests
{
    private static readonly Dictionary<SkipReason, string> SkipWordings = new()
    {
        [SkipReason.ChatUnavailable] = "Skipped: that quick chat is off or was changed",
        [SkipReason.PartyKeyNotSet] = "Skipped \"GG\": set your Party chat key in Settings",
        [SkipReason.GameNotInFront] = "Skipped \"GG\": Rocket League isn't in front",
        [SkipReason.OwnWindowInFront] = "Skipped \"GG\": RL Quick Chat is in front",
        [SkipReason.NoWindowInFront] = "Skipped \"GG\": no app is in front",
        [SkipReason.StillTyping] = "Skipped \"GG\": still typing",
        [SkipReason.NotReady] = "Skipped \"GG\": typing isn't ready yet",
        [SkipReason.CouldNotPauseKeys] = "Skipped \"GG\": couldn't pause conflicting keys",
    };

    private static readonly Dictionary<TypingStop, string> StopPhrases = new()
    {
        [TypingStop.KeysHeld] = "Shift, Ctrl, Alt, Windows or its own key was still held",
        [TypingStop.FocusLost] = "the window in front changed",
        [TypingStop.ModifierPressed] = "Shift, Ctrl, Alt or Windows was pressed",
        [TypingStop.Stalled] = "Windows paused typing for too long",
        [TypingStop.InputBlocked] = "Windows blocked the keys (is the app in front running as administrator?)",
        [TypingStop.PartialInsert] = "Windows took only some of the keys",
        [TypingStop.Cancelled] = "typing was cancelled",
        [TypingStop.Closing] = "RL Quick Chat is closing",
        [TypingStop.Failed] = "something went wrong (see the log)",
    };

    /// <summary>Every skip reason, so a new one without its wording fails.</summary>
    public static TheoryData<SkipReason> SkipReasons => [.. Enum.GetValues<SkipReason>()];

    /// <summary>Every stop but Completed, which has no ending: a new one without its wording fails.</summary>
    public static TheoryData<TypingStop> StopReasons => [.. Enum.GetValues<TypingStop>().Where(s => s != TypingStop.Completed)];

    [Fact]
    public void Typed_reads_typed_not_sent_with_seconds()
    {
        var previous = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");
        try
        {
            Assert.Equal("Typed \"GG go!\" in 0.04 s", ActivityText.Typed("GG go!", TimeSpan.FromMilliseconds(40)));
            Assert.Equal("Typed \"GG\" in 1.25 s", ActivityText.Typed("GG", TimeSpan.FromMilliseconds(1250)));
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    [Theory]
    [MemberData(nameof(SkipReasons))]
    public void Each_skip_reason_has_its_wording(SkipReason reason)
    {
        Assert.True(SkipWordings.TryGetValue(reason, out var expected), $"{reason} has no expected wording.");

        Assert.Equal(expected, ActivityText.Skipped("GG", reason));
    }

    [Theory]
    [MemberData(nameof(StopReasons))]
    public void Each_stop_reason_has_its_wording(TypingStop stop)
    {
        Assert.True(StopPhrases.TryGetValue(stop, out var phrase), $"{stop} has no expected wording.");

        Assert.Equal($"Stopped \"GG\": {phrase}", ActivityText.Ended("GG", stop, true, EscapeOutcome.Sent));
    }

    [Fact]
    public void A_run_that_sent_nothing_reads_skipped()
    {
        Assert.Equal(
            "Skipped \"GG\": Shift, Ctrl, Alt, Windows or its own key was still held",
            ActivityText.Ended("GG", TypingStop.KeysHeld, false, EscapeOutcome.NotNeeded));
        Assert.Equal(
            "Stopped \"GG\": typing was cancelled",
            ActivityText.Ended("GG", TypingStop.Cancelled, true, EscapeOutcome.Sent));
    }

    [Fact]
    public void Chat_left_open_is_added_when_Esc_was_not_sent()
    {
        Assert.Equal(
            "Stopped \"GG\": the window in front changed (chat left open)",
            ActivityText.Ended("GG", TypingStop.FocusLost, true, EscapeOutcome.LeftOpen));
        Assert.Equal(
            "Stopped \"GG\": the window in front changed",
            ActivityText.Ended("GG", TypingStop.FocusLost, true, EscapeOutcome.Sent));
    }

    [Fact]
    public void Chat_may_be_open_is_added_after_an_injector_failure()
    {
        Assert.Equal(
            "Stopped \"GG\": something went wrong (see the log) (chat may be open)",
            ActivityText.Ended("GG", TypingStop.Failed, true, EscapeOutcome.MayBeOpen));
    }

    [Theory]
    [InlineData("é", "'é'")]
    [InlineData("éñ", "'é' or 'ñ'")]
    [InlineData("éñß", "'é', 'ñ' or 'ß'")]
    [InlineData("éñßøå", "'é', 'ñ', 'ß' and 2 more")]
    public void Untypeable_characters_are_listed_plainly(string characters, string listed)
    {
        Assert.Equal(
            $"Your keyboard layout (US) can't type {listed}, so \"Olé\" wasn't typed",
            ActivityText.CantType("Olé", characters.ToCharArray(), "US"));
    }

    [Fact]
    public void An_invisible_untypeable_character_is_shown_by_its_code()
    {
        Assert.Equal(
            "Your keyboard layout (US) can't type U+00A0, so \"GG\" wasn't typed",
            ActivityText.CantType("GG", [' '], "US"));
    }

    [Fact]
    public void A_key_in_use_names_the_key_and_the_chat()
    {
        Assert.Equal("Another app is using F1, so \"GG\" won't work", ActivityText.KeyInUse(new KeyChord(VirtualKeys.F1), "GG"));
        Assert.Equal(
            "Another app is using Ctrl+F13, so \"GG\" won't work",
            ActivityText.KeyInUse(new KeyChord(VirtualKeys.F13, KeyModifiers.Control), "GG"));
    }

    [Fact]
    public void Load_repair_uses_singular_and_plural()
    {
        Assert.Equal("1 quick chat lost its key because it clashed with another", ActivityText.KeysDroppedAtLoad(1));
        Assert.Equal("2 quick chats lost their key because it clashed with another", ActivityText.KeysDroppedAtLoad(2));
    }

    [Fact]
    public void Unloadable_chats_use_singular_and_plural()
    {
        Assert.Equal("1 quick chat couldn't be loaded because it breaks a newer rule", ActivityText.ChatsNotLoaded(1));
        Assert.Equal("3 quick chats couldn't be loaded because they break a newer rule", ActivityText.ChatsNotLoaded(3));
    }
}
