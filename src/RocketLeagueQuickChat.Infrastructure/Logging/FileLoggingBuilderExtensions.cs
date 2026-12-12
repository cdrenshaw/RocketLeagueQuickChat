using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;

namespace RocketLeagueQuickChat.Infrastructure.Logging;

public static class FileLoggingBuilderExtensions
{
    /// <summary>
    /// Adds the file log under <see cref="AppPaths.LogsFolder"/>. It's on the logging builder, beside any other provider,
    /// so the host composes logging in one chain and a ClearProviders call can't sit unseen in another place.
    /// </summary>
    public static ILoggingBuilder AddFileLog(this ILoggingBuilder builder, AppPaths paths)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentNullException.ThrowIfNull(paths);
        builder.Services.TryAddSingleton(paths);
        builder.Services.TryAddSingleton(TimeProvider.System);
        builder.Services.TryAddEnumerable(ServiceDescriptor.Singleton<ILoggerProvider, FileLoggerProvider>());
        return builder;
    }
}
