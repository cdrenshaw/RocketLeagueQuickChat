using System.Reflection;
using System.Windows;
using System.Windows.Media;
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

        using var tray = AppIcon.ForTray(dpi, TrayLook.Usual);

        Assert.Equal(pixels, tray.Width);
        Assert.Equal(pixels, Assert.IsType<BitmapFrame>(AppIcon.ForTitleBar(dpi), exactMatch: false).PixelWidth);
        return Task.CompletedTask;
    });

    /// <summary>Making an image smaller looks better than making one bigger.</summary>
    [Theory]
    [InlineData(1.75, 32)]
    [InlineData(2.25, 40)]
    [InlineData(5, 128)]
    public Task Between_two_sizes_the_bigger_one_is_taken(double scale, int pixels) => WpfApp.RunAsync(() =>
    {
        var dpi = new DpiScale(scale, scale);

        using var tray = AppIcon.ForTray(dpi, TrayLook.Usual);

        Assert.Equal(pixels, tray.Width);
        Assert.Equal(pixels, ((BitmapFrame)AppIcon.ForTitleBar(dpi)).PixelWidth);
        return Task.CompletedTask;
    });

    [Theory]
    [InlineData(1.0, 16)]
    [InlineData(1.25, 20)]
    [InlineData(1.75, 32)]
    [InlineData(5, 128)]
    public Task Every_look_has_the_same_size(double scale, int pixels) => WpfApp.RunAsync(() =>
    {
        foreach (var look in Enum.GetValues<TrayLook>())
        {
            using var tray = AppIcon.ForTray(new DpiScale(scale, scale), look);
            using var image = tray.ToBitmap();

            Assert.Equal((pixels, pixels), (tray.Width, tray.Height));
            Assert.Equal((pixels, pixels), (image.Width, image.Height));
        }

        return Task.CompletedTask;
    });

    /// <summary>At the smallest size, where it matters most: what the player sees is what tells them apart.</summary>
    [Fact]
    public Task The_looks_can_be_told_apart() => WpfApp.RunAsync(() =>
    {
        var usual = Pixels(TrayLook.Usual);
        var gray = Pixels(TrayLook.Gray);
        var dot = Pixels(TrayLook.Dot);

        Assert.Contains(usual, IsBlue);
        Assert.All(gray, p => Assert.True(p.R == p.G && p.G == p.B, p.ToString()));
        Assert.InRange(gray.Max(p => p.A), 150, 220);

        // The letters are still there, and the dot is as big as they are wide.
        Assert.Contains(dot, IsBlue);
        Assert.InRange(dot.Count(IsAmber), 25, 45);
        Assert.DoesNotContain(usual, p => p is { R: > 200, B: < 60, A: > 100 });

        // At the lower right, where it covers the least of them.
        var size = (int)Math.Sqrt(dot.Count);
        var places = Enumerable.Range(0, dot.Count).Where(i => IsAmber(dot[i])).Select(i => (X: i % size, Y: i / size));
        Assert.All(places, p => Assert.True(p.X >= size / 2 && p.Y >= size / 2, p.ToString()));
        return Task.CompletedTask;

        static bool IsBlue(System.Drawing.Color p) => p is { R: < 80, G: > 100, B: > 200, A: 255 };
        static bool IsAmber(System.Drawing.Color p) => p is { R: > 240, G: > 160 and < 200, B: < 30, A: 255 };
    });

    /// <summary>More than Windows offers, so only a title bar is asked: the tray's class can't read the biggest image.</summary>
    [Fact]
    public Task Beyond_the_biggest_image_that_one_is_taken() => WpfApp.RunAsync(() =>
    {
        Assert.Equal(256, ((BitmapFrame)AppIcon.ForTitleBar(new DpiScale(20, 20))).PixelWidth);
        return Task.CompletedTask;
    });

    /// <summary>Nobody changes it while the tests run, so it's still what it was when they started.</summary>
    [Fact]
    public Task The_main_screens_scale_can_be_asked_for() => WpfApp.RunAsync(() =>
    {
        Assert.Equal(VisualTreeHelper.GetDpi(new UIElement()).DpiScaleX, AppIcon.OfMainScreen().DpiScaleX);
        return Task.CompletedTask;
    });

    private static List<System.Drawing.Color> Pixels(TrayLook look)
    {
        using var tray = AppIcon.ForTray(new DpiScale(1, 1), look);
        using var image = tray.ToBitmap();
        return [.. Enumerable.Range(0, image.Width * image.Height).Select(i => image.GetPixel(i % image.Width, i / image.Width))];
    }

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
