using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using RocketLeagueQuickChat.Domain.Settings;
using RocketLeagueQuickChat.UI.Shell;
using RocketLeagueQuickChat.UI.Tests.Support;
using Wpf.Ui.Appearance;

namespace RocketLeagueQuickChat.UI.Tests.Shell;

[Collection(WpfApp.Collection)]
public sealed class AppThemeTests
{
    private const string Caution = "SystemFillColorCautionBrush";
    private const string Attention = "SystemFillColorAttentionBrush";

    private static readonly string[] Levels = ["SystemFillColorSuccessBrush", Caution, "SystemFillColorCriticalBrush"];
    private static readonly string[] Accents = [Attention, "AccentTextFillColorPrimaryBrush"];

    [Fact]
    public void In_a_contrast_theme_everything_that_means_something_has_the_color_of_text()
    {
        var resources = new ResourceDictionary();

        AppTheme.UseReadableBrushes(resources, isHighContrast: true);

        Assert.All(Levels.Concat(Accents), key => Assert.Same(SystemColors.WindowTextBrush, resources[key]));
    }

    /// <summary>
    /// WPF-UI puts its own attention color into the same place, and that one has to stay. The color of text is another object
    /// each time Windows changes its colors, so nothing may depend on finding the same one again.
    /// </summary>
    [Fact]
    public void After_a_contrast_theme_the_usual_colors_come_back()
    {
        var resources = new ResourceDictionary();
        AppTheme.UseReadableBrushes(resources, isHighContrast: true);
        foreach (var key in Levels.Concat(Accents))
        {
            resources[key] = Brushes.Teal;
        }

        AppTheme.UseReadableBrushes(resources, isHighContrast: false);

        Assert.All(Levels, key => Assert.False(resources.Contains(key)));
        Assert.All(Accents, key => Assert.Same(Brushes.Teal, resources[key]));
    }

    /// <summary>WPF-UI applies a theme by itself when Windows changes a color.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task The_colors_are_right_whoever_applies_a_theme(bool isContrastTheme) => WpfApp.RunAsync(async () =>
    {
        var resources = System.Windows.Application.Current.Resources;
        using (new AppTheme(() => isContrastTheme))
        {
            resources[Caution] = Brushes.Teal;

            ApplicationThemeManager.Apply(ApplicationTheme.Dark);
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);

            Assert.Equal(isContrastTheme, ReferenceEquals(SystemColors.WindowTextBrush, resources[Attention]));
            Assert.Equal(isContrastTheme, ReferenceEquals(SystemColors.WindowTextBrush, resources[Caution]));
            Assert.NotSame(Brushes.Teal, resources[Caution]);
        }

        WpfApp.Use(ApplicationTheme.Light);
    });

    [Theory]
    [InlineData(Theme.Light, ApplicationTheme.Light)]
    [InlineData(Theme.Dark, ApplicationTheme.Dark)]
    public Task The_players_choice_is_used(Theme choice, ApplicationTheme expected) => WpfApp.RunAsync(() =>
    {
        WpfApp.Use(choice == Theme.Light ? ApplicationTheme.Dark : ApplicationTheme.Light);
        using var theme = new AppTheme(() => false);

        theme.Use(choice);

        Assert.Equal(expected, ApplicationThemeManager.GetAppTheme());
        return Task.CompletedTask;
    });
}
