using RocketLeagueQuickChat.Presentation.Shell;
using RocketLeagueQuickChat.UI.Startup;
using Wpf.Ui.Controls;

namespace RocketLeagueQuickChat.UI;

/// <summary>The app's one window.</summary>
internal partial class MainWindow : FluentWindow
{
    public MainWindow(ShellViewModel viewModel, DataFolder data)
    {
        ViewModel = viewModel;
        DataContext = viewModel;
        InitializeComponent();
        if (data.IsOverridden)
        {
            Title = $"{Program.AppName} ({data.Paths.DataFolder})";
        }
    }

    public ShellViewModel ViewModel { get; }

    public ContentDialogHost Dialogs => DialogHost;

    /// <summary>The player is back. What they did meanwhile may matter here: close an app that held a key, say.</summary>
    protected override void OnActivated(EventArgs e)
    {
        base.OnActivated(e);
        _ = ViewModel.RefreshAsync();
    }
}
