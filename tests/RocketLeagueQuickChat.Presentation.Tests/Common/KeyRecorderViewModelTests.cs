using RocketLeagueQuickChat.Application.Tests.Fakes;
using RocketLeagueQuickChat.Domain.Keys;
using RocketLeagueQuickChat.Presentation.Common;

namespace RocketLeagueQuickChat.Presentation.Tests.Common;

public sealed class KeyRecorderViewModelTests
{
    private static readonly KeyChord Taken = new(VirtualKeys.F4);

    private readonly FakeHotkeySource hotkeys = new();
    private readonly ListLogger<KeyRecorderViewModel> logger = new();
    private readonly KeyRecorderViewModel recorder;

    public KeyRecorderViewModelTests() =>
        recorder = new KeyRecorderViewModel(
            hotkeys,
            new KeyRecorderTexts("Key", "Press a key", "Press a key now.", "Press Enter first."),
            chord => chord == Taken ? "F4 is taken." : null,
            logger);

    public static TheoryData<string> Endings => ["key", "escape", "cancel", "clear"];

    [Fact]
    public void A_key_is_picked_by_pressing_it()
    {
        Start();
        Assert.True(recorder.IsRecording);

        recorder.Press(VirtualKeys.F13, KeyModifiers.Control, isWindowsKeyDown: false);

        Assert.False(recorder.IsRecording);
        Assert.Equal(new KeyChord(VirtualKeys.F13, KeyModifiers.Control), recorder.Chord);
        Assert.Equal("Ctrl+F13", recorder.Text);
        Assert.Equal(["Suspend", "Resume"], hotkeys.CaptureCalls);
    }

    [Theory]
    [MemberData(nameof(Endings))]
    public void However_it_ends_the_keys_come_back_exactly_once(string ending)
    {
        recorder.Chord = new KeyChord(VirtualKeys.F24);
        Start();

        End(ending);
        recorder.Cancel();
        recorder.Press(VirtualKeys.F13, KeyModifiers.None, isWindowsKeyDown: false);

        Assert.False(recorder.IsRecording);
        Assert.Equal(["Suspend", "Resume"], hotkeys.CaptureCalls);
    }

    /// <summary>The view does this when it can't take the keyboard.</summary>
    [Fact]
    public void Cancelling_as_soon_as_it_starts_still_brings_the_keys_back()
    {
        recorder.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(KeyRecorderViewModel.IsRecording) && recorder.IsRecording)
            {
                recorder.Cancel();
            }
        };

        Start();

        Assert.False(recorder.IsRecording);
        Assert.Equal(["Suspend", "Resume"], hotkeys.CaptureCalls);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void The_request_to_record_is_used_once(bool starts)
    {
        recorder.RecordWhenShown = true;

        if (starts)
        {
            Start();
        }
        else
        {
            recorder.Cancel();
        }

        Assert.False(recorder.RecordWhenShown);
    }

    [Theory]
    [InlineData("escape")]
    [InlineData("cancel")]
    public void Giving_up_keeps_the_key_there_was(string ending)
    {
        recorder.Chord = new KeyChord(VirtualKeys.F24);
        Start();

        End(ending);

        Assert.Equal("F24", recorder.Text);
    }

    [Fact]
    public void Clear_leaves_no_key()
    {
        Assert.False(recorder.ClearCommand.CanExecute(null));
        recorder.Chord = new KeyChord(VirtualKeys.F24);
        Assert.True(recorder.ClearCommand.CanExecute(null));

        recorder.ClearCommand.Execute(null);

        Assert.Null(recorder.Chord);
        Assert.Equal("No key", recorder.Text);
        Assert.Empty(hotkeys.CaptureCalls);
    }

    [Fact]
    public void A_refused_key_says_why_and_the_next_one_can_be_better()
    {
        Start();

        recorder.Press(Taken.Key, KeyModifiers.None, isWindowsKeyDown: false);
        Assert.Equal("F4 is taken.", recorder.Refusal);
        recorder.Press(VirtualKeys.F13, KeyModifiers.None, isWindowsKeyDown: true);
        Assert.Equal(KeyRecorderViewModel.WindowsKeyMessage, recorder.Refusal);
        Assert.True(recorder.IsRecording);
        Assert.Null(recorder.Chord);

        recorder.Press(VirtualKeys.F13, KeyModifiers.None, isWindowsKeyDown: false);
        Assert.Null(recorder.Refusal);
        Assert.Equal("F13", recorder.Text);
    }

    /// <summary>A screen reader hears only changes.</summary>
    [Fact]
    public void The_same_refusal_twice_is_a_change_both_times()
    {
        List<string?> said = [];
        recorder.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(KeyRecorderViewModel.Refusal))
            {
                said.Add(recorder.Refusal);
            }
        };
        Start();

        recorder.Press(Taken.Key, KeyModifiers.None, isWindowsKeyDown: false);
        recorder.Press(Taken.Key, KeyModifiers.None, isWindowsKeyDown: false);

        Assert.Equal(["F4 is taken.", null, "F4 is taken."], said);
    }

    /// <summary>An owner that stores what is picked must not hear of a key that is only shown.</summary>
    [Fact]
    public void Only_what_the_player_does_counts_as_picked()
    {
        List<KeyChord?> picked = [];
        recorder.Picked += (_, _) => picked.Add(recorder.Chord);

        recorder.Chord = new KeyChord(VirtualKeys.F24);
        Start();
        recorder.Press(Taken.Key, KeyModifiers.None, isWindowsKeyDown: false);
        recorder.Press(VirtualKeys.Escape, KeyModifiers.None, isWindowsKeyDown: false);
        Assert.Empty(picked);

        Start();
        recorder.Press(VirtualKeys.F13, KeyModifiers.None, isWindowsKeyDown: false);
        recorder.ClearCommand.Execute(null);
        Assert.Equal([new KeyChord(VirtualKeys.F13), null], picked);
    }

    [Fact]
    public void A_screen_reader_hears_whose_key_it_is()
    {
        Assert.Equal("Key: No key", recorder.SpokenText);

        recorder.Chord = new KeyChord(VirtualKeys.F13, KeyModifiers.Control);

        Assert.Equal("Key: Ctrl+F13", recorder.SpokenText);
    }

    [Fact]
    public void Held_modifiers_show_while_no_key_is_down()
    {
        recorder.ShowHeld(KeyModifiers.Control);
        Assert.Equal("", recorder.Held);

        Start();
        recorder.ShowHeld(KeyModifiers.Control | KeyModifiers.Shift);
        Assert.Equal("Ctrl+Shift+…", recorder.Held);
        recorder.ShowHeld(KeyModifiers.None);
        Assert.Equal("", recorder.Held);

        recorder.ShowHeld(KeyModifiers.Alt);
        recorder.Cancel();
        Assert.Equal("", recorder.Held);
    }

    [Fact]
    public void Starting_twice_pauses_the_keys_once()
    {
        Start();
        Start();

        Assert.Equal(["Suspend"], hotkeys.CaptureCalls);
    }

    [Fact]
    public void A_failure_to_pause_is_logged_and_recording_goes_on()
    {
        hotkeys.CaptureFailure = new InvalidOperationException("The input thread is gone.");

        Start();
        recorder.Press(VirtualKeys.F13, KeyModifiers.None, isWindowsKeyDown: false);

        Assert.Equal("F13", recorder.Text);
        Assert.Equal([5001, 5001], logger.EventIds);
    }

    private void Start() => recorder.StartCommand.Execute(null);

    private void End(string how)
    {
        switch (how)
        {
            case "key":
                recorder.Press(VirtualKeys.F13, KeyModifiers.None, isWindowsKeyDown: false);
                break;
            case "escape":
                recorder.Press(VirtualKeys.Escape, KeyModifiers.None, isWindowsKeyDown: false);
                break;
            case "cancel":
                recorder.Cancel();
                break;
            default:
                recorder.ClearCommand.Execute(null);
                break;
        }
    }
}
