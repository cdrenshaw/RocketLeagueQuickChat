using RocketLeagueQuickChat.Presentation.Common;

namespace RocketLeagueQuickChat.Presentation.Tests.Common;

public sealed class SwitchViewModelTests
{
    private readonly List<bool> asked = [];
    private readonly Queue<TaskCompletionSource> gates = new();
    private bool stored;
    private bool fails;

    [Fact]
    public void Showing_the_stored_value_stores_nothing()
    {
        var toggle = Create();

        toggle.Show(true);

        Assert.True(toggle.IsOn);
        Assert.Empty(asked);
    }

    [Fact]
    public async Task The_players_choice_shows_at_once_and_is_stored()
    {
        var toggle = Create();
        var gate = Hold();

        toggle.IsOn = true;

        Assert.True(toggle.IsOn);
        gate.SetResult();
        await toggle.LastChange;
        Assert.True(toggle.IsOn);
        Assert.True(stored);
    }

    [Fact]
    public async Task A_change_that_fails_puts_the_switch_back()
    {
        var toggle = Create();
        fails = true;
        List<bool> seen = [];
        toggle.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(SwitchViewModel.IsOn))
            {
                seen.Add(toggle.IsOn);
            }
        };

        toggle.IsOn = true;
        await toggle.LastChange;

        Assert.False(toggle.IsOn);
        Assert.Equal([true, false], seen);
    }

    [Fact]
    public async Task A_refresh_during_a_change_does_not_flick_the_switch_back()
    {
        var toggle = Create();
        var gate = Hold();

        toggle.IsOn = true;
        toggle.Show(false);
        Assert.True(toggle.IsOn);

        gate.SetResult();
        await toggle.LastChange;
        Assert.True(toggle.IsOn);
    }

    [Fact]
    public async Task Quick_flicks_are_stored_in_order_and_the_last_one_stays()
    {
        var toggle = Create();
        var first = Hold();
        var second = Hold();

        toggle.IsOn = true;
        toggle.IsOn = false;
        Assert.Equal([true], asked);

        first.SetResult();
        second.SetResult();
        await toggle.LastChange;
        Assert.Equal([true, false], asked);
        Assert.False(toggle.IsOn);
        Assert.False(stored);
    }

    private TaskCompletionSource Hold()
    {
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        gates.Enqueue(gate);
        return gate;
    }

    private SwitchViewModel Create()
    {
        SwitchViewModel? toggle = null;
        toggle = new SwitchViewModel(async isOn =>
        {
            asked.Add(isOn);
            if (gates.TryDequeue(out var gate))
            {
                await gate.Task;
            }

            if (!fails)
            {
                stored = isOn;
            }

            toggle!.Show(stored);
        });
        return toggle;
    }
}
