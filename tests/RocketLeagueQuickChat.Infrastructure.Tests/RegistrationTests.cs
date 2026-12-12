using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using RocketLeagueQuickChat.Application.Chats;
using RocketLeagueQuickChat.Application.Configuration;
using RocketLeagueQuickChat.Application.Exchange;
using RocketLeagueQuickChat.Application.Settings;
using RocketLeagueQuickChat.Infrastructure.Exchange;
using RocketLeagueQuickChat.Infrastructure.Persistence;
using RocketLeagueQuickChat.Infrastructure.Tests.Support;

namespace RocketLeagueQuickChat.Infrastructure.Tests;

public sealed class RegistrationTests
{
    [Fact]
    public void Every_port_resolves_from_AddInfrastructure()
    {
        using var folder = new TempFolder();
        var paths = new AppPaths(folder.Path);
        using var services = new ServiceCollection()
            .AddSingleton(typeof(ILogger<>), typeof(ListLogger<>))
            .AddInfrastructure(paths)
            .BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });

        Assert.IsType<EfDatabaseInitializer>(services.GetRequiredService<IDatabaseInitializer>());
        Assert.IsType<EfQuickChatRepository>(services.GetRequiredService<IQuickChatRepository>());
        Assert.IsType<EfSettingsRepository>(services.GetRequiredService<ISettingsRepository>());
        Assert.IsType<JsonQuickChatExchange>(services.GetRequiredService<IQuickChatExchange>());
        Assert.Same(paths, services.GetRequiredService<AppPaths>());
    }

    [Fact]
    public void AddInfrastructure_registers_no_logger_provider()
    {
        using var folder = new TempFolder();

        var services = new ServiceCollection().AddInfrastructure(new AppPaths(folder.Path));

        Assert.DoesNotContain(services, d => d.ServiceType == typeof(ILoggerProvider));
    }
}
