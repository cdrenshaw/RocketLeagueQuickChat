# 0004. SQLite and EF Core, with data in the roaming profile

- **Status:** Accepted
- **Date:** 2026-12-10

## Context

The app stores a short list of quick chats and one row of settings. It ships self-contained and installs per user with no administrator rights. The installer (Velopack, ADR 0006) owns `%LocalAppData%\RocketLeagueQuickChat` and deletes it on uninstall.

## Decision

- **SQLite through EF Core** (`Microsoft.EntityFrameworkCore.Sqlite`), using versioned migrations.
  - SQL Server LocalDB was ruled out: it needs a separate installer with administrator rights, and a self-contained app can't carry it.
- **Data lives in `%APPDATA%\RocketLeagueQuickChat\`** (`quickchat.db`, `logs\`), outside the installer's folder. Uninstalling keeps the user's quick chats, and updates never touch them.
  - The environment variable `RLQC_DATA_FOLDER` names another folder, as a full path, so a build can be tried out without touching the player's own quick chats. The window title then shows the folder. Such a build also leaves *Start with Windows* alone, because that setting isn't in the folder: the player's own copy is the one that starts.
- **Infrastructure maps between EF row classes and the Domain's immutable types by hand,** so Domain types need no EF constructors or setters.
- **Migrations live in Infrastructure,** a plain AnyCPU `net11.0` project that serves as both the EF tools' project and startup project, through a design-time factory:
  ```
  dotnet ef migrations add <Name> --project src/RocketLeagueQuickChat.Infrastructure --startup-project src/RocketLeagueQuickChat.Infrastructure --output-dir Persistence/Migrations
  ```
  In a fresh clone, run `dotnet restore RocketLeagueQuickChat.slnx` first: the tools read the project's restore output before they build it.
- **Migrations run at startup,** before any hotkey is armed.
  - If the database can't be opened, the app reports the path and the error, then exits.
  - It never deletes or recreates the database on its own.
  - A database that records a migration this version doesn't know was written by a newer version. The app says so and exits; it never migrates down.
  - A migration lock left by a run that stopped mid-migration is cleared first. This is safe because only one copy of the app runs.
  - A change that lets a newer version store a value an older version would reject, such as a new theme, a newly allowed key or a longer message, ships with a migration, even an empty one. Older versions then refuse the database instead of resetting what they don't understand.
  - Before applying migrations to a database that already has some, the app saves a copy in `backups\`. This arrives with the first migration after Initial, the first that can need it.
- **Default settings live in Domain code,** not in migration seed data.

## Consequences

- The schema is versioned and testable. A test fails when the model changes without a migration.
- JSON import and export are the portable format. The database file isn't meant to be copied between machines.
- SQLite's write-ahead log needs the database on a local disk. A roaming profile redirected to a network share isn't supported; if the file can't be opened there, the app reports it like any other open failure.
