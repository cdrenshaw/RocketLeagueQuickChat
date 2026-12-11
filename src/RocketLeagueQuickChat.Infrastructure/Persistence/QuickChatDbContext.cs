using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace RocketLeagueQuickChat.Infrastructure.Persistence;

/// <summary>The app's SQLite database: the quick chats and the one settings row.</summary>
internal sealed class QuickChatDbContext(DbContextOptions<QuickChatDbContext> options) : DbContext(options)
{
    public DbSet<QuickChatRow> QuickChats => Set<QuickChatRow>();

    public DbSet<SettingsRow> Settings => Set<SettingsRow>();

    /// <summary>
    /// "Data Source=&lt;path&gt;;Mode=ReadWriteCreate;Pooling=False". Without pooling the file closes when each call's
    /// context is disposed, so nothing holds it open between calls or after exit; a few opens per session cost nothing.
    /// </summary>
    public static string ConnectionStringFor(string databasePath) => new SqliteConnectionStringBuilder
    {
        DataSource = databasePath,
        Mode = SqliteOpenMode.ReadWriteCreate,
        Pooling = false,
    }.ToString();

    public static void Configure(DbContextOptionsBuilder builder, string connectionString) => builder.UseSqlite(connectionString);

    public static DbContextOptions<QuickChatDbContext> CreateOptions(string connectionString)
    {
        var builder = new DbContextOptionsBuilder<QuickChatDbContext>();
        Configure(builder, connectionString);
        return builder.Options;
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<QuickChatRow>(chat =>
        {
            chat.ToTable("QuickChats");
            chat.HasKey(r => r.Id);
            chat.Property(r => r.Id).ValueGeneratedNever();
            chat.Property(r => r.Message).IsRequired();

            // SQLite's unique indexes already allow many NULLs; the filter states the intent and matches the plan.
            chat.HasIndex(r => r.Trigger).IsUnique().HasFilter("\"Trigger\" IS NOT NULL");
        });

        modelBuilder.Entity<SettingsRow>(settings =>
        {
            settings.ToTable("Settings", t => t.HasCheckConstraint("CK_Settings_SingleRow", "\"Id\" = 1"));
            settings.HasKey(r => r.Id);
            settings.Property(r => r.Id).ValueGeneratedNever();
        });
    }
}
