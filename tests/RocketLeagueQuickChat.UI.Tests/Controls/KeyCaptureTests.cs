using System.Windows.Input;
using RocketLeagueQuickChat.Application.Tests.TestSupport;
using RocketLeagueQuickChat.Domain.Keys;
using RocketLeagueQuickChat.Presentation.Chats;
using RocketLeagueQuickChat.Presentation.Tests.TestSupport;
using RocketLeagueQuickChat.UI.Controls;

namespace RocketLeagueQuickChat.UI.Tests.Controls;

public sealed class KeyCaptureTests : IAsyncLifetime
{
    /// <summary>What the keyboard says is down when a recording starts.</summary>
    private readonly HashSet<Key> down = [];
    private readonly KeyCapture capture;
    private Harness app = null!;
    private int released;

    public KeyCaptureTests() => capture = new KeyCapture(down.Contains);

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
        Assert.True(capture.KeyDown(key, ModifierKeys.None, isRepeat: true));
        Assert.True(Recorder.IsRecording);
        Assert.True(Up(key));

        Assert.True(Recorder.IsRecording);
        Assert.Null(Recorder.Refusal);
        Assert.Equal(0, released);
    }

    [Fact]
    public void The_key_that_ends_a_recording_goes_no_further_until_it_comes_up()
    {
        capture.Start();

        Assert.True(Down(Key.F13));
        Assert.Equal(TestChats.F13, Recorder.Chord);
        Assert.True(capture.KeyDown(Key.F13, ModifierKeys.None, isRepeat: true));
        Assert.Equal(0, released);

        Assert.True(Up(Key.F13));
        Assert.Equal(1, released);
        Assert.False(Down(Key.F13));
    }

    [Fact]
    public void Enter_can_start_another_recording_after_the_first()
    {
        capture.Start();
        _ = Down(Key.F13);
        _ = Up(Key.F13);

        Assert.True(Down(Key.Enter));

        Assert.True(Recorder.IsRecording);
        Assert.Equal(TestChats.F13, Recorder.Chord);
    }

    [Fact]
    public void Escape_ends_a_recording_and_does_not_close_the_editor_too()
    {
        capture.Start();

        Assert.True(Down(Key.Escape));
        Assert.False(Recorder.IsRecording);
        Assert.True(Up(Key.Escape));

        // The next one is for the window.
        Assert.False(Down(Key.Escape));
        Assert.Equal(0, released);
    }

    [Theory]
    [InlineData(ModifierKeys.None, KeyModifiers.None)]
    [InlineData(ModifierKeys.Control, KeyModifiers.Control)]
    [InlineData(ModifierKeys.Alt, KeyModifiers.Alt)]
    [InlineData(ModifierKeys.Shift, KeyModifiers.Shift)]
    [InlineData(ModifierKeys.Control | ModifierKeys.Alt | ModifierKeys.Shift, KeyModifiers.Control | KeyModifiers.Alt | KeyModifiers.Shift)]
    public void The_modifiers_held_with_the_key_belong_to_it(ModifierKeys held, KeyModifiers expected)
    {
        capture.Start();

        Assert.True(capture.KeyDown(Key.F13, held, isRepeat: false));

        Assert.Equal(new KeyChord(VirtualKeys.F13, expected), Recorder.Chord);
    }

    /// <summary>Windows never sends it, so the quick chat would never be typed.</summary>
    [Fact]
    public void A_key_pressed_with_the_Windows_key_is_refused()
    {
        capture.Start();

        Assert.True(capture.KeyDown(Key.F13, ModifierKeys.Windows, isRepeat: false));

        Assert.Null(Recorder.Chord);
        Assert.Equal(KeyRecorderViewModel.WindowsKeyMessage, Recorder.Refusal);
    }

    /// <summary>Ctrl+N opened the editor. Once Ctrl comes up, WPF reports the N that is still held as a new press.</summary>
    [Fact]
    public void A_key_held_since_before_the_recording_is_not_for_it()
    {
        down.UnionWith([Key.LeftCtrl, Key.N]);
        capture.Start();

        Assert.True(capture.KeyDown(Key.N, ModifierKeys.Control, isRepeat: true));
        Assert.True(capture.KeyUp(Key.LeftCtrl, ModifierKeys.None));
        Assert.True(Down(Key.N));
        Assert.True(Up(Key.N));
        Assert.True(Recorder.IsRecording);
        Assert.Null(Recorder.Chord);
        Assert.Equal(0, released);

        // Pressed again, it is.
        Assert.True(Down(Key.N));
        Assert.Equal(new KeyChord('N', KeyModifiers.None), Recorder.Chord);
    }

    /// <summary>It came up while another window had the keyboard, and WPF still takes it for a repeat.</summary>
    [Fact]
    public void A_key_released_elsewhere_can_be_picked_at_its_next_press()
    {
        down.Add(Key.F13);
        capture.Start();
        capture.Forget();
        down.Clear();
        capture.Start();

        Assert.True(capture.KeyDown(Key.F13, ModifierKeys.None, isRepeat: true));

        Assert.Equal(TestChats.F13, Recorder.Chord);
    }

    [Theory]
    [InlineData(Key.Enter)]
    [InlineData(Key.Space)]
    public void A_key_held_since_before_the_focus_came_here_starts_nothing(Key key)
    {
        Assert.True(capture.KeyDown(key, ModifierKeys.None, isRepeat: true));

        Assert.False(Recorder.IsRecording);
        Assert.False(Up(key));
    }

    [Theory]
    [InlineData(ModifierKeys.None)]
    [InlineData(ModifierKeys.Shift)]
    public void Tab_moves_on(ModifierKeys modifiers)
    {
        capture.Start();

        Assert.False(capture.KeyDown(Key.Tab, modifiers, isRepeat: false));

        Assert.False(Recorder.IsRecording);
        Assert.Null(Recorder.Chord);
    }

    [Fact]
    public void Held_modifiers_show_and_are_kept_from_everything_else()
    {
        capture.Start();

        Assert.True(capture.KeyDown(Key.LeftCtrl, ModifierKeys.Control, isRepeat: false));
        Assert.StartsWith("Ctrl+", Recorder.Held, StringComparison.Ordinal);
        Assert.True(capture.KeyUp(Key.LeftCtrl, ModifierKeys.None));
        Assert.Equal("", Recorder.Held);
        Assert.True(Recorder.IsRecording);
    }

    [Fact]
    public void A_refused_key_leaves_the_recording_on()
    {
        capture.Start();

        Assert.True(Down(Key.F14));

        // Still held: it's refused once, not each time Windows repeats it.
        var changes = 0;
        Recorder.PropertyChanged += (_, e) => changes += e.PropertyName == nameof(Recorder.Refusal) ? 1 : 0;
        Assert.True(Down(Key.F14));
        Assert.True(Up(Key.F14));
        Assert.Equal(0, changes);

        Assert.True(Recorder.IsRecording);
        Assert.NotNull(Recorder.Refusal);
        Assert.Equal(0, released);

        // Refused again at the next press.
        Assert.True(Down(Key.F14));
        Assert.Equal(2, changes);
    }

    [Fact]
    public void Without_a_recording_every_other_key_works_as_usual()
    {
        Assert.False(Down(Key.Tab));
        Assert.False(Down(Key.A));
        Assert.False(Up(Key.A));
        Assert.False(capture.KeyDown(Key.Enter, ModifierKeys.Control, isRepeat: false));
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

    private bool Down(Key key) => capture.KeyDown(key, ModifierKeys.None, isRepeat: false);

    private bool Up(Key key) => capture.KeyUp(key, ModifierKeys.None);
}
