using System.Windows.Threading;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using RocketLeagueQuickChat.Infrastructure;
using RocketLeagueQuickChat.Infrastructure.Tests.Support;
using RocketLeagueQuickChat.Presentation.Shell;
using RocketLeagueQuickChat.UI.Startup;
using RocketLeagueQuickChat.UI.Tests.Support;

namespace RocketLeagueQuickChat.UI.Tests.Startup;

/// <summary>What the real host makes that needs the app's resources. It isn't started.</summary>
[Collection(WpfApp.Collection)]
public sealed class AppHostWindowTests : IDisposable
{
    private readonly TempFolder folder = new();

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        folder.Dispose();
    }

    /// <summary>The shell and the questions each ask for the window, and it has to be the same one.</summary>
    [Fact]
    public Task There_is_one_window_and_it_shows_the_one_shell() => WpfApp.RunAsync(() =>
    {
        using var host = AppHost.Build(new DataFolder(new AppPaths(folder.Path), IsOverridden: true), Dispatcher.CurrentDispatcher, @"C:\RLQC\RLQC.exe");
        var make = host.Services.GetRequiredService<Func<MainWindow>>();

        var window = make();

        Assert.Same(window, make());
        Assert.Same(host.Services.GetRequiredService<ShellViewModel>(), window.ViewModel);
        Assert.Contains(folder.Path, window.Title, StringComparison.Ordinal);
        return Task.CompletedTask;
    });

    /// <summary>The host logs a failed start with the exception's text, which may hold a message.</summary>
    [Fact]
    public Task The_host_itself_logs_nothing() => WpfApp.RunAsync(() =>
    {
        using var host = AppHost.Build(new DataFolder(new AppPaths(folder.Path), IsOverridden: true), Dispatcher.CurrentDispatcher, @"C:\RLQC\RLQC.exe");
        var loggers = host.Services.GetRequiredService<ILoggerFactory>();

        Assert.False(loggers.CreateLogger("Microsoft.Extensions.Hosting.Internal.Host").IsEnabled(LogLevel.Critical));
        Assert.True(loggers.CreateLogger("RocketLeagueQuickChat.UI").IsEnabled(LogLevel.Information));
        return Task.CompletedTask;
    });
}
