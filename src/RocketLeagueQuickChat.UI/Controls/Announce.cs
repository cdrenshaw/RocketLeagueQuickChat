using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Threading;

namespace RocketLeagueQuickChat.UI.Controls;

/// <summary>
/// Has a screen reader say a text when it changes, wherever the focus is. WPF knows about live regions but never reports a
/// change in one by itself. Several changes in a row are said once, because by then the element shows only the last.
/// </summary>
internal static class Announce
{
    /// <summary>What to say. Bind it to the same text the element shows.</summary>
    public static readonly DependencyProperty TextProperty = DependencyProperty.RegisterAttached(
        "Text", typeof(string), typeof(Announce), new PropertyMetadata("", OnTextChanged));

    private static readonly DependencyProperty IsWaitingProperty = DependencyProperty.RegisterAttached(
        "IsWaiting", typeof(bool), typeof(Announce), new PropertyMetadata(false));

    public static string? GetText(DependencyObject element) => (string?)element.GetValue(TextProperty);

    public static void SetText(DependencyObject element, string? value) => element.SetValue(TextProperty, value);

    private static void OnTextChanged(DependencyObject element, DependencyPropertyChangedEventArgs e)
    {
        AutomationProperties.SetLiveSetting(element, AutomationLiveSetting.Polite);
        if (e.NewValue is string { Length: > 0 } && !(bool)element.GetValue(IsWaitingProperty))
        {
            element.SetValue(IsWaitingProperty, true);

            // Later, when the element shows the text too.
            _ = element.Dispatcher.BeginInvoke(DispatcherPriority.Background, () => Say(element));
        }
    }

    private static void Say(DependencyObject element)
    {
        element.SetValue(IsWaitingProperty, false);
        if (element is UIElement { IsVisible: true } visible && AutomationPeer.ListenerExists(AutomationEvents.LiveRegionChanged))
        {
            UIElementAutomationPeer.CreatePeerForElement(visible)?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
        }
    }
}
