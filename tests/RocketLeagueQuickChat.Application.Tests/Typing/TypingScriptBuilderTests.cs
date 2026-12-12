using RocketLeagueQuickChat.Application.Tests.Fakes;
using RocketLeagueQuickChat.Application.Tests.TestSupport;
using RocketLeagueQuickChat.Application.Typing;
using RocketLeagueQuickChat.Domain.Keys;
using RocketLeagueQuickChat.Domain.Typing;

namespace RocketLeagueQuickChat.Application.Tests.Typing;

/// <summary>
/// The script ADR 0005 describes, built against <see cref="FakeKeyLayout"/>. Batch sizes are written "56, 6": the event
/// count of each text batch, in order. Key sequences are written "↓Shift ↓G ↑G", with modes checked separately.
/// </summary>
public class TypingScriptBuilderTests
{
    private const string Alphabet = "abcdefghijklmnopqrstuvwxyz";
    private const string Pangram = "The quick brown fox jumps over the lazy dog! ";
    private const ushort EndVirtualKey = 0x23;

    private static readonly PhysicalKey End = new(EndVirtualKey, 0x4F, false);
    private static readonly PhysicalKey Enter = new(VirtualKeys.Enter, 0x1C, false);
    private static readonly PhysicalKey Shift = new(VirtualKeys.LeftShift, 0x2A, false);

    // Every punctuation key, the keys whose scan codes match End's, Enter's and Esc's virtual-key codes ('h', '=', ']'),
    // double letters and runs of shifted characters.
    private static readonly string Mixed250 =
        Cycle("Wow!! GG, that's 100% skill: [nice] {shot} <3 ~ `ok` a+b=c; x/y? \"yes\" | \\o/ _-_ hm ", 250);

    private static readonly string[] Patterns = ["all caps", "alternating case", "repeated letters", "pangram"];

    private static readonly int[] Lengths = [1, 27, 28, 29, 56, 100, 250];

    private static readonly bool[] FastModes = [true, false];

    public static TheoryData<string, int, bool> PatternsAndLengths
    {
        get
        {
            var data = new TheoryData<string, int, bool>();
            foreach (var pattern in Patterns)
            {
                foreach (var length in Lengths)
                {
                    data.Add(pattern, length, true);
                    data.Add(pattern, length, false);
                }
            }

            return data;
        }
    }

    public static TheoryData<string, bool, string> SplitsAtTheLimit => new()
    {
        { new string('a', 27), false, "56" },
        { new string('a', 28), false, "54, 6" },
        { new string('a', 26) + "A", false, "52, 8" },
        { new string('a', 29), false, "56, 6" },
        { new string('a', 54), false, "56, 56" },
        { new string('a', 55), false, "56, 54, 6" },
        { new string('a', 56), false, "56, 56, 6" },
        { Alphabet + "1", true, "56" },
        { Alphabet + "12", true, "54, 6" },
        { Alphabet + "123", true, "56, 6" },
        { Alphabet + "a", true, "55" },
        { Alphabet + "B", true, "52, 8" },
    };

    public static TheoryData<string, bool> BoundaryMessages
    {
        get
        {
            var data = new TheoryData<string, bool>();
            string[] messages =
            [
                new string('a', 28), new string('a', 29), new string('a', 55), Alphabet + "12", Alphabet + "123",
                Alphabet + "B", Message("all caps", 60), Message("pangram", 250), Mixed250,
            ];

            foreach (var message in messages)
            {
                data.Add(message, true);
                data.Add(message, false);
            }

            return data;
        }
    }

    public static TheoryData<string, bool, bool> MessagesToType
    {
        get
        {
            var data = new TheoryData<string, bool, bool>();
            string[] messages = ["GG go!", "Nooo, sooo good!", "aA", "1!", "a  b", "x   y", "The quick brown fox jumps over the lazy dog!", Mixed250];
            foreach (var message in messages)
            {
                foreach (var fast in FastModes)
                {
                    data.Add(message, fast, false);
                    data.Add(message, fast, true);
                }
            }

            return data;
        }
    }

    // Batch structure

    [Fact]
    public void The_first_batch_is_the_chat_key_alone()
    {
        var batch = Script("GG go!").Batches[0];

        Assert.Equal(KeyBatchKind.ChatKey, batch.Kind);
        Assert.Equal(TimeSpan.Zero, batch.WaitBefore);
        Assert.False(batch.EndsWithEnter);
        Assert.Equal("↓T ↑T", Notation(batch.Events));
    }

    [Theory]
    [InlineData(VirtualKeys.T, 0x14)]
    [InlineData(VirtualKeys.Y, 0x15)]
    [InlineData(VirtualKeys.U, 0x16)]
    public void The_chat_key_goes_by_virtual_key_with_its_scan_code(ushort chatKey, ushort scanCode)
    {
        var result = TypingScriptBuilder.Build("GG go!", chatKey, new FakeKeyLayout(), capsLockOn: false, TypingSettings.Default);
        var key = new PhysicalKey(chatKey, scanCode, false);

        Assert.True(result.CanType);
        Assert.Equal([KeyEvent.Down(key, KeySendMode.VirtualKey), KeyEvent.Up(key, KeySendMode.VirtualKey)], result.Script.Batches[0].Events);
        Assert.Contains(chatKey, result.Script.KeysPressed);
    }

    // ChannelKeyBindings refuses End as a chat key. Were one to get through, the script's own check refuses it
    // rather than typing with an End where the chat key should be.
    [Fact]
    public void End_as_the_chat_key_breaks_the_script_rules() =>
        Assert.Throws<InvalidOperationException>(
            () => TypingScriptBuilder.Build("GG", VirtualKeys.End, new FakeKeyLayout(), capsLockOn: false, TypingSettings.Default));

    [Fact]
    public void Only_batch_0_is_the_chat_key_batch_and_only_the_last_ends_with_Enter()
    {
        var script = Script(new string('a', 60), fast: false);

        Assert.Equal([KeyBatchKind.ChatKey, KeyBatchKind.Text, KeyBatchKind.Text, KeyBatchKind.Text], script.Batches.Select(b => b.Kind));
        Assert.Equal([false, false, false, true], script.Batches.Select(b => b.EndsWithEnter));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(25)]
    [InlineData(1000)]
    public void The_first_text_batch_waits_for_chat_to_open(int chatOpenWaitMs)
    {
        var script = Script(new string('a', 60), chatOpenWaitMs: chatOpenWaitMs);

        Assert.Equal(TimeSpan.FromMilliseconds(chatOpenWaitMs), script.Batches[1].WaitBefore);
        Assert.Equal(TimeSpan.FromMilliseconds(chatOpenWaitMs), script.ChatOpenWait);
    }

    [Fact]
    public void Later_text_batches_wait_the_batch_pause()
    {
        var script = Script(Message("pangram", 250), batchPauseMs: 17);

        Assert.True(script.TextBatchCount >= 3, $"Only {script.TextBatchCount} text batches.");
        Assert.All(script.Batches.Skip(2), b => Assert.Equal(TimeSpan.FromMilliseconds(17), b.WaitBefore));
    }

    [Theory]
    [MemberData(nameof(PatternsAndLengths))]
    public void No_batch_holds_more_than_56_events(string pattern, int length, bool fast)
    {
        var script = Script(Message(pattern, length), fast);

        Assert.All(script.Batches, b => Assert.InRange(b.Events.Length, 1, TypingLimits.MaxEventsPerBatch));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_27_character_message_fills_one_text_batch_with_exactly_56_events(bool fast) =>
        Assert.Equal("56", TextBatchSizes(Script(Alphabet + "1", fast)));

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_first_batch_that_is_not_the_last_holds_28_characters_and_56_events(bool fast)
    {
        var script = Script(Alphabet + "123", fast);

        Assert.Equal("56, 6", TextBatchSizes(script));
        Assert.Equal(28, CharacterDowns(script.Batches[1]).Length);
        Assert.Equal("↓End ↑End ↓3 ↑3 ↓Enter ↑Enter", Notation(script.Batches[2].Events));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_middle_batch_holds_27_characters_after_End(bool fast)
    {
        var script = Script(Alphabet + "12" + Alphabet + "3" + "4", fast);
        var middle = script.Batches[2];

        Assert.Equal("56, 56, 6", TextBatchSizes(script));
        Assert.StartsWith("↓End ↑End ", Notation(middle.Events), StringComparison.Ordinal);
        Assert.DoesNotContain(middle.Events, e => e.Key.VirtualKey == VirtualKeys.Enter);
        Assert.Equal(27, CharacterDowns(middle).Length);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void The_last_later_batch_holds_26_characters_with_End_and_Enter(bool fast)
    {
        var full = Script(Alphabet + "12" + Alphabet, fast);
        var last = full.Batches[2];

        Assert.Equal("56, 56", TextBatchSizes(full));
        Assert.Equal(26, CharacterDowns(last).Length);
        Assert.StartsWith("↓End ↑End ", Notation(last.Events), StringComparison.Ordinal);
        Assert.EndsWith(" ↓Enter ↑Enter", Notation(last.Events), StringComparison.Ordinal);
        Assert.Equal("56, 54, 6", TextBatchSizes(Script(Alphabet + "12" + Alphabet + "3", fast)));
    }

    [Theory]
    [MemberData(nameof(SplitsAtTheLimit))]
    public void Text_batches_split_exactly_at_the_limit(string message, bool fast, string sizes) =>
        Assert.Equal(sizes, TextBatchSizes(Script(message, fast)));

    // End and Enter

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Every_text_batch_after_the_first_starts_with_End(bool fast)
    {
        var script = Script(Message("pangram", 250), fast);

        Assert.True(script.TextBatchCount >= 3, $"Only {script.TextBatchCount} text batches.");
        Assert.All(script.Batches.Skip(2), b =>
        {
            Assert.Equal(KeyEvent.Down(End, KeySendMode.VirtualKey), b.Events[0]);
            Assert.Equal(KeyEvent.Up(End, KeySendMode.VirtualKey), b.Events[1]);
            Assert.DoesNotContain(b.Events.Skip(2), IsEnd);
        });
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void The_first_text_batch_has_no_End(bool fast)
    {
        var script = Script(Message("pangram", 250), fast);

        Assert.DoesNotContain(script.Batches[0].Events, IsEnd);
        Assert.DoesNotContain(script.Batches[1].Events, IsEnd);
    }

    [Fact]
    public void End_goes_by_virtual_key_as_Windows_maps_it()
    {
        var ends = Script(Message("pangram", 250)).Batches.SelectMany(b => b.Events).Where(e => e.Key.VirtualKey == EndVirtualKey).ToList();

        Assert.NotEmpty(ends);
        Assert.All(ends, e =>
        {
            Assert.Equal(KeySendMode.VirtualKey, e.Mode);
            Assert.Equal(End, e.Key);
        });
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Exactly_one_Enter_ends_the_last_batch(bool fast)
    {
        // Mixed250 types '=', whose scan code 0x0D is Enter's virtual-key code: it must not count as Enter.
        var script = Script(Mixed250, fast);
        var enters = script.Batches
            .SelectMany((b, batch) => b.Events.Select((e, index) => (Batch: batch, Index: index, Event: e)))
            .Where(x => x.Event.Mode == KeySendMode.VirtualKey
                ? x.Event.Key.VirtualKey == VirtualKeys.Enter
                : x.Event.Key.ScanCode == 0x1C)
            .ToList();
        var last = script.Batches[^1].Events;

        Assert.Equal(2, enters.Count);
        Assert.All(enters, x => Assert.Equal(script.Batches.Length - 1, x.Batch));
        Assert.Equal([last.Length - 2, last.Length - 1], enters.Select(x => x.Index));
        Assert.Equal(KeyEvent.Down(Enter, KeySendMode.VirtualKey), last[^2]);
        Assert.Equal(KeyEvent.Up(Enter, KeySendMode.VirtualKey), last[^1]);
    }

    [Fact]
    public void Enter_goes_by_virtual_key()
    {
        var last = Script("GG go!").Batches[^1].Events;

        Assert.Equal(KeySendMode.VirtualKey, last[^2].Mode);
        Assert.Equal(KeySendMode.VirtualKey, last[^1].Mode);
        Assert.Equal(Enter, last[^2].Key);
        Assert.Equal(Enter, last[^1].Key);
    }

    [Theory]
    [MemberData(nameof(BoundaryMessages))]
    public void Every_text_batch_presses_at_least_one_character(string message, bool fast) =>
        Assert.All(Script(message, fast).Batches.Skip(1), b => Assert.NotEmpty(CharacterDowns(b)));

    // Keys and typed text

    [Theory]
    [MemberData(nameof(BoundaryMessages))]
    public void No_key_is_down_at_the_end_of_any_batch(string message, bool fast) =>
        _ = TypedTextSimulator.Type(Script(message, fast), capsLockOn: false);

    [Theory]
    [MemberData(nameof(MessagesToType))]
    public void Typing_the_script_reproduces_the_message(string message, bool fast, bool capsLockOn) =>
        Assert.Equal(message, TypedTextSimulator.Type(Script(message, fast, capsLockOn), capsLockOn));

    // Fast typing

    [Fact]
    public void Fast_typing_releases_a_key_before_pressing_it_again_for_the_next_character() =>
        Assert.Equal("↓Shift ↓G ↑G ↓G ↑G ↑Shift ↓Enter ↑Enter", Notation(Script("GG").Batches[1].Events));

    [Theory]
    [InlineData("GG")]
    [InlineData("ooo")]
    [InlineData("aA")]
    [InlineData("Aa")]
    [InlineData("1!")]
    [InlineData("!1")]
    [InlineData("a  b")]
    [InlineData("x   y")]
    public void Fast_typing_releases_a_key_before_the_next_character_on_the_same_key(string message)
    {
        var layout = new FakeKeyLayout();
        var events = Script(message).Batches[1].Events;
        var downs = Enumerable.Range(0, events.Length).Where(i => IsCharacterDown(events[i])).ToArray();
        var pairs = 0;

        Assert.Equal(message.Length, downs.Length);
        for (var i = 0; i + 1 < message.Length; i++)
        {
            var key = layout.MapCharacter(message[i])!.Value.Key;
            if (key != layout.MapCharacter(message[i + 1])!.Value.Key)
            {
                continue;
            }

            pairs++;
            var between = events.Skip(downs[i] + 1).Take(downs[i + 1] - downs[i] - 1);
            Assert.Contains(between, e => e.IsKeyUp && e.Mode == KeySendMode.ScanCode && e.Key.ScanCode == key.ScanCode);
        }

        Assert.True(pairs > 0, "No two characters in a row share a key.");
    }

    [Theory]
    [InlineData("GG go!")]
    [InlineData("Nooo, sooo good!")]
    [InlineData("aaaa")]
    public void Fast_typing_never_sends_two_downs_of_one_key_in_a_row(string message)
    {
        foreach (var batch in Script(message).Batches)
        {
            var events = batch.Events;
            Assert.DoesNotContain(
                Enumerable.Range(1, events.Length - 1),
                i => !events[i].IsKeyUp && events[i] == events[i - 1]);
        }
    }

    [Fact]
    public void Fast_typing_keeps_a_key_down_when_it_comes_back_after_other_keys()
    {
        var events = Script("aba").Batches[1].Events;

        Assert.Equal("↓A ↓B ↓A ↑B ↑A ↓Enter ↑Enter", Notation(events));
        Assert.Single(events, e => e.IsKeyUp && e.Key.VirtualKey == 'A');
    }

    [Fact]
    public void Fast_typing_releases_the_batch_keys_together_before_Enter()
    {
        Assert.Equal("↓A ↓B ↓C ↑C ↑B ↑A ↓Enter ↑Enter", Notation(Script("abc").Batches[1].Events));

        // In every batch of a long message, only releases follow the last character, then Enter in the last batch.
        foreach (var batch in Script(Message("pangram", 250)).Batches.Skip(1))
        {
            var events = batch.Events.Take(batch.Events.Length - (batch.EndsWithEnter ? 2 : 0)).ToArray();
            var lastDown = Array.FindLastIndex(events, e => !e.IsKeyUp);
            Assert.All(events[(lastDown + 1)..], e => Assert.True(e.IsKeyUp));
        }
    }

    [Fact]
    public void Fast_typing_off_presses_and_releases_each_character() =>
        Assert.Equal("↓A ↑A ↓B ↑B ↓Enter ↑Enter", Notation(Script("ab", fast: false).Batches[1].Events));

    [Fact]
    public void The_probe_message_matches_its_golden_scripts()
    {
        var fast = Script("GG go!", fast: true);
        var slow = Script("GG go!", fast: false);

        Assert.Equal(2, fast.Batches.Length);
        Assert.Equal("↓T ↑T", Notation(fast.Batches[0].Events));
        Assert.Equal(TimeSpan.FromMilliseconds(25), fast.Batches[1].WaitBefore);
        Assert.Equal(
            "↓Shift ↓G ↑G ↓G ↑Shift ↓Space ↓G ↓O ↓Shift ↓1 ↑1 ↑Shift ↑O ↑Space ↑G ↓Enter ↑Enter",
            Notation(fast.Batches[1].Events));
        Assert.Equal(17, fast.Batches[1].Events.Length);

        Assert.Equal(2, slow.Batches.Length);
        Assert.Equal(
            "↓Shift ↓G ↑G ↓G ↑G ↑Shift ↓Space ↑Space ↓G ↑G ↓O ↑O ↓Shift ↓1 ↑1 ↑Shift ↓Enter ↑Enter",
            Notation(slow.Batches[1].Events));
        Assert.Equal(18, slow.Batches[1].Events.Length);
    }

    // Shift and Caps Lock

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_run_of_shifted_characters_uses_one_Shift_press(bool fast)
    {
        var events = Script("GG!!", fast).Batches[1].Events;

        Assert.Single(events, e => !e.IsKeyUp && e.Key == Shift);
        Assert.Single(events, e => e.IsKeyUp && e.Key == Shift);
    }

    [Theory]
    [InlineData(true, "↓Shift ↓A ↑Shift ↓B ↑B ↑A ↓Enter ↑Enter")]
    [InlineData(false, "↓Shift ↓A ↑A ↑Shift ↓B ↑B ↓Enter ↑Enter")]
    public void Shift_comes_up_before_an_unshifted_character(bool fast, string expected) =>
        Assert.Equal(expected, Notation(Script("Ab", fast).Batches[1].Events));

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Shift_is_pressed_again_in_each_batch_a_shifted_run_crosses(bool fast)
    {
        var script = Script(Message("all caps", 60), fast);

        Assert.True(script.TextBatchCount >= 2, $"Only {script.TextBatchCount} text batches.");
        Assert.All(script.Batches.Skip(1), b =>
        {
            Assert.Single(b.Events, e => !e.IsKeyUp && e.Key == Shift);
            Assert.Single(b.Events, e => e.IsKeyUp && e.Key == Shift);
        });
    }

    [Theory]
    [MemberData(nameof(BoundaryMessages))]
    public void Shift_is_never_down_when_End_or_Enter_is_pressed(string message, bool fast)
    {
        foreach (var batch in Script(message, fast).Batches)
        {
            var shiftDown = false;
            foreach (var keyEvent in batch.Events)
            {
                if (keyEvent.Key == Shift)
                {
                    shiftDown = !keyEvent.IsKeyUp;
                }
                else if (IsEnd(keyEvent) || (keyEvent.Mode == KeySendMode.VirtualKey && keyEvent.Key.VirtualKey == VirtualKeys.Enter))
                {
                    Assert.False(shiftDown, $"Shift is down for {keyEvent}.");
                }
            }
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Characters_and_Shift_go_by_scan_code(bool fast)
    {
        var events = Script(Mixed250, fast).Batches.Skip(1).SelectMany(b => b.Events)
            .Where(e => !IsEnd(e) && !(e.Mode == KeySendMode.VirtualKey && e.Key.VirtualKey == VirtualKeys.Enter))
            .ToList();

        Assert.All(events, e =>
        {
            Assert.Equal(KeySendMode.ScanCode, e.Mode);
            Assert.False(e.Key.IsExtended);
        });
        Assert.Contains(events, e => e.Key == Shift);
    }

    [Theory]
    [InlineData(true, "↓H ↓Shift ↓I ↑Shift ↓Space ↓1 ↑1 ↓Shift ↓1 ↑1 ↑Shift ↑Space ↑I ↑H ↓Enter ↑Enter")]
    [InlineData(false, "↓H ↑H ↓Shift ↓I ↑I ↑Shift ↓Space ↑Space ↓1 ↑1 ↓Shift ↓1 ↑1 ↑Shift ↓Enter ↑Enter")]
    public void Caps_Lock_flips_Shift_for_letters_only(bool fast, string expected)
    {
        var script = Script("Hi 1!", fast, capsLockOn: true);

        Assert.Equal(expected, Notation(script.Batches[1].Events));
        Assert.Equal("Hi 1!", TypedTextSimulator.Type(script, capsLockOn: true));
    }

    [Theory]
    [InlineData(true, "↓Shift ↓H ↑Shift ↓I ↓Space ↓1 ↑1 ↓Shift ↓1 ↑1 ↑Shift ↑Space ↑I ↑H ↓Enter ↑Enter")]
    [InlineData(false, "↓Shift ↓H ↑H ↑Shift ↓I ↑I ↓Space ↑Space ↓1 ↑1 ↓Shift ↓1 ↑1 ↑Shift ↓Enter ↑Enter")]
    public void Without_Caps_Lock_the_layouts_Shift_is_used(bool fast, string expected)
    {
        var script = Script("Hi 1!", fast, capsLockOn: false);

        Assert.Equal(expected, Notation(script.Batches[1].Events));
        Assert.Equal("Hi 1!", TypedTextSimulator.Type(script, capsLockOn: false));
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(false, false)]
    public void The_script_never_presses_Caps_Lock(bool fast, bool capsLockOn)
    {
        var events = Script("The quick brown fox jumps over the lazy dog! TT tt", fast, capsLockOn).Batches.SelectMany(b => b.Events).ToList();

        Assert.DoesNotContain(events, e => e.Mode == KeySendMode.VirtualKey && e.Key.VirtualKey == VirtualKeys.CapsLock);
        Assert.DoesNotContain(events, e => e.Mode == KeySendMode.ScanCode && e.Key.ScanCode == 0x3A);

        // T's scan code, 0x14, is Caps Lock's virtual-key code. It is typed, and not mistaken for Caps Lock.
        Assert.Contains(events, e => e.Mode == KeySendMode.ScanCode && e.Key.ScanCode == 0x14);
    }

    // Untypeable characters

    [Fact]
    public void An_untypeable_character_gives_no_script_and_names_it()
    {
        var result = Build("Ol\u00E9");

        Assert.False(result.CanType);
        Assert.Null(result.Script);
        Assert.Equal(['\u00E9'], result.UntypeableCharacters);
    }

    [Fact]
    public void Each_untypeable_character_is_named_once_in_order() =>
        Assert.Equal(['\u00E9', '\u00F1'], Build("\u00E9\u00F1\u00E9 x").UntypeableCharacters);

    [Fact]
    public void A_character_on_an_extended_key_is_untypeable()
    {
        var layout = new FakeKeyLayout();
        layout.MarkExtended('/');

        var result = TypingScriptBuilder.Build("a/b", VirtualKeys.T, layout, capsLockOn: false, TypingSettings.Default);

        Assert.False(result.CanType);
        Assert.Equal(['/'], result.UntypeableCharacters);
    }

    [Fact]
    public void A_character_with_no_scan_code_is_untypeable()
    {
        var layout = new FakeKeyLayout();
        layout.MarkNoScanCode('/');

        var result = TypingScriptBuilder.Build("a/b", VirtualKeys.T, layout, capsLockOn: false, TypingSettings.Default);

        Assert.False(result.CanType);
        Assert.Equal(['/'], result.UntypeableCharacters);
    }

    // Code points, not chars: theory data is serialized as UTF-8, which would replace a lone surrogate.
    [Theory]
    [InlineData(0x000D)]
    [InlineData(0x001B)]
    [InlineData(0x0009)]
    [InlineData(0x0008)]
    [InlineData(0x200B)]
    [InlineData(0x2028)]
    [InlineData(0xD83D)]
    public void A_control_character_is_untypeable_even_if_the_layout_maps_it(int code)
    {
        var character = (char)code;
        var layout = new FakeKeyLayout { MapControlCharacters = true };

        var result = TypingScriptBuilder.Build($"a{character}b", VirtualKeys.T, layout, capsLockOn: false, TypingSettings.Default);

        Assert.False(result.CanType);
        Assert.Equal([character], result.UntypeableCharacters);
        Assert.DoesNotContain(character, layout.Asked);
        if (code < 0x20)
        {
            Assert.NotNull(layout.MapCharacter(character));
        }
    }

    // Script properties and arguments

    [Fact]
    public void The_script_lists_every_key_it_presses()
    {
        const string message = "Hello there, this one is longer!";
        var layout = new FakeKeyLayout();
        var script = Script(message, fast: false);
        var expected = message
            .Select(c => layout.MapCharacter(c)!.Value.Key.VirtualKey)
            .Concat([VirtualKeys.T, VirtualKeys.Enter, EndVirtualKey, VirtualKeys.LeftShift, VirtualKeys.Escape])
            .Distinct()
            .Order()
            .ToArray();

        Assert.Equal(2, script.TextBatchCount);
        Assert.Equal(expected, script.KeysPressed.Order().ToArray());
    }

    [Fact]
    public void The_escape_key_comes_from_the_layout() =>
        Assert.Equal(new FakeKeyLayout().MapVirtualKey(VirtualKeys.Escape), Script("GG").EscapeKey);

    [Fact]
    public void An_empty_message_is_rejected() =>
        Assert.Throws<ArgumentException>(() => Build(""));

    [Fact]
    public void A_zero_chat_key_is_rejected() =>
        Assert.Throws<ArgumentOutOfRangeException>(
            () => TypingScriptBuilder.Build("GG", 0, new FakeKeyLayout(), capsLockOn: false, TypingSettings.Default));

    private static TypingScriptResult Build(string message) =>
        TypingScriptBuilder.Build(message, VirtualKeys.T, new FakeKeyLayout(), capsLockOn: false, TypingSettings.Default);

    private static TypingScript Script(
        string message, bool fast = true, bool capsLockOn = false, int chatOpenWaitMs = 25, int batchPauseMs = 10)
    {
        var settings = TypingSettings.Create(chatOpenWaitMs, batchPauseMs, pressesOnly: fast).Value;
        var result = TypingScriptBuilder.Build(message, VirtualKeys.T, new FakeKeyLayout(), capsLockOn, settings);

        Assert.True(result.CanType, $"Can't type: {string.Concat(result.UntypeableCharacters)}");
        return result.Script;
    }

    private static string Message(string pattern, int length) => pattern switch
    {
        "all caps" => Cycle("ABCDEFGHIJKLMNOPQRSTUVWXYZ", length),
        "alternating case" => Cycle("aBcDeFgHiJkLmNoPqRsTuVwXyZ", length),
        "repeated letters" => Cycle("aaabbbcccdddeeefffggghhhiiijjjkkklllmmmnnnooopppqqqrrrssstttuuuvvvwwwxxxyyyzzz", length),
        "pangram" => Cycle(Pangram, length),
        _ => throw new ArgumentOutOfRangeException(nameof(pattern), pattern, null),
    };

    private static string Cycle(string text, int length) =>
        string.Concat(Enumerable.Repeat(text, (length / text.Length) + 1))[..length];

    private static string Notation(IEnumerable<KeyEvent> events) => string.Join(
        " ",
        events.Select(e => (e.IsKeyUp ? "↑" : "↓") + (e.Key.VirtualKey == VirtualKeys.LeftShift ? "Shift" : VirtualKeys.Name(e.Key.VirtualKey))));

    private static string TextBatchSizes(TypingScript script) => string.Join(", ", script.Batches.Skip(1).Select(b => b.Events.Length));

    private static KeyEvent[] CharacterDowns(KeyBatch batch) => [.. batch.Events.Where(IsCharacterDown)];

    private static bool IsCharacterDown(KeyEvent e) =>
        e.Mode == KeySendMode.ScanCode && !e.IsKeyUp && e.Key.VirtualKey != VirtualKeys.LeftShift;

    private static bool IsEnd(KeyEvent e) => e.Mode == KeySendMode.VirtualKey && e.Key.VirtualKey == EndVirtualKey;
}
