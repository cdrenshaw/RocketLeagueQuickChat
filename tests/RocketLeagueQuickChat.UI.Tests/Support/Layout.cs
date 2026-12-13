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
    public static async Task<FrameworkElement> ShowAsync(Harness app, bool opensFolds = true)
    {
        // The app knows every window that was ever made until it's closed, and gives each of them every new theme.
        foreach (var old in System.Windows.Application.Current.Windows.OfType<Window>().ToList())
        {
            old.Close();
        }

        var window = new MainWindow(app.Shell, new DataFolder(new AppPaths(@"C:\RLQC"), IsOverridden: false));
        var content = (FrameworkElement)window.Content;
        await RunAsync(content);

        // What's folded away is part of the window too.
        var folded = Shown(content).OfType<Expander>().ToList();
        if (opensFolds && folded.Count > 0)
        {
            folded.ForEach(expander => expander.IsExpanded = true);
            await RunAsync(content);
        }

        return content;
    }

    public static Task RunAsync(FrameworkElement element) => RunAsync(element, new Size(960, 600));

    /// <summary>Twice, because some bindings only find their value once the rest is in place.</summary>
    public static async Task RunAsync(FrameworkElement element, Size size)
    {
        for (var pass = 0; pass < 2; pass++)
        {
            element.Measure(size);
            element.Arrange(new Rect(size));
            element.UpdateLayout();
            await Dispatcher.Yield(DispatcherPriority.Background);
        }
    }

    /// <summary>What happens after something is stored comes back to this thread a moment later.</summary>
    public static async Task UntilAsync(Func<bool> condition)
    {
        for (var patience = 500; patience > 0 && !condition(); patience--)
        {
            await Task.Delay(10);
        }

        Assert.True(condition());
    }

    /// <summary>Everything in it that isn't hidden, in the order it's written.</summary>
    public static IEnumerable<UIElement> Shown(DependencyObject parent) =>
        Enumerable.Range(0, VisualTreeHelper.GetChildrenCount(parent))
            .Select(i => VisualTreeHelper.GetChild(parent, i))
            .OfType<UIElement>()
            .Where(child => child.Visibility == Visibility.Visible)
            .SelectMany(child => Shown(child).Prepend(child));

    /// <summary>Where it can be seen: the part of it that isn't scrolled out of view.</summary>
    public static Rect Place(FrameworkElement element, FrameworkElement content)
    {
        var place = element.TransformToAncestor(content).TransformBounds(new Rect(element.RenderSize));
        for (DependencyObject? above = VisualTreeHelper.GetParent(element); above is not null; above = VisualTreeHelper.GetParent(above))
        {
            if (above is ScrollContentPresenter view)
            {
                place.Intersect(view.TransformToAncestor(content).TransformBounds(new Rect(view.RenderSize)));
            }
        }

        return place;
    }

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
