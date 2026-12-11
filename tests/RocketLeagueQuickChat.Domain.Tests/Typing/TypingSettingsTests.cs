using RocketLeagueQuickChat.Domain.Typing;

namespace RocketLeagueQuickChat.Domain.Tests.Typing;

public class TypingSettingsTests
{
    [Fact]
    public void Defaults_wait_25_ms_for_chat_pause_10_ms_between_batches_and_type_fast()
    {
        var settings = TypingSettings.Default;

        Assert.Equal(25, settings.ChatOpenWaitMs);
        Assert.Equal(10, settings.BatchPauseMs);
        Assert.True(settings.PressesOnly);
    }

    [Theory]
    [InlineData(TypingSettings.LowestMs)]
    [InlineData(25)]
    [InlineData(TypingSettings.HighestMs)]
    public void Each_wait_accepts_its_full_span(int ms)
    {
        Assert.Equal(ms, TypingSettings.Default.WithChatOpenWait(ms).Value.ChatOpenWaitMs);
        Assert.Equal(ms, TypingSettings.Default.WithBatchPause(ms).Value.BatchPauseMs);
    }

    [Theory]
    [InlineData(TypingSettings.LowestMs - 1)]
    [InlineData(TypingSettings.HighestMs + 1)]
    public void The_chat_open_wait_rejects_values_outside_its_limits(int ms)
    {
        var problem = Assert.Single(TypingSettings.Default.WithChatOpenWait(ms).Problems);

        Assert.Equal(TypingSettings.ChatOpenWaitField, problem.Field);
        Assert.Equal("Wait for chat to open: use 0 to 1000 ms.", problem.Message);
    }

    [Theory]
    [InlineData(TypingSettings.LowestMs - 1)]
    [InlineData(TypingSettings.HighestMs + 1)]
    public void The_batch_pause_rejects_values_outside_its_limits(int ms)
    {
        var problem = Assert.Single(TypingSettings.Default.WithBatchPause(ms).Problems);

        Assert.Equal(TypingSettings.BatchPauseField, problem.Field);
        Assert.Equal("Pause in long messages: use 0 to 1000 ms.", problem.Message);
    }

    [Fact]
    public void Every_problem_is_reported_at_once()
    {
        var problems = TypingSettings.Create(-1, 1001, pressesOnly: true).Problems;

        Assert.Equal([TypingSettings.ChatOpenWaitField, TypingSettings.BatchPauseField], problems.Select(p => p.Field));
    }

    [Fact]
    public void Changing_one_setting_leaves_the_others_alone()
    {
        var slower = TypingSettings.Default.WithChatOpenWait(40).Value;
        var plain = TypingSettings.Default.WithPressesOnly(false);

        Assert.Equal((40, 10, true), (slower.ChatOpenWaitMs, slower.BatchPauseMs, slower.PressesOnly));
        Assert.Equal((25, 10, false), (plain.ChatOpenWaitMs, plain.BatchPauseMs, plain.PressesOnly));
    }

    [Fact]
    public void Settings_with_the_same_values_are_equal()
    {
        var same = TypingSettings.Create(25, 10, pressesOnly: true).Value;
        var different = TypingSettings.Create(25, 11, pressesOnly: true).Value;

        Assert.Equal(TypingSettings.Default, same);
        Assert.Equal(TypingSettings.Default.GetHashCode(), same.GetHashCode());
        Assert.NotEqual(TypingSettings.Default, different);
    }
}
