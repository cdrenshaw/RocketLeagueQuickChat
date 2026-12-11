using System.Globalization;
using RocketLeagueQuickChat.Application.Tests.Fakes;
using RocketLeagueQuickChat.Application.Typing;
using RocketLeagueQuickChat.Domain.Keys;
using RocketLeagueQuickChat.Domain.Typing;

namespace RocketLeagueQuickChat.Application.Tests.Typing;

/// <summary>Read through <see cref="TypingScript.EstimatedDuration"/>: the chat-open wait, the batch pauses, and 1 ms per event.</summary>
public class TypingEstimateTests
{
    [Fact]
    public void The_estimate_adds_the_waits_and_one_millisecond_per_event()
    {
        // 25 ms for chat to open, then 2 events for the chat key and 17 for the text.
        var script = Script("GG go!");

        Assert.Equal(19, script.EventCount);
        Assert.Equal(TimeSpan.FromMilliseconds(44), script.EstimatedDuration);
    }

    [Fact]
    public void Fast_typing_off_counts_its_extra_events() =>
        Assert.Equal(TimeSpan.FromMilliseconds(45), Script("GG go!", fast: false).EstimatedDuration);

    [Fact]
    public void Each_extra_text_batch_adds_the_batch_pause()
    {
        // Batches of 56 and 6 events, then 56, 56 and 6: 25 ms + 10 ms per later batch + 1 ms per event.
        var two = Script(new string('a', 29), fast: false);
        var three = Script(new string('a', 56), fast: false);

        Assert.Equal(2, two.TextBatchCount);
        Assert.Equal(64, two.EventCount);
        Assert.Equal(TimeSpan.FromMilliseconds(25 + 10 + 64), two.EstimatedDuration);

        Assert.Equal(3, three.TextBatchCount);
        Assert.Equal(120, three.EventCount);
        Assert.Equal(TimeSpan.FromMilliseconds(25 + 20 + 120), three.EstimatedDuration);
    }

    [Fact]
    public void A_zero_batch_pause_adds_nothing_between_batches()
    {
        var script = Script(new string('a', 56), fast: false, batchPauseMs: 0);

        Assert.Equal(3, script.TextBatchCount);
        Assert.Equal(TimeSpan.FromMilliseconds(25 + 120), script.EstimatedDuration);
    }

    [Theory]
    [InlineData(0, "0.1")]
    [InlineData(44, "0.1")]
    [InlineData(100, "0.1")]
    [InlineData(101, "0.2")]
    [InlineData(515, "0.6")]
    [InlineData(1000, "1.0")]
    public void The_estimate_reads_in_tenths_of_a_second_rounded_up(int ms, string seconds) =>
        Assert.Equal($"Takes about {seconds} s", TypingEstimate.Describe(TimeSpan.FromMilliseconds(ms)));

    [Fact]
    public void The_estimate_text_ignores_the_machine_culture()
    {
        var original = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("de-DE");

            Assert.Equal("Takes about 0.1 s", TypingEstimate.Describe(TimeSpan.FromMilliseconds(44)));
            Assert.Equal("Takes about 1.5 s", TypingEstimate.Describe(TimeSpan.FromMilliseconds(1500)));
        }
        finally
        {
            CultureInfo.CurrentCulture = original;
        }
    }

    private static TypingScript Script(string message, bool fast = true, int batchPauseMs = 10)
    {
        var settings = TypingSettings.Create(chatOpenWaitMs: 25, batchPauseMs, pressesOnly: fast).Value;
        var result = TypingScriptBuilder.Build(message, VirtualKeys.T, new FakeKeyLayout(), capsLockOn: false, settings);

        Assert.True(result.CanType);
        return result.Script;
    }
}
