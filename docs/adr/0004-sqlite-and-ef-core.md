# 0004. SQLite and EF Core, with data in the roaming profile

- **Status:** Accepted
- **Date:** 2026-12-10

## Context

The app stores a short list of quick chats and one row of settings. It ships self-contained and installs per user with no administrator rights. The installer (Velopack, ADR 0006) owns `%LocalAppData%\RocketLeagueQuickChat` and deletes it on uninstall.

## Decision

- **SQLite through EF Core** (`Microsoft.EntityFrameworkCore.Sqlite`), using versioned migrations.
  - SQL Server LocalDB was ruled out: it needs a separate installer with administrator rights, and a self-contained app can't carry it.
- **Data lives in `%APPDATA%\RocketLeagueQuickChat\`** (`quickchat.db`, `logs\`), outside the installer's folder. Uninstalling keeps the user's quick chats, and updates never touch them.
- **Infrastructure maps between EF row classes and the Domain's immutable types by hand,** so Domain types need no EF constructors or setters.
- **Migrations live in Infrastructure,** a plain AnyCPU `net11.0` project that serves as both the EF tools' project and startup project, through a design-time factory:
  ```
  dotnet ef migrations add <Name> --project src/RocketLeagueQuickChat.Infrastructure --startup-project src/RocketLeagueQuickChat.Infrastructure --output-dir Persistence/Migrations
  ```
- **Migrations run at startup,** before any hotkey is armed.
  - If the database can't be opened, the app reports the path and the error, then exits.
  - It never deletes or recreates the database on its own.
- **Default settings live in Domain code,** not in migration seed data.

## Consequences

- The schema is versioned and testable. A test fails when the model changes without a migration.
- JSON import and export are the portable format. The database file isn't meant to be copied between machines.
