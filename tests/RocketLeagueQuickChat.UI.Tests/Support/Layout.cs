using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using RocketLeagueQuickChat.Infrastructure;
using RocketLeagueQuickChat.Presentation.Tests.TestSupport;
using RocketLeagueQuickChat.UI.Startup;

namespace RocketLeagueQuickChat.UI.Tests.Support;

/// <summary>Lays the real window out without ever showing it. On the UI thread.</summary>
internal static class Layout
{
    public static async Task<FrameworkElement> ShowAsync(Harness app)
    {
        var window = new MainWindow(app.Shell, new DataFolder(new AppPaths(@"C:\RLQC"), IsOverridden: false));
        var content = (FrameworkElement)window.Content;
        await RunAsync(content);
        return content;
    }

    /// <summary>Twice, because some bindings only find their value once the rest is in place.</summary>
    public static async Task RunAsync(FrameworkElement element)
    {
        for (var pass = 0; pass < 2; pass++)
        {
            element.Measure(new Size(960, 600));
            element.Arrange(new Rect(0, 0, 960, 600));
            element.UpdateLayout();
            await Dispatcher.Yield(DispatcherPriority.Background);
        }
    }

    /// <summary>Everything in it that isn't hidden, in the order it's written.</summary>
    public static IEnumerable<UIElement> Shown(DependencyObject parent) =>
        Enumerable.Range(0, VisualTreeHelper.GetChildrenCount(parent))
            .Select(i => VisualTreeHelper.GetChild(parent, i))
            .OfType<UIElement>()
            .Where(child => child.Visibility == Visibility.Visible)
            .SelectMany(child => Shown(child).Prepend(child));

    /// <summary>The name of everything in it that a screen reader can reach.</summary>
    public static IEnumerable<string> SpokenNames(FrameworkElement parent)
    {
        return Below(new FrameworkElementAutomationPeer(parent)).Select(peer => peer.GetName()).Where(name => name.Length > 0);

        static IEnumerable<AutomationPeer> Below(AutomationPeer peer) =>
            (peer.GetChildren() ?? []).SelectMany(child => Below(child).Prepend(child));
    }

    /// <summary>Every text in it that isn't hidden.</summary>
    public static IReadOnlyList<string> Texts(DependencyObject parent) =>
        [.. Shown(parent).OfType<TextBlock>().Select(t => t.Text).Where(t => t.Length > 0)];
}
