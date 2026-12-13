using System.Diagnostics;
using System.Windows;
using System.Windows.Threading;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using RocketLeagueQuickChat.Application;
using RocketLeagueQuickChat.Application.Autostart;
using RocketLeagueQuickChat.Application.Configuration;
using RocketLeagueQuickChat.Application.Updates;
using RocketLeagueQuickChat.Infrastructure.Windows.Startup;
using RocketLeagueQuickChat.Presentation.Common;
using RocketLeagueQuickChat.Presentation.Shell;
using RocketLeagueQuickChat.UI.Shell;

namespace RocketLeagueQuickChat.UI.Startup;

/// <summary>
/// The app's life from the moment WPF runs: starting the host behind it, the tray icon and the window once everything works,
/// and an orderly end on every way out.
/// </summary>
internal sealed class AppLifetime(App app, IHost host, StartOptions options) : IDisposable
{
    internal const string CouldNotStartMessage = "RL Quick Chat couldn't start. The log has the details.";

    /// <summary>How long the way out waits for a startup that is still under way.</summary>
    private static readonly TimeSpan StartupTimeout = TimeSpan.FromSeconds(10);

    private readonly ILogger<AppLifetime> logger = host.Services.GetRequiredService<ILogger<AppLifetime>>();
    private readonly AppShell shell = host.Services.GetRequiredService<AppShell>();
    private readonly CancellationTokenSource startup = new();
    private Task starting = Task.CompletedTask;
    private bool hasStarted;
    private bool hasFailed;
    private string? startProblem;

    /// <summary>Why the app couldn't start, or what went wrong on its way out, for the player. Or null.</summary>
    public string? Problem => startProblem ?? shell.Problem;

    /// <summary>
    /// Before anything starts: whether the updater was given a waiting update, so that the new version starts in place of this
    /// one. When an install failed, the updater starts the old version again, and that one goes on instead of trying forever.
    /// </summary>
    public static bool GivesWayToUpdate(StartOptions options, UpdateCoordinator updates) =>
        !options.IsAfterUpdate && updates.TryInstallAtStart(options.StartInTray);

    /// <summary>Runs until the app ends, and returns its exit code.</summary>
    public int Run()
    {
        app.ShutdownMode = ShutdownMode.OnExplicitShutdown;
        app.Startup += OnStartup;
        app.SessionEnding += OnSessionEnding;
        app.DispatcherUnhandledException += OnUnexpectedError;
        return app.Run();
    }

    /// <summary>
    /// Stops whatever still runs. On the UI thread, after <see cref="Run"/>, whatever ended it. False when startup is still
    /// busy with something that can't be interrupted: then nothing may be disposed under it, and the process just ends.
    /// </summary>
    public bool Finish()
    {
        startup.Cancel();

        // WaitAny, because it doesn't throw when startup failed or was cancelled.
        if (Task.WaitAny([starting], StartupTimeout) < 0)
        {
            var timeoutMs = StartupTimeout.TotalMilliseconds;
            UiLog.StartupStillRunning(logger, timeoutMs);
            return false;
        }

        host.Services.GetRequiredService<StartupSequence>().Stop();
        return true;
    }

    public void Dispose() => startup.Dispose();

    /// <summary>
    /// Windows' entry may still name the folder this app was in before. With another data folder this is a trial run, and the
    /// entry belongs to the copy the player really uses.
    /// </summary>
    internal static Task RefreshAutostartAsync(DataFolder data, AutostartService autostart) =>
        data.IsOverridden ? Task.CompletedTask : Task.Run(autostart.RefreshAtStartup);

    private async void OnStartup(object sender, StartupEventArgs e)
    {
        try
        {
            var watch = Stopwatch.StartNew();
            var services = host.Services;
            var theme = services.GetRequiredService<AppTheme>();
            theme.FollowWindows();

            // From here on a second start of the app is answered. Its request waits until there is something to show.
            var pipe = services.GetRequiredService<ActivationPipe>();
            var ui = services.GetRequiredService<IUiDispatcher>();
            pipe.Activated += (_, _) => ui.Post(shell.ShowWindow);
            pipe.Start();

            starting = Task.Run(() => host.StartAsync(startup.Token));
            await starting;
            if (startup.IsCancellationRequested)
            {
                return;
            }

            theme.Use(services.GetRequiredService<ActiveConfiguration>().Current.Settings.Theme);
            var viewModel = services.GetRequiredService<ShellViewModel>();
            services.GetRequiredService<TrayIcon>().Show(viewModel);
            hasStarted = true;
            shell.Open(showWindow: !options.StartInTray);
            _ = viewModel.RefreshAsync();
            _ = RefreshAutostartAsync(services.GetRequiredService<DataFolder>(), services.GetRequiredService<AutostartService>());
            services.GetRequiredService<UpdateCoordinator>().Start();

            var elapsedMs = watch.ElapsedMilliseconds;
            UiLog.Started(logger, elapsedMs);
        }
        catch (Exception) when (startup.IsCancellationRequested)
        {
            // Windows is shutting down.
        }
        catch (Exception exception)
        {
            await FailAsync(exception);
        }
    }

    /// <summary>
    /// The app can't start, so it stops everything and ends. <see cref="Program"/> says why when that's done. A
    /// <see cref="UserFacingException"/> was logged where it was thrown, without its text.
    /// </summary>
    private async Task FailAsync(Exception exception)
    {
        if (hasFailed)
        {
            return;
        }

        hasFailed = true;
        startProblem = exception is UserFacingException ? exception.Message : CouldNotStartMessage;
        if (exception is not UserFacingException)
        {
            UiLog.StartFailed(logger, exception);
        }

        try
        {
            await host.StopAsync();
        }
        catch (Exception stopException)
        {
            UiLog.StopFailed(logger, stopException);
        }

        app.Shutdown(1);
    }

    /// <summary>WPF shuts the app down by itself after this. It must not be cancelled, or Windows can't shut down.</summary>
    private void OnSessionEnding(object sender, SessionEndingCancelEventArgs e)
    {
        UiLog.WindowsIsEnding(logger);
        startup.Cancel();
        shell.PrepareToEnd();
        host.Services.GetRequiredService<StartupSequence>().StopForWindows();
    }

    /// <summary>
    /// A bug. While starting it ends the app; after that the keys still work, so the app says something went wrong and stays.
    /// </summary>
    private void OnUnexpectedError(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        e.Handled = true;
        if (hasStarted)
        {
            UiLog.UnexpectedError(logger, e.Exception);
            host.Services.GetRequiredService<NoticeViewModel>().ShowProblem(ServiceCalls.UnexpectedMessage);
        }
        else
        {
            _ = FailAsync(e.Exception);
        }
    }
}
