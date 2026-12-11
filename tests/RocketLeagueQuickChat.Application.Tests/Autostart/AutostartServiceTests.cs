using System.Security;
using RocketLeagueQuickChat.Application.Autostart;
using RocketLeagueQuickChat.Application.Tests.Fakes;

namespace RocketLeagueQuickChat.Application.Tests.Autostart;

public class AutostartServiceTests
{
    private readonly FakeAutostart autostart = new();
    private readonly ListLogger<AutostartService> logger = new();
    private readonly AutostartService service;

    public AutostartServiceTests() => service = new AutostartService(autostart, logger);

    public static TheoryData<string> Refusals => ["IO", "Unauthorized", "Security"];

    [Theory]
    [InlineData(AutostartState.Off)]
    [InlineData(AutostartState.On)]
    [InlineData(AutostartState.DisabledInTaskManager)]
    public void The_state_comes_from_the_port(AutostartState state)
    {
        autostart.State = state;

        Assert.Equal(state, service.GetState());
    }

    [Fact]
    public void A_state_Windows_will_not_read_reads_off()
    {
        autostart.State = AutostartState.On;
        autostart.Failure = new UnauthorizedAccessException("Access is denied.");

        Assert.Equal(AutostartState.Off, service.GetState());
        Assert.Equal([2304], logger.EventIds);
    }

    [Fact]
    public void Turning_on_returns_the_new_state()
    {
        var state = service.SetEnabled(true);

        Assert.Equal(AutostartState.On, state);
        Assert.Equal(AutostartState.On, autostart.State);
        Assert.Equal("Start with Windows set to True; now On", Assert.Single(logger.Entries).Message);
    }

    [Fact]
    public void Turning_off_disables()
    {
        autostart.State = AutostartState.On;

        var state = service.SetEnabled(false);

        Assert.Equal(AutostartState.Off, state);
        Assert.Equal(AutostartState.Off, autostart.State);
    }

    [Theory]
    [MemberData(nameof(Refusals))]
    public void A_registry_failure_becomes_a_message_the_player_can_act_on(string refusal)
    {
        Exception failure = refusal switch
        {
            "IO" => new IOException("The entry couldn't be written."),
            "Unauthorized" => new UnauthorizedAccessException("Access is denied."),
            "Security" => new SecurityException("Requested registry access is not allowed."),
            _ => throw new ArgumentOutOfRangeException(nameof(refusal), refusal, null),
        };
        autostart.Failure = failure;

        var exception = Assert.Throws<UserFacingException>(() => service.SetEnabled(true));

        Assert.Equal(AutostartService.ChangeFailedMessage, exception.Message);
        Assert.Same(failure, exception.InnerException);
        Assert.Equal([2302], logger.EventIds);
    }

    [Fact]
    public void An_unexpected_exception_is_not_wrapped()
    {
        var bug = new InvalidOperationException("A bug in the adapter.");
        autostart.Failure = bug;

        var exception = Assert.Throws<InvalidOperationException>(() => service.SetEnabled(false));

        Assert.Same(bug, exception);
        Assert.Empty(logger.Entries);
    }

    [Fact]
    public void Disabled_in_Task_Manager_is_reported_after_turning_on()
    {
        autostart.StaysDisabledInTaskManager = true;

        Assert.Equal(AutostartState.DisabledInTaskManager, service.SetEnabled(true));
    }

    [Fact]
    public void Startup_refresh_rewrites_a_present_entry()
    {
        autostart.State = AutostartState.On;

        service.RefreshAtStartup();

        Assert.Equal(1, autostart.RefreshCount);
        Assert.Empty(logger.Entries);
    }

    [Fact]
    public void A_startup_refresh_failure_is_only_logged()
    {
        var failure = new InvalidOperationException("Anything at all.");
        autostart.Failure = failure;

        service.RefreshAtStartup();

        var logged = Assert.Single(logger.Entries);
        Assert.Equal(2303, logged.EventId.Id);
        Assert.Same(failure, logged.Exception);
    }
}
