using System.Windows;
using System.Windows.Media;
using RocketLeagueQuickChat.UI.Shell;

namespace RocketLeagueQuickChat.UI.Tests.Shell;

public sealed class AppThemeTests
{
    private const string Caution = "SystemFillColorCautionBrush";
    private const string Attention = "SystemFillColorAttentionBrush";

    [Fact]
    public void In_a_contrast_theme_everything_that_means_something_has_the_color_of_text()
    {
        var resources = new ResourceDictionary();

        AppTheme.UseReadableBrushes(resources, isHighContrast: true);

        Assert.Same(SystemColors.WindowTextBrush, resources[Caution]);
        Assert.Same(SystemColors.WindowTextBrush, resources[Attention]);
    }

    /// <summary>WPF-UI puts its own attention color into the same place, and that one has to stay.</summary>
    [Fact]
    public void After_a_contrast_theme_the_usual_colors_come_back()
    {
        var resources = new ResourceDictionary();
        AppTheme.UseReadableBrushes(resources, isHighContrast: true);
        resources[Attention] = Brushes.Teal;

        AppTheme.UseReadableBrushes(resources, isHighContrast: false);

        Assert.False(resources.Contains(Caution));
        Assert.Same(Brushes.Teal, resources[Attention]);
    }
}
