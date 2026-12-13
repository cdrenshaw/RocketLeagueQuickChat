using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using RocketLeagueQuickChat.Application.Configuration;
using RocketLeagueQuickChat.Application.Tests.Fakes;
using RocketLeagueQuickChat.Application.Updates;
using RocketLeagueQuickChat.Presentation.Tests.TestSupport;
using RocketLeagueQuickChat.UI.Shell;

namespace RocketLeagueQuickChat.UI.Tests.Shell;

/// <summary>When the window is wanted. Creating one fails here, so nothing ever appears on screen.</summary>
public sealed class AppShellTests : IDisposable
{
    private readonly IHost host = new HostApplicationBuilder(new HostApplicationBuilderSettings { DisableDefaults = true }).Build();
    private readonly AppTheme theme = new(() => false);
    private readonly FakeUpdateService updates = new() { ReadyVersion = "2.0.0" };
    private readonly List<string> ending = [];
    private readonly UpdateCoordinator coordinator;
    private readonly TrayIcon tray;
    private readonly AppShell shell;

    public AppShellTests()
    {
        tray = new TrayIcon(theme, new QueuedDispatcher(), NullLogger<TrayIcon>.Instance);
        Func<MainWindow> window = () => throw new WindowWantedException();
        coordinator = new UpdateCoordinator(
            updates, new ActiveConfiguration(), new FakeTypingStatus(), TimeProvider.System, NullLogger<UpdateCoordinator>.Instance);
        shell = new AppShell(window, new WpfDialogService(window), theme, tray, host, coordinator, NullLogger<AppShell>.Instance)
        {
            EndApp = () => ending.Add($"ended after {updates.Installs.Count} installs"),
        };
    }

    public void Dispose()
    {
        tray.Dispose();
        coordinator.Dispose();
        theme.Dispose();
        host.Dispose();
    }

    [Fact]
    public void Nothing_shows_before_startup_has_finished() => shell.ShowWindow();

    [Fact]
    public void A_start_in_the_tray_shows_no_window() => shell.Open(showWindow: false);

    [Fact]
    public void Any_other_start_shows_the_window() =>
        Assert.Throws<WindowWantedException>(() => shell.Open(showWindow: true));

    /// <summary>The player started the app a second time while the first was still starting in the tray.</summary>
    [Fact]
    public void A_window_asked_for_too_early_shows_when_startup_has_finished()
    {
        shell.ShowWindow();

        _ = Assert.Throws<WindowWantedException>(() => shell.Open(showWindow: false));
    }

    [Fact]
    public void From_the_tray_it_can_be_asked_for_at_any_time()
    {
        shell.Open(showWindow: false);

        _ = Assert.Throws<WindowWantedException>(shell.ShowWindow);
    }

    [Fact]
    public void Nothing_shows_once_the_app_is_ending()
    {
        shell.Open(showWindow: false);
        shell.PrepareToEnd();

        shell.ShowWindow();
    }

    [Fact]
    public async Task The_way_out_hands_the_update_to_the_updater_once_and_then_ends_the_app()
    {
        shell.Open(showWindow: false);
        coordinator.RequestRestartToUpdate();

        await Task.WhenAll(shell.ExitAsync(), shell.ExitAsync());

        Assert.Equal([UpdateRestart.WithWindow], updates.Installs);
        Assert.Equal(["ended after 1 installs"], ending);
        Assert.Null(shell.Problem);
    }

    [Fact]
    public async Task An_update_that_cant_be_started_still_ends_the_app_and_says_so()
    {
        shell.Open(showWindow: false);
        updates.InstallFailure = new IOException("Update.exe is gone.");
        coordinator.RequestRestartToUpdate();

        await shell.ExitAsync();

        Assert.Equal(["ended after 0 installs"], ending);
        Assert.Equal(UpdateCoordinator.InstallFailedMessage, shell.Problem);
    }

    private sealed class WindowWantedException : Exception;
}
