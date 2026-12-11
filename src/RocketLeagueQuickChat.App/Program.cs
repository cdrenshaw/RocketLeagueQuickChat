namespace RocketLeagueQuickChat.App;

/// <summary>
/// The entry point. It is ours rather than WPF's generated one so that, later, the installer hooks can run before any
/// window exists.
/// </summary>
public static class Program
{
    [STAThread]
    public static int Main()
    {
        var app = new App();
        app.InitializeComponent();
        return app.Run(new MainWindow());
    }
}
