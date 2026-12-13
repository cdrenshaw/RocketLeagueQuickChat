using System.Windows;
using System.Windows.Threading;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using RocketLeagueQuickChat.Application;
using RocketLeagueQuickChat.Application.Updates;
using RocketLeagueQuickChat.Infrastructure.Windows.Startup;
using RocketLeagueQuickChat.UI.Startup;
using Velopack;

namespace RocketLeagueQuickChat.UI;

/// <summary>
/// The entry point. It is ours rather than WPF's generated one so that the installer's hooks run before any window exists.
/// </summary>
public static class Program
{
    internal const string AppName = "RL Quick Chat";
    private const string VersionArgument = "--version";

    private static string ProgramPath => Environment.ProcessPath ?? "RLQC.exe";

    [STAThread]
    public static int Main(string[] args)
    {
        // Before everything else: the installer and the updater start the app only to run one of these hooks, and the process
        // then ends in here. A waiting update is installed further down, not by this call: it would also do that when the
        // player starts the app a second time, and take down the copy that runs.
        var isAfterUpdate = false;
        VelopackApp.Build()
            .SetArgs(args)
            .SetAutoApplyOnStartup(false)
            .OnRestarted(_ => isAfterUpdate = true)
            .OnBeforeUninstallFastCallback(_ => new RunKeyAutostart(ProgramPath).RemoveForThisProgram())
            .Run();

        if (args is [VersionArgument])
        {
            // For scripts, which read the output. A program with windows has no console of its own.
            Console.WriteLine(ThisApp.Version);
            return 0;
        }

        var ending = Run(StartOptions.Parse(args, isAfterUpdate));

        // Only now that nothing runs any more: no key types a message behind the box, and the player can start the app again
        // while it's open.
        if (ending.Message is not null)
        {
            _ = MessageBox.Show(ending.Message, AppName, MessageBoxButton.OK, MessageBoxImage.Warning);
        }

        return ending.ExitCode;
    }

    private static Ending Run(StartOptions options)
    {
        IHost? host = null;
        IDisposable? guard = null;
        var mayDispose = true;
        try
        {
            var data = DataFolder.Resolve(Environment.GetEnvironmentVariable(DataFolder.Variable));
            var gate = new InstanceGate(
                SingleInstanceGuard.TryAcquire,
                ActivationPipe.SignalRunningInstance,
                TimeProvider.System,
                Thread.Sleep);
            var entry = gate.Enter(options, data);
            guard = entry.Guard;
            if (guard is null)
            {
                return new Ending(entry.ExitCode, entry.Message);
            }

            var throttlingError = PowerThrottling.OptOut();
            host = AppHost.Build(data, Dispatcher.CurrentDispatcher, ProgramPath);
            LogFailures(host, throttlingError);
            if (AppLifetime.GivesWayToUpdate(options, host.Services.GetRequiredService<UpdateCoordinator>()))
            {
                return new Ending(0, null);
            }

            var app = new App();
            app.InitializeComponent();
            using var lifetime = new AppLifetime(app, host, options);
            var exitCode = lifetime.Run();
            mayDispose = lifetime.Finish();
            return new Ending(exitCode, lifetime.Problem);
        }
        catch (UserFacingException exception)
        {
            return new Ending(1, exception.Message);
        }
        catch (Exception exception)
        {
            if (host is not null)
            {
                UiLog.StartFailed(LoggerOf(host), exception);
            }

            return new Ending(1, host is null ? "RL Quick Chat couldn't start." : AppLifetime.CouldNotStartMessage);
        }
        finally
        {
            if (mayDispose)
            {
                host?.Dispose();
            }

            // Last, so that the next copy never starts beside this one.
            guard?.Dispose();
        }
    }

    private static void LogFailures(IHost host, int throttlingError)
    {
        var logger = LoggerOf(host);
        if (throttlingError != 0)
        {
            UiLog.ThrottlingStaysOn(logger, throttlingError);
        }

        AppDomain.CurrentDomain.UnhandledException += (_, e) => UiLog.Crashed(logger, e.ExceptionObject as Exception);
        TaskScheduler.UnobservedTaskException += (_, e) =>
        {
            UiLog.TaskFailed(logger, e.Exception);
            e.SetObserved();
        };
    }

    private static ILogger LoggerOf(IHost host) =>
        host.Services.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(Program).FullName!);

    /// <param name="ExitCode">For whoever started the app.</param>
    /// <param name="Message">What to tell the player, if anything.</param>
    private sealed record Ending(int ExitCode, string? Message);
}
