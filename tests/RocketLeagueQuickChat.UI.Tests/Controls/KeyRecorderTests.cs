using System.Windows;
using System.Windows.Input;
using RocketLeagueQuickChat.Application.Tests.TestSupport;
using RocketLeagueQuickChat.Presentation.Chats;
using RocketLeagueQuickChat.Presentation.Tests.TestSupport;
using RocketLeagueQuickChat.UI.Controls;
using RocketLeagueQuickChat.UI.Tests.Support;

namespace RocketLeagueQuickChat.UI.Tests.Controls;

/// <summary>The control itself, in a window that is never shown. Every hotkey is paused for as long as it records.</summary>
[Collection(WpfApp.Collection)]
public sealed class KeyRecorderTests
{
    [Theory]
    [InlineData("the focus goes elsewhere")]
    [InlineData("another window comes to the front")]
    [InlineData("the editor closes")]
    [InlineData("another quick chat is opened")]
    public Task However_the_player_leaves_it_the_hotkeys_come_back(string way) => WpfApp.RunAsync(async () =>
    {
        using var app = await Harness.StartAsync();
        var (window, recorder, model) = await StartAsync(app);
        Assert.Equal(["Suspend"], app.Hotkeys.CaptureCalls);

        switch (way)
        {
            case "the focus goes elsewhere":
                recorder.RaiseEvent(new KeyboardFocusChangedEventArgs(Keyboard.PrimaryDevice, 0, recorder, null)
                {
                    RoutedEvent = Keyboard.LostKeyboardFocusEvent,
                });
                break;
            case "another window comes to the front":
                window.Leave();
                break;
            case "the editor closes":
                recorder.RaiseEvent(new RoutedEventArgs(FrameworkElement.UnloadedEvent));
                break;
            default:
                recorder.DataContext = (await app.AddAsync()).Key;
                break;
        }

        Assert.False(model.IsRecording);
        Assert.Equal(["Suspend", "Resume"], app.Hotkeys.CaptureCalls);
    });

    [Fact]
    public Task A_key_pressed_in_it_is_picked_and_goes_no_further() => WpfApp.RunAsync(async () =>
    {
        using var app = await Harness.StartAsync();
        var (_, recorder, model) = await StartAsync(app);
        var released = 0;
        recorder.KeyReleased += (_, _) => released++;

        Assert.True(TestKeyboard.Down(recorder, Key.F13));
        Assert.Equal(TestChats.F13, model.Chord);
        Assert.Equal(0, released);

        Assert.True(TestKeyboard.Up(recorder, Key.F13));
        Assert.Equal(1, released);
    });

    [Fact]
    public Task A_key_held_since_before_it_recorded_is_not_picked() => WpfApp.RunAsync(async () =>
    {
        using var app = await Harness.StartAsync();
        var (_, recorder, model) = await StartAsync(app);

        // Ctrl+N opened the editor, and N is still down.
        Assert.True(TestKeyboard.Down(recorder, Key.N, isRepeat: true, Key.LeftCtrl));

        Assert.True(model.IsRecording);
        Assert.Null(model.Chord);
    });

    /// <summary>WPF never reports the Windows key as a modifier.</summary>
    [Theory]
    [InlineData(Key.LWin)]
    [InlineData(Key.RWin)]
    public Task A_key_pressed_with_the_Windows_key_is_refused(Key windowsKey) => WpfApp.RunAsync(async () =>
    {
        using var app = await Harness.StartAsync();
        var (_, recorder, model) = await StartAsync(app);

        Assert.True(TestKeyboard.Down(recorder, Key.F13, held: windowsKey));

        Assert.Null(model.Chord);
        Assert.Equal(KeyRecorderViewModel.WindowsKeyMessage, model.Refusal);
        Assert.True(model.IsRecording);
    });

    private static async Task<(QuietWindow Window, KeyRecorder Recorder, KeyRecorderViewModel Model)> StartAsync(Harness app)
    {
        var model = (await app.AddAsync()).Key;
        var recorder = new KeyRecorder { DataContext = model };
        var window = new QuietWindow { Content = recorder };
        recorder.RaiseEvent(new RoutedEventArgs(FrameworkElement.LoadedEvent));
        model.StartCommand.Execute(null);
        return (window, recorder, model);
    }

    private sealed class QuietWindow : Window
    {
        public void Leave() => OnDeactivated(EventArgs.Empty);
    }
}
