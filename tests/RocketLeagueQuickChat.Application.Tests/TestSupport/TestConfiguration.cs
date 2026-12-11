using RocketLeagueQuickChat.Application.Configuration;

namespace RocketLeagueQuickChat.Application.Tests.TestSupport;

/// <summary>Publishes snapshots the way the services do, through the update gate.</summary>
internal static class TestConfiguration
{
    public static async Task Publish(ActiveConfiguration configuration, ConfigurationSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        using var update = await configuration.BeginUpdateAsync(TestContext.Current.CancellationToken);
        update.Publish(snapshot);
    }
}
