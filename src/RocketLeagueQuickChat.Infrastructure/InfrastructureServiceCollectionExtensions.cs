using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using RocketLeagueQuickChat.Application.Chats;
using RocketLeagueQuickChat.Application.Configuration;
using RocketLeagueQuickChat.Application.Settings;
using RocketLeagueQuickChat.Infrastructure.Persistence;

namespace RocketLeagueQuickChat.Infrastructure;

public static class InfrastructureServiceCollectionExtensions
{
    /// <summary>Registers the database and the repositories for <paramref name="paths"/>.</summary>
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, AppPaths paths)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(paths);
        var connectionString = QuickChatDbContext.ConnectionStringFor(paths.DatabasePath);
        services.TryAddSingleton(paths);
        services.AddDbContextFactory<QuickChatDbContext>(options => QuickChatDbContext.Configure(options, connectionString));
        services.AddSingleton<IDatabaseInitializer, EfDatabaseInitializer>();
        services.AddSingleton<IQuickChatRepository, EfQuickChatRepository>();
        services.AddSingleton<ISettingsRepository, EfSettingsRepository>();
        return services;
    }
}
