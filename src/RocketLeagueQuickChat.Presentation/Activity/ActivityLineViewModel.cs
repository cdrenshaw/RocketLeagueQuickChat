using RocketLeagueQuickChat.Application.Activity;

namespace RocketLeagueQuickChat.Presentation.Activity;

/// <summary>One line of the activity list, with its time as the player's clock shows it.</summary>
public sealed class ActivityLineViewModel
{
    internal ActivityLineViewModel(ActivityEntry entry, TimeZoneInfo zone)
    {
        Entry = entry;
        Time = TimeZoneInfo.ConvertTime(entry.At, zone).ToString("T", System.Globalization.CultureInfo.CurrentCulture);
    }

    public ActivityKind Kind => Entry.Kind;

    public string Text => Entry.Text;

    public string Time { get; }

    internal ActivityEntry Entry { get; }
}
