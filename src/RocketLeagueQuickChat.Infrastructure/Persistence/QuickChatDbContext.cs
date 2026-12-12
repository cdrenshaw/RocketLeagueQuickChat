using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace RocketLeagueQuickChat.Infrastructure.Persistence;

/// <summary>The app's SQLite database: the quick chats and the one settings row.</summary>
internal sealed class QuickChatDbContext(DbContextOptions<QuickChatDbContext> options) : DbContext(options)
{
    public DbSet<QuickChatRow> QuickChats => Set<QuickChatRow>();

    public DbSet<SettingsRow> Settings => Set<SettingsRow>();

    /// <summary>
    /// "Data Source=&lt;path&gt;;Mode=ReadWrite;Pooling=False;Default Timeout=5". Without pooling the file closes when each
    /// call's context is disposed, so nothing holds it open between calls or after exit; a few opens per session cost
    /// nothing. Only the initializer passes ReadWriteCreate, so a later call that finds the file gone fails instead of
    /// starting an empty one.
    /// </summary>
    public static string ConnectionStringFor(string databasePath, SqliteOpenMode mode = SqliteOpenMode.ReadWrite) => new SqliteConnectionStringBuilder
    {
        DataSource = databasePath,
        Mode = mode,
        Pooling = false,

        // How long a call waits for another program's lock before the player is told. SQLite's wait ignores the
        // cancellation token, and the calls here take milliseconds, so the 30 s default would only look like a hang.
        DefaultTimeout = 5,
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

            // SQLite's unique indexes already allow many NULLs; the filter states the intent.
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
