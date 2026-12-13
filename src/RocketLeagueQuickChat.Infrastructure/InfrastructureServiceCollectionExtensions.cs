using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using RocketLeagueQuickChat.Application.Chats;
using RocketLeagueQuickChat.Application.Configuration;
using RocketLeagueQuickChat.Application.Exchange;
using RocketLeagueQuickChat.Application.Settings;
using RocketLeagueQuickChat.Application.Updates;
using RocketLeagueQuickChat.Infrastructure.Exchange;
using RocketLeagueQuickChat.Infrastructure.Persistence;
using RocketLeagueQuickChat.Infrastructure.Updates;

namespace RocketLeagueQuickChat.Infrastructure;

public static class InfrastructureServiceCollectionExtensions
{
    /// <summary>
    /// Registers the database, the repositories and the export file for <paramref name="paths"/>, and the updates. The file log
    /// is added on the logging builder with <see cref="Logging.FileLoggingBuilderExtensions.AddFileLog"/>.
    /// </summary>
    /// <param name="services">Where to register them.</param>
    /// <param name="paths">Where this run keeps its data.</param>
    /// <param name="repositoryUrl">The GitHub repository whose releases the app updates itself from.</param>
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, AppPaths paths, string repositoryUrl)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(paths);
        ArgumentException.ThrowIfNullOrWhiteSpace(repositoryUrl);
        var connectionString = QuickChatDbContext.ConnectionStringFor(paths.DatabasePath);
        services.TryAddSingleton(paths);
        services.AddDbContextFactory<QuickChatDbContext>(options => QuickChatDbContext.Configure(options, connectionString));
        services.AddSingleton<IDatabaseInitializer, EfDatabaseInitializer>();
        services.AddSingleton<IQuickChatRepository, EfQuickChatRepository>();
        services.AddSingleton<ISettingsRepository, EfSettingsRepository>();
        services.AddSingleton<IQuickChatExchange, JsonQuickChatExchange>();
        services.AddSingleton<IUpdateService>(
            provider => VelopackUpdateService.ForThisProgram(repositoryUrl, provider.GetService<TimeProvider>() ?? TimeProvider.System));
        return services;
    }
}
