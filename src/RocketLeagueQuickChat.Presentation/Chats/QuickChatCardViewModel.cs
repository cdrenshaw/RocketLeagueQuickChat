using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using RocketLeagueQuickChat.Domain.Chats;
using RocketLeagueQuickChat.Presentation.Common;

namespace RocketLeagueQuickChat.Presentation.Chats;

/// <summary>
/// One quick chat in the list. The same card stays with its quick chat through every change, so the keyboard focus and the
/// scroll position survive.
/// </summary>
public sealed partial class QuickChatCardViewModel : ObservableObject
{
    private readonly QuickChatListViewModel list;

    internal QuickChatCardViewModel(QuickChatListViewModel list, ChatState state)
    {
        this.list = list;
        Id = state.Chat.Id;
        Enabled = new SwitchViewModel(isOn => list.SetEnabledAsync(Id, isOn));
        Enabled.PropertyChanged += (_, _) => OnPropertyChanged(nameof(Name));
        Show(state);
    }

    public Guid Id { get; }

    /// <summary>"Ctrl+F1", or "No key".</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Name))]
    public partial string KeyText { get; private set; } = "";

    [ObservableProperty]
    public partial bool HasKey { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Name))]
    public partial Channel Channel { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Name))]
    public partial string Message { get; private set; } = "";

    /// <summary>What stops it from working, or null.</summary>
    [ObservableProperty]
    public partial string? Problem { get; private set; }

    /// <summary>The editor has this quick chat open.</summary>
    [ObservableProperty]
    public partial bool IsBeingEdited { get; internal set; }

    public SwitchViewModel Enabled { get; }

    /// <summary>What a screen reader says for the whole card.</summary>
    public string Name => $"{KeyText}, {Channel} chat, {Message}, {(Enabled.IsOn ? "on" : "off")}";

    internal void Show(ChatState state)
    {
        var chat = state.Chat;
        KeyText = chat.Trigger?.DisplayText ?? "No key";
        HasKey = chat.Trigger is not null;
        Channel = chat.Channel;
        Message = chat.Message;
        Problem = state.Problem;
        Enabled.Show(chat.IsEnabled);
    }

    [RelayCommand]
    private Task EditAsync() => list.EditAsync(Id);

    [RelayCommand]
    private Task DuplicateAsync() => list.DuplicateAsync(Id);

    [RelayCommand]
    private Task DeleteAsync() => list.DeleteAsync(Id);
}
