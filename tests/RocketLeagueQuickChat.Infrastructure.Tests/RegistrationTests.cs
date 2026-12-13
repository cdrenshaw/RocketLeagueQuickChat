using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;
using RocketLeagueQuickChat.Application.Chats;
using RocketLeagueQuickChat.Application.Configuration;
using RocketLeagueQuickChat.Application.Exchange;
using RocketLeagueQuickChat.Application.Settings;
using RocketLeagueQuickChat.Application.Updates;
using RocketLeagueQuickChat.Infrastructure.Exchange;
using RocketLeagueQuickChat.Infrastructure.Logging;
using RocketLeagueQuickChat.Infrastructure.Persistence;
using RocketLeagueQuickChat.Infrastructure.Tests.Support;
using RocketLeagueQuickChat.Infrastructure.Updates;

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
            .AddInfrastructure(paths, "https://github.com/owner/repository")
            .BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });

        Assert.IsType<EfDatabaseInitializer>(services.GetRequiredService<IDatabaseInitializer>());
        Assert.IsType<EfQuickChatRepository>(services.GetRequiredService<IQuickChatRepository>());
        Assert.IsType<EfSettingsRepository>(services.GetRequiredService<ISettingsRepository>());
        Assert.IsType<JsonQuickChatExchange>(services.GetRequiredService<IQuickChatExchange>());
        Assert.IsType<VelopackUpdateService>(services.GetRequiredService<IUpdateService>());
        Assert.Same(paths, services.GetRequiredService<AppPaths>());
    }

    [Fact]
    public void AddInfrastructure_registers_no_logger_provider()
    {
        using var folder = new TempFolder();

        var services = new ServiceCollection().AddInfrastructure(new AppPaths(folder.Path), "https://github.com/owner/repository");

        Assert.DoesNotContain(services, d => d.ServiceType == typeof(ILoggerProvider));
    }

    [Fact]
    public void AddFileLog_adds_one_file_provider()
    {
        using var folder = new TempFolder();
        var paths = new AppPaths(folder.Path);
        using var services = new ServiceCollection()
            .AddLogging(b => b.AddFileLog(paths).AddFileLog(paths))
            .BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });

        Assert.IsType<FileLoggerProvider>(Assert.Single(services.GetServices<ILoggerProvider>()));
        Assert.Same(paths, services.GetRequiredService<AppPaths>());
    }

    [Fact]
    public async Task The_host_filter_keeps_EF_commands_out_of_the_file_log()
    {
        using var folder = new TempFolder();
        var paths = new AppPaths(folder.Path);
        var time = new FakeTimeProvider(new DateTimeOffset(2026, 12, 11, 9, 0, 0, TimeSpan.Zero));
        time.SetLocalTimeZone(TimeZoneInfo.Utc);

        // The clock only fixes the log file's name.
        var services = new ServiceCollection()
            .AddSingleton<TimeProvider>(time)
            .AddLogging(b => b.AddFilter("Microsoft", LogLevel.Warning).AddFileLog(paths))
            .AddInfrastructure(paths, "https://github.com/owner/repository")
            .BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });
        await using (services)
        {
            await services.GetRequiredService<IDatabaseInitializer>().InitializeAsync(TestContext.Current.CancellationToken);
            _ = await services.GetRequiredService<IQuickChatRepository>().ListAsync(TestContext.Current.CancellationToken);
        }

        var log = await File.ReadAllTextAsync(Path.Combine(paths.LogsFolder, "app-20261211.log"), TestContext.Current.CancellationToken);
        Assert.Contains("[3001]", log, StringComparison.Ordinal);
        Assert.DoesNotContain("Microsoft.EntityFrameworkCore", log, StringComparison.Ordinal);
    }
}
