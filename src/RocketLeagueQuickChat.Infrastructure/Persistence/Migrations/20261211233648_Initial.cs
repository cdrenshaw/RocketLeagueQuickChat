using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RocketLeagueQuickChat.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261211233648_Initial : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "QuickChats",
            columns: table => new
            {
                Id = table.Column<string>(type: "TEXT", nullable: false),
                Message = table.Column<string>(type: "TEXT", nullable: false),
                Channel = table.Column<long>(type: "INTEGER", nullable: false),
                Trigger = table.Column<long>(type: "INTEGER", nullable: true),
                IsEnabled = table.Column<bool>(type: "INTEGER", nullable: false),
                SortOrder = table.Column<long>(type: "INTEGER", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_QuickChats", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "Settings",
            columns: table => new
            {
                Id = table.Column<int>(type: "INTEGER", nullable: false),
                IsEnabled = table.Column<bool>(type: "INTEGER", nullable: false),
                OnlyWhenGameFocused = table.Column<bool>(type: "INTEGER", nullable: false),
                AllChatKey = table.Column<long>(type: "INTEGER", nullable: false),
                TeamChatKey = table.Column<long>(type: "INTEGER", nullable: false),
                PartyChatKey = table.Column<long>(type: "INTEGER", nullable: true),
                ChatOpenWaitMs = table.Column<long>(type: "INTEGER", nullable: false),
                BatchPauseMs = table.Column<long>(type: "INTEGER", nullable: false),
                PressesOnly = table.Column<bool>(type: "INTEGER", nullable: false),
                GameProcessName = table.Column<string>(type: "TEXT", nullable: false),
                GameTitlePrefix = table.Column<string>(type: "TEXT", nullable: false),
                Theme = table.Column<long>(type: "INTEGER", nullable: false),
                CheckForUpdates = table.Column<bool>(type: "INTEGER", nullable: false),
                DisclosureAcceptedVersion = table.Column<long>(type: "INTEGER", nullable: false),
                CloseNoticeShown = table.Column<bool>(type: "INTEGER", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Settings", x => x.Id);
                table.CheckConstraint("CK_Settings_SingleRow", "\"Id\" = 1");
            });

        migrationBuilder.CreateIndex(
            name: "IX_QuickChats_Trigger",
            table: "QuickChats",
            column: "Trigger",
            unique: true,
            filter: "\"Trigger\" IS NOT NULL");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "QuickChats");

        migrationBuilder.DropTable(
            name: "Settings");
    }
}
