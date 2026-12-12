using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using RocketLeagueQuickChat.Application.Chats;
using RocketLeagueQuickChat.Domain.Chats;
using RocketLeagueQuickChat.Presentation.Common;
using RocketLeagueQuickChat.Presentation.Shell;

namespace RocketLeagueQuickChat.Presentation.Chats;

/// <summary>
/// The bar that brings deleted quick chats back. It holds the only copy of them, so one leaves it only when it's back in the
/// list, when its time is up, or when the player closes the bar. After an undo that failed there is no time limit.
/// </summary>
public sealed partial class UndoDeleteViewModel : ObservableObject, IDisposable
{
    internal static readonly TimeSpan OpenTime = TimeSpan.FromSeconds(10);

    private readonly QuickChatService service;
    private readonly QuickChatOverview overview;
    private readonly ServiceCalls calls;
    private readonly NoticeViewModel notice;
    private readonly UiTimer timer;
    private readonly List<QuickChat> deleted = [];
    private bool hasFailed;
    private bool isUndoing;

    public UndoDeleteViewModel(
        QuickChatService service,
        QuickChatOverview overview,
        ServiceCalls calls,
        NoticeViewModel notice,
        TimeProvider time,
        IUiDispatcher dispatcher)
    {
        this.service = service;
        this.overview = overview;
        this.calls = calls;
        this.notice = notice;
        timer = new UiTimer(time, dispatcher, Dismiss);
    }

    /// <summary>This quick chat is in the list again. After an undo of several, the last one.</summary>
    internal event EventHandler<Guid>? Restored;

    [ObservableProperty]
    public partial bool IsOpen { get; private set; }

    /// <summary>"Deleted "GG"", or "Deleted 2 quick chats".</summary>
    [ObservableProperty]
    public partial string Text { get; private set; } = "";

    /// <summary>The pointer or the keyboard is on the bar. It doesn't close under the player's hand.</summary>
    [ObservableProperty]
    public partial bool IsHeld { get; set; }

    public void Dispose() => timer.Dispose();

    internal void Add(QuickChat chat)
    {
        deleted.Add(chat);
        Update();
    }

    partial void OnIsHeldChanged(bool value) => Update();

    /// <summary>During an undo the player has already said what they want: the bar closes by itself, or stays if it failed.</summary>
    [RelayCommand]
    private void Dismiss()
    {
        if (isUndoing)
        {
            return;
        }

        deleted.Clear();
        hasFailed = false;
        Update();
    }

    /// <summary>It ignores a second press while it's busy, instead of being disabled and losing the keyboard focus.</summary>
    [RelayCommand(AllowConcurrentExecutions = true)]
    private async Task UndoAsync()
    {
        if (isUndoing)
        {
            return;
        }

        isUndoing = true;
        timer.Stop();
        List<string> news = [];
        Guid? last = null;
        foreach (var chat in deleted.ToArray())
        {
            try
            {
                var restored = await service.RestoreAsync(chat, CancellationToken.None);
                _ = deleted.Remove(chat);
                last = chat.Id;
                news.AddRange(restored.Warnings.Select(w => $"\"{chat.Label}\": {w.Message}"));
            }
            catch (Exception exception)
            {
                hasFailed = true;
                news.Add(calls.Describe(exception));
                break;
            }
        }

        if (deleted.Count == 0)
        {
            hasFailed = false;
        }

        if (news.Count > 0)
        {
            notice.ShowProblem(string.Join(" ", news));
        }

        overview.Refresh();
        isUndoing = false;
        Update();
        if (last is { } id)
        {
            Restored?.Invoke(this, id);
        }
    }

    private void Update()
    {
        IsOpen = deleted.Count > 0;
        if (IsOpen)
        {
            Text = deleted.Count == 1
                ? $"Deleted \"{deleted[0].Label}\""
                : string.Create(CultureInfo.InvariantCulture, $"Deleted {deleted.Count} quick chats");
        }

        if (IsOpen && !IsHeld && !hasFailed && !isUndoing)
        {
            timer.Start(OpenTime);
        }
        else
        {
            timer.Stop();
        }
    }
}
