using System.Globalization;
using RocketLeagueQuickChat.Application.Engine;
using RocketLeagueQuickChat.Application.Typing;
using RocketLeagueQuickChat.Domain.Keys;

namespace RocketLeagueQuickChat.Application.Activity;

/// <summary>
/// The activity feed's wording. Labels are a quick chat's label in straight double quotes, seconds and counts ignore the
/// machine's culture, and characters are named with <see cref="CharacterNames"/>. A message is "typed", never "sent":
/// the game may drop one silently.
/// </summary>
internal static class ActivityText
{
    /// <summary>"Typed "GG go!" in 0.04 s": the time from the press to Enter.</summary>
    public static string Typed(string label, TimeSpan elapsed) =>
        string.Create(CultureInfo.InvariantCulture, $"Typed \"{label}\" in {elapsed.TotalSeconds:0.00} s");

    /// <summary>"Skipped "GG": still typing". With no label (the quick chat is gone), "Skipped: …".</summary>
    public static string Skipped(string? label, SkipReason reason)
    {
        var phrase = reason switch
        {
            SkipReason.ChatUnavailable => "that quick chat is off or was changed",
            SkipReason.PartyKeyNotSet => "set your Party chat key in Settings",
            SkipReason.GameNotInFront => "Rocket League isn't in front",
            SkipReason.OwnWindowInFront => "RL Quick Chat is in front",
            SkipReason.NoWindowInFront => "no app is in front",
            SkipReason.StillTyping => "still typing",
            SkipReason.NotReady => "typing isn't ready yet",
            SkipReason.CouldNotPauseKeys => "couldn't pause conflicting keys",
            _ => throw new ArgumentOutOfRangeException(nameof(reason), reason, null),
        };

        return reason == SkipReason.ChatUnavailable || label is null ? $"Skipped: {phrase}" : $"Skipped \"{label}\": {phrase}";
    }

    /// <summary>"Your keyboard layout (US) can't type 'é', so "Olé" wasn't typed".</summary>
    public static string CantType(string label, IReadOnlyList<char> characters, string layoutName) =>
        $"Your keyboard layout ({layoutName}) can't type {CharacterNames.DescribeAll(characters)}, so \"{label}\" wasn't typed";

    /// <summary>
    /// "Stopped "GG": the window in front changed (chat left open)". "Skipped" when no key may have gone in, "Stopped"
    /// otherwise; the chat box's state is added when Esc wasn't sent.
    /// </summary>
    public static string Ended(string label, TypingStop stop, bool mayHaveSentKeys, EscapeOutcome escape)
    {
        var phrase = stop switch
        {
            TypingStop.KeysHeld => "Shift, Ctrl, Alt, Windows or its own key was still held",
            TypingStop.FocusLost => "the window in front changed",
            TypingStop.ModifierPressed => "Shift, Ctrl, Alt or Windows was pressed",
            TypingStop.Stalled => "Windows paused typing for too long",
            TypingStop.InputBlocked => "Windows blocked the keys (is the app in front running as administrator?)",
            TypingStop.PartialInsert => "Windows took only some of the keys",
            TypingStop.Cancelled => "typing was cancelled",
            TypingStop.Closing => "RL Quick Chat is closing",
            TypingStop.Failed => "something went wrong (see the log)",
            _ => throw new ArgumentOutOfRangeException(nameof(stop), stop, "Only a run that stopped has an ending."),
        };

        var prefix = mayHaveSentKeys ? "Stopped" : "Skipped";
        var suffix = escape switch
        {
            EscapeOutcome.LeftOpen => " (chat left open)",
            EscapeOutcome.MayBeOpen => " (chat may be open)",
            _ => "",
        };

        return $"{prefix} \"{label}\": {phrase}{suffix}";
    }

    /// <summary>"Another app is using F1, so "GG" won't work".</summary>
    public static string KeyInUse(KeyChord chord, string label) =>
        $"Another app is using {chord.DisplayText}, so \"{label}\" won't work";

    /// <summary>"2 quick chats lost their key because it clashed with another"; "1 quick chat lost its key …".</summary>
    public static string KeysDroppedAtLoad(int count) => count == 1
        ? "1 quick chat lost its key because it clashed with another"
        : string.Create(CultureInfo.InvariantCulture, $"{count} quick chats lost their key because it clashed with another");

    /// <summary>"1 quick chat couldn't be loaded because it breaks a newer rule"; "3 quick chats … because they break …".</summary>
    public static string ChatsNotLoaded(int count) => count == 1
        ? "1 quick chat couldn't be loaded because it breaks a newer rule"
        : string.Create(CultureInfo.InvariantCulture, $"{count} quick chats couldn't be loaded because they break a newer rule");
}
