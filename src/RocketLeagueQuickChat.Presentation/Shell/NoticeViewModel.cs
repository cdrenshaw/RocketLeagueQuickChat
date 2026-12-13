using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using RocketLeagueQuickChat.Presentation.Common;

namespace RocketLeagueQuickChat.Presentation.Shell;

/// <summary>
/// The one line at the bottom of the window that says what just happened. It needs no window: a notice shown while the window
/// is closed is there when the player opens it.
/// </summary>
public sealed partial class NoticeViewModel : ObservableObject, IDisposable
{
    internal static readonly TimeSpan InfoTime = TimeSpan.FromSeconds(10);

    private readonly UiTimer timer;

    public NoticeViewModel(TimeProvider time, IUiDispatcher dispatcher) => timer = new UiTimer(time, dispatcher, Dismiss);

    [ObservableProperty]
    public partial bool IsOpen { get; private set; }

    [ObservableProperty]
    public partial string Text { get; private set; } = "";

    [ObservableProperty]
    public partial NoticeLevel Level { get; private set; }

    public void ShowInfo(string text)
    {
        Show(text, NoticeLevel.Info);
        timer.Start(InfoTime);
    }

    /// <summary>For something the player still has to do: it stays until they close it.</summary>
    public void ShowLastingInfo(string text)
    {
        Show(text, NoticeLevel.Info);
        timer.Stop();
    }

    public void ShowProblem(string text)
    {
        Show(text, NoticeLevel.Problem);
        timer.Stop();
    }

    public void Dispose() => timer.Dispose();

    [RelayCommand]
    private void Dismiss()
    {
        timer.Stop();
        IsOpen = false;
    }

    private void Show(string text, NoticeLevel level)
    {
        Level = level;
        Text = text;
        IsOpen = true;
    }
}
