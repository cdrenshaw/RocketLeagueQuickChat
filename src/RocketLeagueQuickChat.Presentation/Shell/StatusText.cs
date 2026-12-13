using System.Globalization;
using RocketLeagueQuickChat.Application.Engine;
using RocketLeagueQuickChat.Application.Input;
using RocketLeagueQuickChat.Presentation.Chats;
using RocketLeagueQuickChat.Presentation.Common;

namespace RocketLeagueQuickChat.Presentation.Shell;

/// <summary>
/// The header's wording. It counts the quick chats that can work, never the hotkeys registered right now: that number changes
/// during every message.
/// </summary>
internal static class StatusText
{
    public const string AppName = "RL Quick Chat";

    public const string ListeningCaution = "Your keys type in any app but this one: the chat key first, then the message, then Enter.";

    private static readonly StatusDisplay NothingReady =
        new(StatusLevel.Attention, "No quick chat is ready", "Check the problems shown on your quick chats.");

    /// <param name="verdict">What the input thread reports.</param>
    /// <param name="run">The message being typed, if any.</param>
    /// <param name="hasChats">Whether there are any quick chats at all.</param>
    /// <param name="readiness">How many can work.</param>
    public static StatusDisplay Describe(ArmingVerdict verdict, TypingRun? run, bool hasChats, ChatReadiness readiness)
    {
        if (run is not null)
        {
            return new(StatusLevel.Active, $"Typing \"{run.Label}\"", $"In {run.Channel} chat");
        }

        return verdict switch
        {
            ArmingVerdict.NotRunning => new(
                StatusLevel.Problem, "Your keys aren't working", $"Exit {AppName}, then start it again."),
            ArmingVerdict.SetupNotFinished => new(
                StatusLevel.Attention, "Finish setup", "Your keys work once you've accepted the notice."),
            ArmingVerdict.NoKeys when !hasChats => new(
                StatusLevel.Attention, "Add a quick chat to get started", "It types your message when you press its key."),
            ArmingVerdict.NoKeys => new(
                StatusLevel.Attention, "No quick chat is ready", "Give one a key and turn it on."),
            ArmingVerdict.SwitchedOff => new(
                StatusLevel.Paused, "Paused", "Turn quick chats on to use your keys."),
            ArmingVerdict.CapturingKey => new(
                StatusLevel.Idle, "Choosing a key", "Your other keys are paused until you're done."),
            _ when readiness.Ready == 0 => NothingReady,
            ArmingVerdict.GameNotInFront => new(
                StatusLevel.Idle, "Ready: switch to Rocket League", $"{CountText.QuickChats(readiness.Ready)} will work while it's in front.{Attention(readiness)}"),
            ArmingVerdict.Armed => new(
                StatusLevel.Active, "Armed: Rocket League is in front", $"{Ready(readiness.Ready)}{Attention(readiness)}"),
            ArmingVerdict.ListeningEverywhere => new(
                StatusLevel.Caution, "Listening in every app", $"{Ready(readiness.Ready)}{Attention(readiness)}"),
            _ => throw new ArgumentOutOfRangeException(nameof(verdict), verdict, null),
        };
    }

    /// <summary>
    /// The state for the tray. It never shows a message, which anyone walking past could read. Setup is finished in the window,
    /// so there it says where to go.
    /// </summary>
    public static string DescribeForTray(ArmingVerdict verdict, StatusDisplay display, TypingRun? run)
    {
        if (run is not null)
        {
            return "Typing";
        }

        return verdict == ArmingVerdict.SetupNotFinished ? "Open to finish setup" : display.Title;
    }

    private static string Ready(int count) => $"{CountText.QuickChats(count)} {(count == 1 ? "is" : "are")} ready.";

    private static string Attention(ChatReadiness readiness) => readiness.NeedAttention switch
    {
        0 => "",
        1 => " 1 needs attention.",
        var count => string.Create(CultureInfo.InvariantCulture, $" {count} need attention."),
    };
}
