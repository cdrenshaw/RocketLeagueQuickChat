using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using RocketLeagueQuickChat.Application.Configuration;
using RocketLeagueQuickChat.Infrastructure.Persistence;

namespace RocketLeagueQuickChat.Infrastructure.Tests.Support;

/// <summary>AddInfrastructure over a temp folder, with every ILogger&lt;T&gt; a ListLogger.</summary>
internal sealed class TestDatabase : IAsyncDisposable
{
    private readonly TempFolder folder = new();
    private readonly ServiceProvider services;

    private TestDatabase()
    {
        Paths = new AppPaths(folder.Path);
        services = new ServiceCollection()
            .AddSingleton(typeof(ILogger<>), typeof(ListLogger<>))
            .AddInfrastructure(Paths, "https://github.com/owner/repository")
            .BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });
    }

    public AppPaths Paths { get; }

    public static async Task<TestDatabase> CreateAsync(bool initialize = true)
    {
        var database = new TestDatabase();
        if (initialize)
        {
            await database.Get<IDatabaseInitializer>().InitializeAsync(TestContext.Current.CancellationToken);
        }

        return database;
    }

    public T Get<T>()
        where T : notnull => services.GetRequiredService<T>();

    public ListLogger<T> LoggerFor<T>() => (ListLogger<T>)Get<ILogger<T>>();

    /// <summary>Writes rows as they are, through EF: the row classes take any value a hand-edited database could hold.</summary>
    public async Task AddRowsAsync(params QuickChatRow[] rows)
    {
        await using var db = await Get<IDbContextFactory<QuickChatDbContext>>().CreateDbContextAsync(TestContext.Current.CancellationToken);
        db.QuickChats.AddRange(rows);
        _ = await db.SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    /// <summary>For what EF can't write: other tables, a second settings row, text in an INTEGER column.</summary>
    public async Task<int> ExecuteSqlAsync(string sql)
    {
        await using var db = await Get<IDbContextFactory<QuickChatDbContext>>().CreateDbContextAsync(TestContext.Current.CancellationToken);
        return await db.Database.ExecuteSqlRawAsync(sql, TestContext.Current.CancellationToken);
    }

    public async Task<List<QuickChatRow>> RowsAsync()
    {
        await using var db = await Get<IDbContextFactory<QuickChatDbContext>>().CreateDbContextAsync(TestContext.Current.CancellationToken);
        return await db.QuickChats.AsNoTracking().OrderBy(r => r.Id).ToListAsync(TestContext.Current.CancellationToken);
    }

    public async ValueTask DisposeAsync()
    {
        await services.DisposeAsync();
        folder.Dispose();
    }
}
