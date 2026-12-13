# RL Quick Chat: notes for Claude Code

RL Quick Chat (`RLQC.exe`) is a Windows tray app. The player's controller software maps a button to a keyboard key. When that key is pressed while Rocket League is in front, the app opens the chat channel the player picked, types a saved message almost instantly, and presses Enter. ADR 0005 has the typing rules the game needs; follow them rather than re-deriving them.

## This repository is public

Everything committed is public: code, comments, XAML, docs, ADRs, test data, commit messages, pull requests and release notes.

- No personal details: no names, emails or handles of anyone involved, and no specific controller models or vendor apps.
- Write generically: "the player", "the player's controller", "the controller software". UI copy says "your controller".
- Authorship is "RL Quick Chat contributors".
- Setup docs use placeholders (`<tenant-id>`, `<owner>`), never real IDs.
- Never commit secrets, tokens or signing material.

## Build and test

```powershell
dotnet tool restore
dotnet build RocketLeagueQuickChat.slnx -c Release
dotnet test --solution RocketLeagueQuickChat.slnx --no-build -c Release
```

Tests that need a desktop session (hotkey registration, timer accuracy) run only with `$env:RLQC_DESKTOP_TESTS = "1"`. CI doesn't set it.

Tests that press real keys run only with the value `type`, which runs the others too. **Only the person at the PC starts them, on purpose. An agent never does, and never sets `type`.** This sets it for one run and leaves nothing behind in the terminal:

```powershell
dotnet test --project tests/RocketLeagueQuickChat.Infrastructure.Windows.Tests -c Release --filter-class "*DesktopTypingTests" -e RLQC_DESKTOP_TESTS=type
```

- First close the game, every chat app, and anything else that stray text and Enter could harm.
- Each test opens its own window and waits 30 seconds. Click in its box, then leave the keyboard and mouse alone until it closes.
- A window that takes the front while a batch is going in gets the rest of that batch, Enter included.
- Some tests change Caps Lock and change it back. Check it after a run that failed or was stopped.
- A skipped test proved nothing, even when the run says it passed.

To run a build without touching the player's own quick chats, give it a data folder of its own (ADR 0004). Exit a running copy first, because only one runs at a time:

```powershell
$env:RLQC_DATA_FOLDER = "$env:TEMP\rlqc-dev"; dotnet run --project src/RocketLeagueQuickChat.UI -c Release
```

## Layout

Six projects, innermost first (ADR 0002):

| Project | Holds |
|---|---|
| `Domain` | Immutable rules |
| `Application` | Ports, the typing engine, use cases |
| `Presentation` | ViewModels, no WPF |
| `Infrastructure` | SQLite via EF Core, JSON, updates, logs |
| `Infrastructure.Windows` | All Win32 |
| `UI` | WPF views and host, `RLQC.exe` |

`tests/` has one project per layer, plus `Architecture.Tests`, which enforces the dependency rules and the transparency rules.

## Conventions

- **Warnings are errors**, with `AnalysisLevel` latest-recommended and code style enforced at build. Fix the code rather than suppressing a rule. A suppression needs a comment saying why.
- **Central package management:** versions live in `Directory.Packages.props`, with transitive pinning on. Pin a vulnerable transitive package there, with a GHSA comment.
- **No version in source.** The release tag supplies it. A build without one calls itself `0.0.0-dev`.
- **Tests:** xUnit v3 on Microsoft.Testing.Platform, plain `Assert`, hand-written fakes, `FakeTimeProvider` for time. Name tests `What_happens_when_something`.
- **Logging:** `[LoggerMessage]` source-generated methods.
- **Errors the user can act on:** throw `UserFacingException`.
- **Decisions:** record significant ones as ADRs in `docs/adr/`. Until the first stable release, edit them in place as the design settles. After it, never edit an accepted ADR: write a new one, and mark the old one "Superseded by ADR NNNN" with a link (ADR 0001).
- **Runtime async stays off** (ADR 0007).

## Transparency principles (never break these)

The app uses only documented user-mode APIs.

It **never**:
- opens a handle to the game's process
- reads or writes another process's memory
- injects code
- installs keyboard hooks
- blocks input
- runs elevated

Game detection uses a process snapshot and the foreground window. `TransparencyTests` fails the build if a forbidden import appears.

Any change to these principles needs an ADR first.

## Branches, pull requests and releases

- `main` is protected. Work on a branch in its own worktree under `.claude/worktrees/`, where the directory mirrors the branch name (`feat/domain` → `feat-domain`).
- Stacked pull requests use `gh stack`.
- CI runs on every pull request, whatever its base.
- Release by pushing a `v<major>.<minor>.<patch>` tag, with `-rc.<n>` for a candidate; only repository admins can. The run ends with a draft, which a person tries and publishes ([docs/releasing](docs/releasing/README.md)). Releases are immutable once published. To fix one, release a new patch version; never re-tag.
- The release's work is in `.github/scripts`, which CI also runs on every pull request, without signing. Test a change to them locally first. `check-install.ps1` installs the app on the PC it runs on, so ask first.
