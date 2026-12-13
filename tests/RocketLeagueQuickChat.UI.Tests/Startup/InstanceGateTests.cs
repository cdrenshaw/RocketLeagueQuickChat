using Microsoft.Extensions.Time.Testing;
using RocketLeagueQuickChat.Infrastructure;
using RocketLeagueQuickChat.UI.Startup;

namespace RocketLeagueQuickChat.UI.Tests.Startup;

public class InstanceGateTests
{
    private static readonly StartOptions Window = new(StartInTray: false, IsAfterUpdate: false);
    private static readonly StartOptions Tray = new(StartInTray: true, IsAfterUpdate: false);
    private static readonly DataFolder Profile = new(new AppPaths(@"C:\profile"), IsOverridden: false);
    private static readonly DataFolder Elsewhere = new(new AppPaths(@"C:\elsewhere"), IsOverridden: true);

    private readonly FakeTimeProvider time = new();
    private int signals;
    private int attempts;

    /// <summary>The attempt at which the first copy is gone.</summary>
    private int freeAt = int.MaxValue;

    /// <summary>The signal the first copy answers.</summary>
    private int answersAt = int.MaxValue;

    [Fact]
    public void The_first_copy_runs_and_bothers_nobody()
    {
        freeAt = 1;

        var entry = Enter(Window, Profile);

        Assert.NotNull(entry.Guard);
        Assert.Null(entry.Message);
        Assert.Equal(0, signals);
    }

    [Fact]
    public void A_second_start_shows_the_first_copys_window_and_ends()
    {
        answersAt = 1;

        Assert.Equal(new InstanceGate.Entry(null, 0, null), Enter(Window, Profile));
    }

    [Fact]
    public void A_second_start_takes_over_from_a_copy_that_is_closing()
    {
        freeAt = 5;

        var entry = Enter(Window, Profile);

        Assert.NotNull(entry.Guard);
        Assert.Null(entry.Message);
        Assert.Equal(4, signals);
    }

    [Fact]
    public void A_copy_that_is_still_starting_gets_another_chance_to_answer()
    {
        answersAt = 3;

        Assert.Equal(new InstanceGate.Entry(null, 0, null), Enter(Window, Profile));
    }

    [Fact]
    public void A_copy_that_never_answers_is_reported_after_ten_seconds()
    {
        var started = time.GetUtcNow();

        var entry = Enter(Window, Profile);

        Assert.Equal(new InstanceGate.Entry(null, 1, InstanceGate.NotAnsweringMessage), entry);
        Assert.Equal(InstanceGate.Patience, time.GetUtcNow() - started);
    }

    [Fact]
    public void A_start_for_the_tray_ends_quietly_when_the_app_already_runs()
    {
        Assert.Equal(new InstanceGate.Entry(null, 0, null), Enter(Tray, Profile));
        Assert.Equal(new InstanceGate.Entry(null, 0, null), Enter(Tray, Elsewhere));
        Assert.Equal(0, signals);
    }

    [Fact]
    public void A_start_with_other_data_never_shows_the_first_copys_window()
    {
        answersAt = 1;

        var entry = Enter(Window, Elsewhere);

        Assert.Null(entry.Guard);
        Assert.Equal(1, entry.ExitCode);
        Assert.Contains(@"C:\elsewhere", entry.Message, StringComparison.Ordinal);
        Assert.Equal(0, signals);
    }

    private InstanceGate.Entry Enter(StartOptions options, DataFolder data) =>
        new InstanceGate(TryAcquire, Signal, time, time.Advance).Enter(options, data);

    private FakeGuard? TryAcquire() => ++attempts >= freeAt ? new FakeGuard() : null;

    private bool Signal() => ++signals >= answersAt;

    private sealed class FakeGuard : IDisposable
    {
        public void Dispose()
        {
        }
    }
}
