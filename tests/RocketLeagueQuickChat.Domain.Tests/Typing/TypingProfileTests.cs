using RocketLeagueQuickChat.Domain.Typing;

namespace RocketLeagueQuickChat.Domain.Tests.Typing;

public class TypingProfileTests
{
    public static TheoryData<TimingStep> EveryStep => [.. Enum.GetValues<TimingStep>()];

    [Theory]
    [InlineData(TimingStep.ChatOpen, 220, 320)]
    [InlineData(TimingStep.KeyHold, 70, 130)]
    [InlineData(TimingStep.BetweenKeys, 40, 80)]
    [InlineData(TimingStep.AfterSpace, 40, 120)]
    [InlineData(TimingStep.ShiftLead, 15, 40)]
    [InlineData(TimingStep.ShiftLag, 10, 30)]
    [InlineData(TimingStep.BeforeEnter, 80, 200)]
    public void Defaults_are_the_documented_ranges(TimingStep step, int min, int max)
    {
        var range = TypingProfile.Default[step];

        Assert.Equal((min, max), (range.MinMs, range.MaxMs));
    }

    [Theory]
    [InlineData(TimingStep.ChatOpen, 50, 1500)]
    [InlineData(TimingStep.KeyHold, 20, 300)]
    [InlineData(TimingStep.BetweenKeys, 0, 1000)]
    [InlineData(TimingStep.AfterSpace, 0, 1000)]
    [InlineData(TimingStep.ShiftLead, 0, 300)]
    [InlineData(TimingStep.ShiftLag, 0, 300)]
    [InlineData(TimingStep.BeforeEnter, 0, 2000)]
    public void Each_step_has_documented_limits(TimingStep step, int lowest, int highest) =>
        Assert.Equal((lowest, highest), TypingProfile.Limits(step));

    [Fact]
    public void The_named_properties_read_the_same_ranges_as_the_steps()
    {
        var profile = TypingProfile.Default;

        Assert.Equal(profile[TimingStep.ChatOpen], profile.ChatOpen);
        Assert.Equal(profile[TimingStep.KeyHold], profile.KeyHold);
        Assert.Equal(profile[TimingStep.BetweenKeys], profile.BetweenKeys);
        Assert.Equal(profile[TimingStep.AfterSpace], profile.AfterSpace);
        Assert.Equal(profile[TimingStep.ShiftLead], profile.ShiftLead);
        Assert.Equal(profile[TimingStep.ShiftLag], profile.ShiftLag);
        Assert.Equal(profile[TimingStep.BeforeEnter], profile.BeforeEnter);
    }

    [Theory]
    [MemberData(nameof(EveryStep))]
    public void A_step_accepts_its_full_span_and_a_single_value(TimingStep step)
    {
        var (lowest, highest) = TypingProfile.Limits(step);

        Assert.True(TypingProfile.Default.With(step, lowest, highest).IsValid);
        Assert.True(TypingProfile.Default.With(step, lowest, lowest).IsValid);
        Assert.True(TypingProfile.Default.With(step, highest, highest).IsValid);
    }

    [Theory]
    [MemberData(nameof(EveryStep))]
    public void A_step_rejects_values_outside_its_limits(TimingStep step)
    {
        var (lowest, highest) = TypingProfile.Limits(step);

        var below = Assert.Single(TypingProfile.Default.With(step, lowest - 1, highest).Problems);
        var above = Assert.Single(TypingProfile.Default.With(step, lowest, highest + 1).Problems);

        Assert.Equal(TypingProfile.FieldFor(step), below.Field);
        Assert.Equal(TypingProfile.FieldFor(step), above.Field);
        Assert.Equal($"{TypingProfile.Label(step)}: use {lowest} to {highest} ms.", below.Message);
    }

    [Theory]
    [MemberData(nameof(EveryStep))]
    public void A_step_rejects_a_minimum_above_its_maximum(TimingStep step)
    {
        var (lowest, highest) = TypingProfile.Limits(step);

        var problem = Assert.Single(TypingProfile.Default.With(step, highest, lowest).Problems);

        Assert.Equal($"{TypingProfile.Label(step)}: the minimum can't be more than the maximum.", problem.Message);
    }

    [Fact]
    public void Key_hold_time_and_time_between_presses_are_ranges_the_player_sets()
    {
        var profile = TypingProfile.Default.With(TimingStep.KeyHold, 50, 90).Value.With(TimingStep.BetweenKeys, 10, 200).Value;

        Assert.Equal((50, 90), (profile.KeyHold.MinMs, profile.KeyHold.MaxMs));
        Assert.Equal((10, 200), (profile.BetweenKeys.MinMs, profile.BetweenKeys.MaxMs));
    }

    [Fact]
    public void Changing_one_step_leaves_the_others_alone()
    {
        var changed = TypingProfile.Default.With(TimingStep.ShiftLag, 0, 0).Value;

        foreach (var step in TypingProfile.Steps.Where(s => s != TimingStep.ShiftLag))
        {
            Assert.Equal(TypingProfile.Default[step], changed[step]);
        }
    }

    [Fact]
    public void Every_problem_is_reported_at_once()
    {
        var ranges = TypingProfile.Steps.ToDictionary(s => s, s => (TypingProfile.Limits(s).HighestMs + 1, TypingProfile.Limits(s).HighestMs + 1));

        var problems = TypingProfile.Create(ranges).Problems;

        Assert.Equal(TypingProfile.Steps.Select(TypingProfile.FieldFor), problems.Select(p => p.Field));
    }

    [Fact]
    public void A_missing_step_is_a_programming_error() =>
        Assert.Throws<ArgumentException>(() => TypingProfile.Create(new Dictionary<TimingStep, (int, int)> { [TimingStep.KeyHold] = (70, 130) }));

    [Fact]
    public void Profiles_with_the_same_ranges_are_equal()
    {
        var same = TypingProfile.Default.With(TimingStep.KeyHold, 70, 130).Value;
        var different = TypingProfile.Default.With(TimingStep.KeyHold, 70, 131).Value;

        Assert.Equal(TypingProfile.Default, same);
        Assert.Equal(TypingProfile.Default.GetHashCode(), same.GetHashCode());
        Assert.NotEqual(TypingProfile.Default, different);
    }

    [Theory]
    [InlineData(-1, 10)]
    [InlineData(0, DelayRange.CeilingMs + 1)]
    [InlineData(20, 10)]
    public void A_delay_range_needs_a_minimum_no_more_than_its_maximum_within_a_minute(int min, int max) =>
        Assert.False(DelayRange.Create(min, max).IsValid);

    [Fact]
    public void A_delay_range_reads_as_milliseconds() => Assert.Equal("40–80 ms", DelayRange.Create(40, 80).Value.ToString());
}
