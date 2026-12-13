using Microsoft.Extensions.Logging;
using RocketLeagueQuickChat.Application.Configuration;
using RocketLeagueQuickChat.Application.Input;
using RocketLeagueQuickChat.Application.Settings;
using RocketLeagueQuickChat.Domain.Chats;
using RocketLeagueQuickChat.Presentation.Chats;
using RocketLeagueQuickChat.Presentation.Common;

namespace RocketLeagueQuickChat.Presentation.Settings;

/// <summary>The keys that open the three chats in the game.</summary>
public sealed class ChatKeysViewModel : IDisposable
{
    public ChatKeysViewModel(
        QuickChatOverview overview,
        SettingsService settings,
        IHotkeySource hotkeys,
        ServiceCalls calls,
        ILogger<KeyRecorderViewModel> recorderLogger)
    {
        Keys =
        [
            .. Enum.GetValues<Channel>()
                .Select(channel => new ChatKeyViewModel(channel, overview, settings, hotkeys, calls, recorderLogger)),
        ];
        foreach (var key in Keys)
        {
            key.PickedForEditor += (_, _) => PickedForEditor?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>The editor has the key it asked for.</summary>
    internal event EventHandler? PickedForEditor;

    public IReadOnlyList<ChatKeyViewModel> Keys { get; }

    public void Dispose()
    {
        foreach (var key in Keys)
        {
            key.Recorder.Cancel();
        }
    }

    /// <summary>The editor needs this chat's key.</summary>
    internal void Ask(Channel channel) => Keys.Single(key => key.Channel == channel).Ask();

    /// <summary>The player has left the page.</summary>
    internal void StopAsking()
    {
        foreach (var key in Keys)
        {
            key.StopAsking();
        }
    }

    internal void Show(ConfigurationSnapshot snapshot)
    {
        foreach (var key in Keys)
        {
            key.Show(snapshot);
        }
    }
}
