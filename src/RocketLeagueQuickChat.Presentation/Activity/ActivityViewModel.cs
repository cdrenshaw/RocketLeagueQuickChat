using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using RocketLeagueQuickChat.Application.Activity;
using RocketLeagueQuickChat.Presentation.Common;

namespace RocketLeagueQuickChat.Presentation.Activity;

/// <summary>What the app typed or skipped lately, and what to check when nothing appears in chat.</summary>
public sealed partial class ActivityViewModel : ObservableObject, IDisposable
{
    private readonly ActivityFeed feed;
    private readonly TimeProvider time;
    private readonly CoalescedRefresh refresh;

    public ActivityViewModel(ActivityFeed feed, TimeProvider time, IUiDispatcher dispatcher)
    {
        ArgumentNullException.ThrowIfNull(feed);

        this.feed = feed;
        this.time = time;
        refresh = new CoalescedRefresh(dispatcher, Refresh);
        feed.Recorded += OnRecorded;
        Refresh();
    }

    /// <summary>Newest first.</summary>
    public ObservableCollection<ActivityLineViewModel> Lines { get; } = [];

    [ObservableProperty]
    public partial ActivityLineViewModel? Latest { get; private set; }

    /// <summary>"Nothing appears in chat?"</summary>
    public IReadOnlyList<string> Help { get; } =
    [
        "Rocket League limits how often you can chat. A message typed during that time is dropped.",
        "In Rocket League's chat settings, Match Chat must allow at least friends and teammates. If it allows only them, the game sends your All messages to Team chat instead.",
        "Party messages need Party Chat turned on there too.",
        "The chat keys here must match the ones in Rocket League.",
        "Don't run Rocket League as administrator: Windows then blocks the keys.",
        "Chat can be off for players under 18, by parental controls or by a chat ban.",
        "Don't pick a key that Rocket League uses for something else. The game's own quick chats can stay as they are.",
    ];

    public void Dispose() => feed.Recorded -= OnRecorded;

    private void OnRecorded(object? sender, ActivityEntry entry) => refresh.Request();

    /// <summary>Adds what's new on top. Lines are matched by entry, because two can have the same time and text.</summary>
    private void Refresh()
    {
        var entries = feed.Entries;
        var known = Lines.Count == 0 ? entries.Count : entries.TakeWhile(e => !ReferenceEquals(e, Lines[0].Entry)).Count();
        if (known == entries.Count)
        {
            Lines.Clear();
        }

        for (var i = known - 1; i >= 0; i--)
        {
            Lines.Insert(0, new ActivityLineViewModel(entries[i], time.LocalTimeZone));
        }

        while (Lines.Count > entries.Count)
        {
            Lines.RemoveAt(Lines.Count - 1);
        }

        Latest = Lines.FirstOrDefault();
    }
}
