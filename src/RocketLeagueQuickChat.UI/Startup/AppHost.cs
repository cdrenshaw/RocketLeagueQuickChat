using System.Windows.Threading;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using RocketLeagueQuickChat.Application.Activity;
using RocketLeagueQuickChat.Application.Autostart;
using RocketLeagueQuickChat.Application.Chats;
using RocketLeagueQuickChat.Application.Configuration;
using RocketLeagueQuickChat.Application.Engine;
using RocketLeagueQuickChat.Application.Exchange;
using RocketLeagueQuickChat.Application.Input;
using RocketLeagueQuickChat.Application.Settings;
using RocketLeagueQuickChat.Application.Typing;
using RocketLeagueQuickChat.Application.Updates;
using RocketLeagueQuickChat.Infrastructure;
using RocketLeagueQuickChat.Infrastructure.Logging;
using RocketLeagueQuickChat.Infrastructure.Windows;
using RocketLeagueQuickChat.Presentation;
using RocketLeagueQuickChat.Presentation.Common;
using RocketLeagueQuickChat.Presentation.Shell;
using RocketLeagueQuickChat.UI.Shell;

namespace RocketLeagueQuickChat.UI.Startup;

/// <summary>Puts the app together.</summary>
internal static class AppHost
{
    /// <param name="data">Where this run keeps its data.</param>
    /// <param name="dispatcher">The UI thread's.</param>
    /// <param name="programPath">The running program, for Start with Windows.</param>
    public static IHost Build(DataFolder data, Dispatcher dispatcher, string programPath)
    {
        // No defaults: the app has no settings files, environment settings, console or event log.
        var builder = new HostApplicationBuilder(new HostApplicationBuilderSettings
        {
            DisableDefaults = true,
            ContentRootPath = AppContext.BaseDirectory,
        });

        // A missing registration fails the first start of a build rather than the click that needs it.
        builder.ConfigureContainer(new DefaultServiceProviderFactory(new ServiceProviderOptions
        {
            ValidateOnBuild = true,
            ValidateScopes = true,
        }));

        _ = builder.Logging
            .ClearProviders()
            .AddFileLog(data.Paths)
            .AddFilter("Microsoft", LogLevel.Warning)

            // It would log a failed start with the exception's text, which may hold a quick chat's label.
            .AddFilter("Microsoft.Extensions.Hosting", LogLevel.None);

        var app = ThisApp.Describe(data);
        AddApplication(builder.Services);
        _ = builder.Services
            .AddSingleton(TimeProvider.System)
            .AddInfrastructure(data.Paths, app.RepositoryUrl)
            .AddInfrastructureWindows(programPath)
            .AddPresentation();
        AddUi(builder.Services, data, app, dispatcher);
        return builder.Build();
    }

    private static void AddApplication(IServiceCollection services) => _ = services
        .AddSingleton<ActiveConfiguration>()
        .AddSingleton<ConfigurationLoader>()
        .AddSingleton<ActivityFeed>()
        .AddSingleton<TypingScriptExecutor>()
        .AddSingleton<QuickChatEngine>()
        .AddSingleton<ITypingStatus>(provider => provider.GetRequiredService<QuickChatEngine>())
        .AddSingleton<InputConfigurationSync>()
        .AddSingleton<QuickChatService>()
        .AddSingleton<ExchangeService>()
        .AddSingleton<SettingsService>()
        .AddSingleton<AutostartService>()
        .AddSingleton<UpdateCoordinator>();

    private static void AddUi(IServiceCollection services, DataFolder data, AppInfo app, Dispatcher dispatcher)
    {
        // The last registration wins over the host's own.
        _ = services
            .AddSingleton<IHostLifetime, NoLifetime>()
            .AddSingleton<StartupSequence>()
            .AddHostedService(provider => provider.GetRequiredService<StartupSequence>())
            .AddSingleton(data)
            .AddSingleton(app)
            .AddSingleton<IUiDispatcher>(new WpfUiDispatcher(dispatcher))
            .AddSingleton<AppShell>()
            .AddSingleton<IAppShell>(provider => provider.GetRequiredService<AppShell>())
            .AddSingleton<WpfDialogService>()
            .AddSingleton<IDialogService>(provider => provider.GetRequiredService<WpfDialogService>())
            .AddSingleton<IShellLauncher, ShellLauncher>()
            .AddSingleton<AppTheme>()
            .AddSingleton<IThemeSwitcher>(provider => provider.GetRequiredService<AppTheme>())
            .AddSingleton<TrayIcon>()
            .AddSingleton<MainWindow>()

            // The window needs view models that need the shell, and is created only once the player wants to see it.
            .AddSingleton<Func<MainWindow>>(provider => provider.GetRequiredService<MainWindow>);
    }
}
