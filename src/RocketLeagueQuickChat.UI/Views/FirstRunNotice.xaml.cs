using System.Windows.Controls;

namespace RocketLeagueQuickChat.UI.Views;

/// <summary>What the first-run notice says and asks. Its buttons belong to the dialog around it.</summary>
internal sealed partial class FirstRunNotice : UserControl
{
    public FirstRunNotice() => InitializeComponent();

    /// <summary>The player wants to go on, and this is what's missing.</summary>
    public void FocusUnderstood() => Understood.Focus();
}
