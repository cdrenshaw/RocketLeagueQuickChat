using System.Drawing;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using H.NotifyIcon;
using Microsoft.Extensions.Logging.Abstractions;
using RocketLeagueQuickChat.Application.Input;
using RocketLeagueQuickChat.Application.Tests.TestSupport;
using RocketLeagueQuickChat.Presentation.Shell;
using RocketLeagueQuickChat.Presentation.Tests.TestSupport;
using RocketLeagueQuickChat.UI.Shell;
using RocketLeagueQuickChat.UI.Tests.Support;
using Wpf.Ui.Appearance;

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
        await UsingAsync(icon => images.Add(icon.TrayIcon.Icon), (tray, _) =>
        {
            tray.OnTaskbarCreated();

            Assert.Equal(2, images.Distinct().Count());
            return Task.CompletedTask;
        });
    });

    [Theory]
    [InlineData(StatusLevel.Active, TrayLook.Usual)]
    [InlineData(StatusLevel.Idle, TrayLook.Usual)]
    [InlineData(StatusLevel.Paused, TrayLook.Gray)]
    [InlineData(StatusLevel.Attention, TrayLook.Dot)]
    [InlineData(StatusLevel.Caution, TrayLook.Dot)]
    [InlineData(StatusLevel.Problem, TrayLook.Dot)]
    public void Each_state_has_its_look(StatusLevel level, object look) => Assert.Equal(look, TrayLooks.For(level));

    [Fact]
    public Task The_image_changes_only_with_the_look() => WpfApp.RunAsync(async () =>
    {
        List<nint> images = [];
        await UsingAsync(_ => { }, Change, (tray, app) =>
        {
            _ = Assert.Single(images);

            Report(app, ArmingVerdict.GameNotInFront);
            Assert.Equal(StatusLevel.Idle, app.Status.TrayLevel);
            var count = images.Count;

            Report(app, ArmingVerdict.Armed);
            Assert.Equal(StatusLevel.Active, app.Status.TrayLevel);
            Assert.Equal(count, images.Count);

            Report(app, ArmingVerdict.SwitchedOff);
            Assert.Equal(count + 1, images.Count);

            Report(app, ArmingVerdict.ListeningEverywhere);
            Assert.Equal(count + 2, images.Count);
            return Task.CompletedTask;
        });

        bool Change(TaskbarIcon icon, nint image, string text)
        {
            if (images.Count == 0 || images[^1] != image)
            {
                images.Add(image);
            }

            return true;
        }
    });

    /// <summary>
    /// The image and the text together, so they never say different things for long. A new taskbar that comes before Explorer has
    /// taken them gets them too.
    /// </summary>
    [Fact]
    public Task A_change_that_Windows_refuses_is_sent_again() => WpfApp.RunAsync(async () =>
    {
        List<(nint Image, string Text)> sent = [];
        var refusals = 0;
        TaskbarIcon? created = null;
        await UsingAsync(icon => created = icon, Change, async (tray, app) =>
        {
            Report(app, ArmingVerdict.GameNotInFront);
            sent.Clear();
            refusals = 5;

            Report(app, ArmingVerdict.SwitchedOff);
            Assert.Equal(2, sent.Count);
            var last = sent[^1];
            Assert.Equal("RL Quick Chat: Paused", last.Text);
            Assert.Equal(last, (created!.TrayIcon.Icon, created.TrayIcon.ToolTip));

            await UntilAsync(() => sent.Count >= 6);
            Assert.Equal(6, sent.Count);
            Assert.Equal(last, Assert.Single(sent.Skip(1).Distinct()));
        });

        bool Change(TaskbarIcon icon, nint image, string text)
        {
            sent.Add((image, text));
            return refusals-- <= 0;
        }
    });

    [Fact]
    public Task After_many_refusals_a_change_waits_for_the_next_one() => WpfApp.RunAsync(async () =>
    {
        var sent = 0;
        await UsingAsync(
            _ => { },
            (_, _, _) =>
            {
                sent++;
                return false;
            },
            async (_, app) =>
            {
                await UntilAsync(() => sent >= 20);
                Assert.Equal(20, sent);

                // A first try for the text and one for the image, which both start counting anew.
                Report(app, ArmingVerdict.SwitchedOff);
                await UntilAsync(() => sent >= 41);
                Assert.Equal(41, sent);
            });
    });

    /// <summary>Each is a handle that Windows has only so many of.</summary>
    [Fact]
    public Task An_image_is_freed_once_it_isnt_shown_any_more() => WpfApp.RunAsync(() => UsingAsync(_ => { }, (tray, app) =>
    {
        var field = typeof(TrayIcon).GetField("image", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var first = (Icon)field.GetValue(tray)!;
        Assert.NotEqual(0, first.Handle);

        Report(app, ArmingVerdict.SwitchedOff);
        _ = Assert.Throws<ObjectDisposedException>(() => first.Handle);
        var second = (Icon)field.GetValue(tray)!;
        Assert.NotEqual(0, second.Handle);

        tray.Dispose();
        _ = Assert.Throws<ObjectDisposedException>(() => second.Handle);
        return Task.CompletedTask;
    }));

    /// <summary>The player may have turned quick chats off last time. Nothing changes after the start, so the first image says it.</summary>
    [Fact]
    public Task The_icon_starts_with_the_look_and_the_text_of_the_state() => WpfApp.RunAsync(async () =>
    {
        using var app = await Harness.StartAsync(TestChats.Chat("GG", TestChats.F13));
        Report(app, ArmingVerdict.SwitchedOff);
        TaskbarIcon? created = null;
        using var theme = new AppTheme(() => false);
        using var tray = new TrayIcon(theme, new QueuedDispatcher(), NullLogger<TrayIcon>.Instance, icon => created = icon, Change, TimeSpan.FromMinutes(1));

        tray.Show(app.Shell);

        using var first = Icon.FromHandle(created!.TrayIcon.Icon);
        using var image = first.ToBitmap();
        Assert.All(
            Enumerable.Range(0, image.Width * image.Height).Select(i => image.GetPixel(i % image.Width, i / image.Width)),
            p => Assert.True(p.R == p.G && p.G == p.B, p.ToString()));
        Assert.Equal("RL Quick Chat: Paused", created.TrayIcon.ToolTip);

        Report(app, ArmingVerdict.Armed);
        Assert.Equal(app.Status.TrayText, created.TrayIcon.ToolTip);
        Assert.NotEqual("RL Quick Chat: Paused", created.TrayIcon.ToolTip);
    });

    /// <summary>Until there is a window, nothing else hears about another Windows theme.</summary>
    [Fact]
    public Task The_menu_has_the_colors_Windows_uses_now() => WpfApp.RunAsync(async () =>
    {
        TaskbarIcon? created = null;
        await UsingAsync(icon => created = icon, (_, _) =>
        {
            WpfApp.Use(ApplicationTheme.HighContrast);

            created!.RaiseEvent(new RoutedEventArgs(TaskbarIcon.PreviewTrayContextMenuOpenEvent));

            Assert.NotEqual(ApplicationTheme.HighContrast, ApplicationThemeManager.GetAppTheme());
            Assert.Equal(6, created.ContextMenu.Items.Count);
            return Task.CompletedTask;
        });
    });

    [Fact]
    public Task The_menu_shows_the_state_and_has_the_master_switch() => WpfApp.RunAsync(async () =>
    {
        using var app = await Harness.StartAsync(TestChats.Chat("GG", TestChats.F13));
        Report(app, ArmingVerdict.GameNotInFront);
        var menu = TrayIcon.BuildMenu(app.Shell);
        await Layout.RunAsync(menu);
        var items = menu.Items.OfType<MenuItem>().ToList();

        Assert.Equal(["Ready: switch to Rocket League", "_Quick chats on", "_Open", "E_xit"], items.Select(i => i.Header));
        Assert.Equal([false, true, true, true], items.Select(i => i.IsEnabled));
        Assert.Same(app.Shell.OpenCommand, items[2].Command);
        Assert.Same(app.Shell.ExitCommand, items[3].Command);

        // It stays right while the menu is open.
        Report(app, ArmingVerdict.Armed);
        Assert.Equal("Armed: Rocket League is in front", items[0].Header);

        var master = items[1];
        Assert.True(master is { IsCheckable: true, IsChecked: true });
        master.IsChecked = false;
        Assert.False(app.Status.Enabled.IsOn);
    });

    [Fact]
    public Task The_menu_leads_to_a_new_version_once_there_is_one() => WpfApp.RunAsync(async () =>
    {
        using var app = await Harness.StartAsync(updates => updates.ReadyVersion = "2.0.0");

        var items = TrayIcon.BuildMenu(app.Shell).Items.OfType<MenuItem>().ToList();

        Assert.Equal(["_Quick chats on", "_Open", "_Restart to update", "E_xit"], items.Skip(1).Select(i => i.Header));
        Assert.Same(app.Page.Updates.RestartCommand, items[3].Command);
    });

    private static void Report(Harness app, ArmingVerdict verdict)
    {
        app.Hotkeys.RaiseStatus(new HotkeyStatus(verdict, 1, []));
        app.Ui.Run();
    }

    private static void Ask(ref int asked, int refusals)
    {
        asked++;
        if (asked <= refusals)
        {
            throw new InvalidOperationException("Explorer is busy.");
        }
    }

    private static Task UsingAsync(Action<TaskbarIcon> create, Func<TrayIcon, Harness, Task> test) =>
        UsingAsync(create, Change, test);

    private static async Task UsingAsync(Action<TaskbarIcon> create, Func<TaskbarIcon, nint, string, bool> change, Func<TrayIcon, Harness, Task> test)
    {
        using var app = await Harness.StartAsync(TestChats.Chat("GG", TestChats.F13));
        using var theme = new AppTheme(() => false);
        using var tray = new TrayIcon(theme, new QueuedDispatcher(), NullLogger<TrayIcon>.Instance, create, change, TimeSpan.FromMilliseconds(1));
        tray.Show(app.Shell);
        await test(tray, app);
    }

    /// <summary>An icon that was never created only remembers them.</summary>
    private static bool Change(TaskbarIcon icon, nint image, string text)
    {
        icon.TrayIcon.UpdateToolTip(text);
        return icon.TrayIcon.UpdateIcon(image);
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
