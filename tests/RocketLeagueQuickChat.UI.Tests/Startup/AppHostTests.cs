using System.Windows.Threading;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using RocketLeagueQuickChat.Application;
using RocketLeagueQuickChat.Application.Input;
using RocketLeagueQuickChat.Infrastructure;
using RocketLeagueQuickChat.Infrastructure.Tests.Support;
using RocketLeagueQuickChat.Infrastructure.Windows.Tests.Support;
using RocketLeagueQuickChat.Presentation.Shell;
using RocketLeagueQuickChat.UI.Shell;
using RocketLeagueQuickChat.UI.Startup;

namespace RocketLeagueQuickChat.UI.Tests.Startup;

/// <summary>The real host, on a temporary data folder.</summary>
[Collection(DesktopTests.Collection)]
public sealed class AppHostTests : IDisposable
{
    private readonly TempFolder folder = new();

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        folder.Dispose();
    }

    [Fact]
    public void Everything_the_app_needs_is_registered()
    {
        // Building validates every registration but the ones made by a factory, so those are resolved here. The window isn't:
        // it needs the app's resources.
        using var host = Build();

        Assert.NotNull(host.Services.GetRequiredService<ShellViewModel>());
        Assert.NotNull(host.Services.GetRequiredService<TrayIcon>());
        Assert.NotNull(host.Services.GetRequiredService<Func<MainWindow>>());
        Assert.Same(host.Services.GetRequiredService<AppShell>(), host.Services.GetRequiredService<IAppShell>());
        Assert.Same(host.Services.GetRequiredService<AppTheme>(), host.Services.GetRequiredService<IThemeSwitcher>());
        Assert.IsType<NoLifetime>(host.Services.GetRequiredService<IHostLifetime>());
        Assert.Same(
            host.Services.GetRequiredService<StartupSequence>(),
            Assert.Single(host.Services.GetServices<IHostedService>()));
    }

    /// <summary>What About shows and opens.</summary>
    [Fact]
    public void The_app_knows_its_version_and_where_its_files_are()
    {
        using var host = Build();

        var app = host.Services.GetRequiredService<AppInfo>();

        Assert.Matches(@"^\d+\.\d+\.\d+(-[\w.]+)?$", app.Version);
        Assert.Equal((folder.Path, true), (app.DataFolder, app.IsTrialRun));
        Assert.Equal(Path.Combine(folder.Path, AppPaths.LogsFolderName), app.LogsFolder);
        Assert.StartsWith("https://github.com/", app.RepositoryUrl, StringComparison.Ordinal);
        Assert.StartsWith("MIT License", File.ReadAllText(app.LicenseFile), StringComparison.Ordinal);
        Assert.StartsWith("THIRD-PARTY NOTICES", File.ReadAllText(app.NoticesFile), StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_data_folder_that_cant_be_used_is_reported_and_leaves_nothing_running()
    {
        // A file where the folder should be.
        Directory.CreateDirectory(Path.GetDirectoryName(folder.Path)!);
        await File.WriteAllTextAsync(folder.Path, "in the way", TestContext.Current.CancellationToken);
        try
        {
            using var host = Build();

            _ = await Assert.ThrowsAsync<UserFacingException>(() => host.StartAsync(TestContext.Current.CancellationToken));

            Assert.Equal(HotkeyStatus.Initial, host.Services.GetRequiredService<IHotkeySource>().Status);
            host.Services.GetRequiredService<StartupSequence>().Stop();
        }
        finally
        {
            File.Delete(folder.Path);
        }
    }

    [Fact]
    public async Task A_start_that_Windows_interrupts_starts_no_input()
    {
        using var host = Build();

        _ = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => host.StartAsync(new CancellationToken(canceled: true)));

        Assert.Equal(HotkeyStatus.Initial, host.Services.GetRequiredService<IHotkeySource>().Status);
        host.Services.GetRequiredService<StartupSequence>().StopForWindows();
        host.Services.GetRequiredService<StartupSequence>().Stop();
    }

    /// <summary>Nothing is bound in a new database, so no hotkey is registered.</summary>
    [DesktopFact]
    public async Task It_starts_and_stops_again_and_again()
    {
        for (var run = 0; run < 2; run++)
        {
            using var host = Build();
            await host.StartAsync(TestContext.Current.CancellationToken);
            var hotkeys = host.Services.GetRequiredService<IHotkeySource>();

            Assert.NotEqual(HotkeyStatus.Initial, hotkeys.Status);

            await host.StopAsync(TestContext.Current.CancellationToken);
            host.Services.GetRequiredService<StartupSequence>().Stop();

            // The keys were given back: the thread that listens has ended.
            Assert.Equal(HotkeyStatus.Initial, hotkeys.Status);
        }

        var log = string.Concat(Directory.GetFiles(Path.Combine(folder.Path, AppPaths.LogsFolderName)).Select(File.ReadAllText));
        Assert.Contains("Stopped", log, StringComparison.Ordinal);
    }

    /// <summary>Windows gives the app a few seconds, and the rest of the way out still has to work after that.</summary>
    [DesktopFact]
    public async Task When_Windows_shuts_down_it_stops_listening_at_once()
    {
        using var host = Build();
        await host.StartAsync(TestContext.Current.CancellationToken);
        var hotkeys = host.Services.GetRequiredService<IHotkeySource>();
        var sequence = host.Services.GetRequiredService<StartupSequence>();
        Assert.NotEqual(HotkeyStatus.Initial, hotkeys.Status);

        sequence.StopForWindows();
        Assert.Equal(HotkeyStatus.Initial, hotkeys.Status);

        sequence.Stop();
    }

    private IHost Build() =>
        AppHost.Build(new DataFolder(new AppPaths(folder.Path), IsOverridden: true), Dispatcher.CurrentDispatcher, @"C:\RLQC\RLQC.exe");
}
