using Microsoft.Extensions.DependencyInjection;
using RocketLeagueQuickChat.Application.Autostart;
using RocketLeagueQuickChat.Application.Input;
using RocketLeagueQuickChat.Application.Typing;
using RocketLeagueQuickChat.Infrastructure.Windows.Input;
using RocketLeagueQuickChat.Infrastructure.Windows.Startup;
using RocketLeagueQuickChat.Infrastructure.Windows.Typing;

namespace RocketLeagueQuickChat.Infrastructure.Windows;

public static class InfrastructureWindowsServiceCollectionExtensions
{
    /// <summary>
    /// Registers the Windows side of every input, typing and startup port. The host registers the <see cref="TimeProvider"/>
    /// and logging, and starts and stops <see cref="InputMessageLoop"/>, <see cref="TypingWorkerThread"/> and
    /// <see cref="ActivationPipe"/> itself.
    /// </summary>
    /// <param name="services">The host's services.</param>
    /// <param name="autostartPath">The program that Start with Windows starts.</param>
    public static IServiceCollection AddInfrastructureWindows(this IServiceCollection services, string autostartPath)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentException.ThrowIfNullOrWhiteSpace(autostartPath);

        services.AddSingleton<InputMessageLoop>();
        services.AddSingleton<IHotkeySource>(provider => provider.GetRequiredService<InputMessageLoop>());
        services.AddSingleton<IForegroundMonitor>(provider => provider.GetRequiredService<InputMessageLoop>());

        services.AddSingleton<TypingWorkerThread>();
        services.AddSingleton<ITypingScheduler>(provider => provider.GetRequiredService<TypingWorkerThread>());
        services.AddSingleton<IKeyInjector, SendInputInjector>();
        services.AddSingleton<IKeyboardLayoutMapper, Win32KeyboardLayoutMapper>();
        services.AddSingleton<IKeyboardState, Win32KeyboardState>();
        services.AddSingleton<IPreciseDelay, HighResolutionDelay>();

        services.AddSingleton<IAutostart>(new RunKeyAutostart(autostartPath));
        services.AddSingleton<ActivationPipe>();
        return services;
    }
}
