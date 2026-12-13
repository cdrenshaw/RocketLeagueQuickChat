using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using RocketLeagueQuickChat.Presentation.Tests.TestSupport;
using RocketLeagueQuickChat.UI.Shell;

namespace RocketLeagueQuickChat.UI.Tests.Shell;

/// <summary>When the window is wanted. Creating one fails here, so nothing ever appears on screen.</summary>
public sealed class AppShellTests : IDisposable
{
    private readonly IHost host = new HostApplicationBuilder(new HostApplicationBuilderSettings { DisableDefaults = true }).Build();
    private readonly AppTheme theme = new(() => false);
    private readonly TrayIcon tray;
    private readonly AppShell shell;

    public AppShellTests()
    {
        tray = new TrayIcon(theme, new QueuedDispatcher(), NullLogger<TrayIcon>.Instance);
        Func<MainWindow> window = () => throw new WindowWantedException();
        shell = new AppShell(window, new WpfDialogService(window), theme, tray, host, NullLogger<AppShell>.Instance);
    }

    public void Dispose()
    {
        tray.Dispose();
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

    private sealed class WindowWantedException : Exception;
}
