using System.Reflection;
using System.Windows;
using System.Windows.Media.Imaging;
using RocketLeagueQuickChat.Presentation.Tests.TestSupport;
using RocketLeagueQuickChat.UI.Shell;
using RocketLeagueQuickChat.UI.Tests.Support;

namespace RocketLeagueQuickChat.UI.Tests.Shell;

[Collection(WpfApp.Collection)]
public sealed class AppIconTests
{
    /// <summary>An image of exactly the size Windows shows, so nothing is stretched.</summary>
    [Theory]
    [InlineData(1.0, 16)]
    [InlineData(1.25, 20)]
    [InlineData(1.5, 24)]
    [InlineData(2.0, 32)]
    [InlineData(2.5, 40)]
    [InlineData(3.0, 48)]
    public Task Each_usual_display_scale_has_its_own_image(double scale, int pixels) => WpfApp.RunAsync(() =>
    {
        var dpi = new DpiScale(scale, scale);

        using var tray = AppIcon.ForTray(dpi);

        Assert.Equal(pixels, tray.Width);
        Assert.Equal(pixels, Assert.IsType<BitmapFrame>(AppIcon.ForTitleBar(dpi), exactMatch: false).PixelWidth);
        return Task.CompletedTask;
    });

    /// <summary>Making an image smaller looks better than making one bigger.</summary>
    [Fact]
    public Task Between_two_sizes_the_title_bar_takes_the_bigger_one() => WpfApp.RunAsync(() =>
    {
        Assert.Equal(32, ((BitmapFrame)AppIcon.ForTitleBar(new DpiScale(1.75, 1.75))).PixelWidth);
        Assert.Equal(256, ((BitmapFrame)AppIcon.ForTitleBar(new DpiScale(20, 20))).PixelWidth);
        return Task.CompletedTask;
    });

    [Fact]
    public Task The_title_bar_follows_the_window_to_another_screen() => WpfApp.RunAsync(async () =>
    {
        using var app = await Harness.StartAsync();
        var window = (MainWindow)Window.GetWindow(await Layout.ShowAsync(app));
        Assert.NotNull(window.TitleIcon.Source);

        // What WPF calls when the window arrives there. It calls nothing for a window that isn't on screen.
        _ = typeof(Window)
            .GetMethod("OnDpiChanged", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(window, [new DpiScale(1, 1), new DpiScale(1.5, 1.5)]);

        Assert.Equal(24, ((BitmapFrame)window.TitleIcon.Source).PixelWidth);
    });
}
