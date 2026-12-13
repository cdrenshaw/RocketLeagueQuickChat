using System.Globalization;

namespace RocketLeagueQuickChat.Presentation.Common;

/// <summary>Numbers in a sentence, written the same way on every PC.</summary>
internal static class CountText
{
    /// <summary>"1 quick chat", "12 quick chats".</summary>
    public static string QuickChats(int count) => Of(count, "quick chat");

    /// <summary>"your quick chat", "your 12 quick chats".</summary>
    public static string YourQuickChats(int count) => count == 1 ? "your quick chat" : $"your {QuickChats(count)}";

    /// <summary>"1 example", "2 examples".</summary>
    public static string Of(int count, string thing) => $"{Number(count)} {thing}{(count == 1 ? "" : "s")}";

    public static string Number(int count) => count.ToString(CultureInfo.InvariantCulture);
}
