using Microsoft.Extensions.Logging.Abstractions;
using RocketLeagueQuickChat.Presentation.Tests.TestSupport;
using RocketLeagueQuickChat.UI.Shell;
using RocketLeagueQuickChat.UI.Tests.Support;

namespace RocketLeagueQuickChat.UI.Tests.Shell;

/// <summary>When Windows is asked for the icon. Nothing here really asks, so the taskbar of whoever runs it stays as it is.</summary>
[Collection(WpfApp.Collection)]
public sealed class TrayIconTests
{
    [Fact]
    public Task An_icon_that_Windows_refuses_is_asked_for_again() => WpfApp.RunAsync(async () =>
    {
        var asked = 0;
        await UsingAsync(_ => Ask(ref asked, refusals: 2), async (_, _) =>
        {
            await UntilAsync(() => asked >= 3);

            Assert.Equal(3, asked);
        });
    });

    [Fact]
    public Task It_gives_up_until_there_is_a_new_taskbar() => WpfApp.RunAsync(async () =>
    {
        var asked = 0;
        await UsingAsync(_ => Ask(ref asked, refusals: int.MaxValue), async (tray, _) =>
        {
            await UntilAsync(() => asked >= 20);
            Assert.Equal(20, asked);

            tray.OnTaskbarCreated();
            await UntilAsync(() => asked >= 40);
            Assert.Equal(40, asked);
        });
    });

    [Fact]
    public Task Nothing_is_asked_for_once_the_app_has_ended() => WpfApp.RunAsync(async () =>
    {
        var asked = 0;
        await UsingAsync(_ => Ask(ref asked, refusals: int.MaxValue), async (tray, _) =>
        {
            tray.Dispose();
            var before = asked;

            tray.OnTaskbarCreated();
            await UntilAsync(() => true);

            Assert.Equal(before, asked);
        });
    });

    /// <summary>Windows also announces one when the main screen has another scale.</summary>
    [Fact]
    public Task A_new_taskbar_gets_a_new_image() => WpfApp.RunAsync(async () =>
    {
        List<nint> images = [];
        await UsingAsync(icon => images.Add(icon.Icon!.Handle), (tray, _) =>
        {
            tray.OnTaskbarCreated();

            Assert.Equal(2, images.Distinct().Count());
            return Task.CompletedTask;
        });
    });

    private static void Ask(ref int asked, int refusals)
    {
        asked++;
        if (asked <= refusals)
        {
            throw new InvalidOperationException("Explorer is busy.");
        }
    }

    private static async Task UsingAsync(Action<H.NotifyIcon.TaskbarIcon> create, Func<TrayIcon, Harness, Task> test)
    {
        using var app = await Harness.StartAsync();
        using var theme = new AppTheme(() => false);
        using var tray = new TrayIcon(theme, new QueuedDispatcher(), NullLogger<TrayIcon>.Instance, create, TimeSpan.FromMilliseconds(1));
        tray.Show(app.Shell);
        await test(tray, app);
    }

    /// <summary>And then a little longer, for what shouldn't happen.</summary>
    private static async Task UntilAsync(Func<bool> condition)
    {
        for (var patience = 500; patience > 0 && !condition(); patience--)
        {
            await Task.Delay(20);
        }

        await Task.Delay(150);
    }
}
