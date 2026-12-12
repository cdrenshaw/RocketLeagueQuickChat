using System.Windows.Input;
using RocketLeagueQuickChat.Application.Tests.TestSupport;
using RocketLeagueQuickChat.Presentation.Chats;
using RocketLeagueQuickChat.Presentation.Tests.TestSupport;
using RocketLeagueQuickChat.UI.Controls;

namespace RocketLeagueQuickChat.UI.Tests.Controls;

public sealed class KeyCaptureTests : IAsyncLifetime
{
    private readonly KeyCapture capture = new();
    private Harness app = null!;
    private int released;

    private KeyRecorderViewModel Recorder => capture.Recorder!;

    public async ValueTask InitializeAsync()
    {
        app = await Harness.StartAsync(TestChats.Chat("Taken", TestChats.F14));
        capture.Recorder = (await app.AddAsync()).Key;
        capture.Released += (_, _) => released++;
    }

    public ValueTask DisposeAsync()
    {
        app.Dispose();
        return ValueTask.CompletedTask;
    }

    [Theory]
    [InlineData(Key.Enter)]
    [InlineData(Key.Space)]
    public void The_key_that_starts_a_recording_is_not_recorded(Key key)
    {
        Assert.True(Down(key));
        Assert.True(Recorder.IsRecording);

        // Still held: Windows repeats it.
        Assert.True(Down(key));
        Assert.True(Recorder.IsRecording);
        Assert.True(Up(key));

        Assert.True(Recorder.IsRecording);
        Assert.Null(Recorder.Refusal);
        Assert.Equal(0, released);
    }

    [Fact]
    public void The_key_that_ends_a_recording_goes_no_further_until_it_comes_up()
    {
        Recorder.StartCommand.Execute(null);

        Assert.True(Down(Key.F13));
        Assert.Equal(TestChats.F13, Recorder.Chord);
        Assert.True(Down(Key.F13));
        Assert.Equal(0, released);

        Assert.True(Up(Key.F13));
        Assert.Equal(1, released);
        Assert.False(Down(Key.F13));
    }

    [Fact]
    public void Enter_can_start_another_recording_after_the_first()
    {
        Recorder.StartCommand.Execute(null);
        _ = Down(Key.F13);
        _ = Up(Key.F13);

        Assert.True(Down(Key.Enter));

        Assert.True(Recorder.IsRecording);
        Assert.Equal(TestChats.F13, Recorder.Chord);
    }

    [Fact]
    public void Escape_ends_a_recording_and_does_not_close_the_editor_too()
    {
        Recorder.StartCommand.Execute(null);

        Assert.True(Down(Key.Escape));
        Assert.False(Recorder.IsRecording);
        Assert.True(Up(Key.Escape));

        // The next one is for the window.
        Assert.False(Down(Key.Escape));
    }

    [Theory]
    [InlineData(ModifierKeys.None)]
    [InlineData(ModifierKeys.Shift)]
    public void Tab_moves_on(ModifierKeys modifiers)
    {
        Recorder.StartCommand.Execute(null);

        Assert.False(capture.KeyDown(Key.Tab, modifiers));

        Assert.False(Recorder.IsRecording);
        Assert.Null(Recorder.Chord);
    }

    [Fact]
    public void Held_modifiers_show_and_are_kept_from_everything_else()
    {
        Recorder.StartCommand.Execute(null);

        Assert.True(capture.KeyDown(Key.LeftCtrl, ModifierKeys.Control));
        Assert.StartsWith("Ctrl+", Recorder.Held, StringComparison.Ordinal);
        Assert.True(capture.KeyUp(Key.LeftCtrl, ModifierKeys.None));
        Assert.Equal("", Recorder.Held);
        Assert.True(Recorder.IsRecording);
    }

    [Fact]
    public void A_refused_key_leaves_the_recording_on()
    {
        Recorder.StartCommand.Execute(null);

        Assert.True(Down(Key.F14));
        Assert.True(Up(Key.F14));

        Assert.True(Recorder.IsRecording);
        Assert.NotNull(Recorder.Refusal);
        Assert.Equal(0, released);
    }

    [Fact]
    public void Without_a_recording_every_other_key_works_as_usual()
    {
        Assert.False(Down(Key.Tab));
        Assert.False(Down(Key.A));
        Assert.False(Up(Key.A));
        Assert.False(capture.KeyDown(Key.Enter, ModifierKeys.Control));
        Assert.False(Recorder.IsRecording);
    }

    /// <summary>The release goes to whatever has the keyboard then, so waiting for it would swallow the key's next press.</summary>
    [Fact]
    public void Losing_the_keyboard_ends_it_and_forgets_the_held_key()
    {
        _ = Down(Key.Enter);

        capture.Forget();

        Assert.False(Recorder.IsRecording);
        Assert.Equal(["Suspend", "Resume"], app.Hotkeys.CaptureCalls);
        Assert.True(Down(Key.Enter));
        Assert.True(Recorder.IsRecording);
    }

    [Theory]
    [InlineData(Key.System, Key.F4)]
    [InlineData(Key.ImeProcessed, Key.A)]
    [InlineData(Key.DeadCharProcessed, Key.Oem3)]
    [InlineData(Key.F13, Key.F13)]
    public void The_real_key_is_found_behind_what_WPF_reports(Key reported, Key real) =>
        Assert.Equal(real, KeyCapture.RealKey(
            reported,
            reported == Key.System ? real : Key.None,
            reported == Key.ImeProcessed ? real : Key.None,
            reported == Key.DeadCharProcessed ? real : Key.None));

    private bool Down(Key key) => capture.KeyDown(key, ModifierKeys.None);

    private bool Up(Key key) => capture.KeyUp(key, ModifierKeys.None);
}
