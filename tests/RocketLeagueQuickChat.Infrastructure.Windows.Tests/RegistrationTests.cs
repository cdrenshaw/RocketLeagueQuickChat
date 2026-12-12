using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using RocketLeagueQuickChat.Application.Autostart;
using RocketLeagueQuickChat.Application.Input;
using RocketLeagueQuickChat.Application.Typing;
using RocketLeagueQuickChat.Infrastructure.Windows.Input;
using RocketLeagueQuickChat.Infrastructure.Windows.Startup;
using RocketLeagueQuickChat.Infrastructure.Windows.Tests.Support;
using RocketLeagueQuickChat.Infrastructure.Windows.Typing;

namespace RocketLeagueQuickChat.Infrastructure.Windows.Tests;

/// <summary>Nothing here starts a thread, registers a hotkey or touches the Run key: building the adapters does none of it.</summary>
public sealed class RegistrationTests
{
    [Fact]
    public void Every_port_resolves_from_AddInfrastructureWindows()
    {
        using var services = Build();

        var loop = services.GetRequiredService<InputMessageLoop>();
        Assert.Same(loop, services.GetRequiredService<IHotkeySource>());
        Assert.Same(loop, services.GetRequiredService<IForegroundMonitor>());
        Assert.Same(services.GetRequiredService<TypingWorkerThread>(), services.GetRequiredService<ITypingScheduler>());
        Assert.IsType<SendInputInjector>(services.GetRequiredService<IKeyInjector>());
        Assert.IsType<Win32KeyboardLayoutMapper>(services.GetRequiredService<IKeyboardLayoutMapper>());
        Assert.IsType<Win32KeyboardState>(services.GetRequiredService<IKeyboardState>());
        Assert.IsType<HighResolutionDelay>(services.GetRequiredService<IPreciseDelay>());
        Assert.Same(services.GetRequiredService<ActivationPipe>(), services.GetRequiredService<ActivationPipe>());

        // Compared, never opened.
        var autostart = Assert.IsType<RunKeyAutostart>(services.GetRequiredService<IAutostart>());
        Assert.Equal(("\"C:\\Apps\\RLQC\\RLQC.exe\" --tray", RunKeyAutostart.RunPath, RunKeyAutostart.ApprovedPath), autostart.Target);
    }

    // The container disposes an object once for every registration that returned it.
    [Fact]
    public void One_adapter_behind_several_ports_survives_being_disposed_for_each()
    {
        var services = Build();
        _ = services.GetRequiredService<InputMessageLoop>();
        _ = services.GetRequiredService<IHotkeySource>();
        _ = services.GetRequiredService<IForegroundMonitor>();
        _ = services.GetRequiredService<ITypingScheduler>();
        _ = services.GetRequiredService<IPreciseDelay>();

        services.Dispose();
    }

    private static ServiceProvider Build() =>
        new ServiceCollection()
            .AddSingleton(TimeProvider.System)
            .AddSingleton(typeof(ILogger<>), typeof(ListLogger<>))
            .AddInfrastructureWindows(@"C:\Apps\RLQC\RLQC.exe")
            .BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });
}
