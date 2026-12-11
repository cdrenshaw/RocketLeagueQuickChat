using Microsoft.EntityFrameworkCore.Design;

namespace RocketLeagueQuickChat.Infrastructure.Persistence;

/// <summary>
/// Lets the EF Core tools build the model without the app. It uses an in-memory database, so no tool command can touch the
/// player's data; to update a database file from the command line, pass --connection "Data Source=&lt;path&gt;".
/// </summary>
internal sealed class DesignTimeQuickChatDbContextFactory : IDesignTimeDbContextFactory<QuickChatDbContext>
{
    public QuickChatDbContext CreateDbContext(string[] args) => new(QuickChatDbContext.CreateOptions("Data Source=:memory:"));
}
