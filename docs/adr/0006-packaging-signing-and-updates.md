# 0006. Packaging, signing and updates

- **Status:** Accepted
- **Date:** 2026-12-12

## Context

The app is for players, not for people who install developer tools. It has to install without administrator rights, keep itself up to date, and show who published it. It carries its own runtime (ADR 0007), so security fixes to .NET reach players only through a new release.

A published release on GitHub can't be changed: the repository has immutable releases turned on. A mistake in one stays there for good.

## Decision

### Packaging

- **Velopack** builds an installer for one user, a portable copy, and the package the app updates itself with. The installer asks for no administrator rights and no choices.
- **The app stays a folder of files, not one large program.** Windows' UI framework has native libraries that a single file would have to unpack to a temporary folder at every start of a new version, which is slower and which virus scanners distrust. Players download one file either way: the installer. In a folder, each file also has a signature of its own.
- **No trimming,** which WPF doesn't support. ReadyToRun code makes the start faster.
- **Data stays outside the install folder** (ADR 0004), so uninstalling keeps the player's quick chats.

An install writes this and nothing else:

| What | Where |
|---|---|
| The app and its updater | `%LOCALAPPDATA%\RocketLeagueQuickChat` |
| A shortcut | The Start menu |
| An entry in Installed apps | `HKCU\Software\Microsoft\Windows\CurrentVersion\Uninstall\RocketLeagueQuickChat` |
| The installer's and the updater's log | `%LOCALAPPDATA%\velopack`, which stays after uninstalling |

### Signing

- **Azure Artifact Signing** signs through GitHub's own identity for the workflow run, so there is no certificate or password to leak. Only the `release` environment is trusted. It takes only `v*` tags, and a person approves each run.
- **Every program in the install folder has a valid signature,** Microsoft's or this project's. Packages from NuGet get this project's: compiling them ahead of time changes the files, which drops the signatures they came with.
- **Every signature has a timestamp.** The certificates last only days, and a signature without one would end with its certificate.

### Updates

- **The app asks GitHub for a newer version 30 seconds after it starts,** unless the player turned that off, and whenever the player chooses **Check now**. It doesn't go on checking while it runs.
- **It never restarts on its own.** A downloaded update is installed when the player chooses **Restart to update**, or the next time the app starts. Windows ends the app at shutdown without an orderly exit, so for most players it's the next start.
- **Exiting doesn't install it.** The updater ends every copy of the app that it finds. A player who exits and starts the app again right away would see it vanish, and it wouldn't come back.
- **A check gives up when nothing arrives for five minutes.** The updater library would wait forever for a connection that went silent.
- **Deleting a release only stops new downloads.** A copy that has downloaded it installs it at its next start, before it checks again. Only a check in between, with **Check now**, deletes an update that isn't on offer any more. What helps the others is a newer version.
- **After an update that couldn't be installed, the old version starts and stays.** It tries again at the next start, not in a loop.
- **Only whole packages, no deltas.** The app checks a downloaded package against the SHA-256 in the release's index. A package that it would put together from a delta isn't checked that way. The app doesn't take deltas even if a release has some. The price is a download of about 80 MB for each update.
- **An installed pre-release updates to newer pre-releases and to stable versions. A stable version only updates to stable ones.**
- **The updater is a separate program, `Update.exe`.** Like other installers, it goes through the running programs to find copies that run from the app's folder, and closes them before it replaces the files.

### Releasing

- **The release scripts run anywhere.** `.github/scripts` holds all the work, and the workflow only calls it. The same scripts run on a developer's PC, and without signing in CI on every pull request.
- **The packages are installed before they're published.** The release run installs the signed installer, checks the signature of every installed file and everything the installer wrote, starts the app, uninstalls it, and checks what's left.
- **The run ends with a draft.** A person installs the app from the draft and then publishes it, or deletes it.
- **A person writes what changed.** GitHub can generate a list, but it names the account behind every change.
- **Each job has only the access it needs.** The job that can sign builds nothing and never starts the app. The job that can write to the repository runs nothing that was built.

## Consequences

- The installer is about 87 MB and the app's folder about 170 MB, most of it .NET and WPF. After an update, its package stays there too, another 80 MB.
- A new publisher has no reputation with Microsoft Defender SmartScreen, so Windows warns about the first downloads. The warning shows the publisher's name.
- Someone with a Velopack log sees the updater's steps there, not in the app's own log.
- `SHA256SUMS.txt` and the index come from the same release as the packages. They show a damaged download. What shows a forged one is the signature.
- The repository is public, so anyone signed in to GitHub can download a run's signed packages for seven days, published or not.
- The app trusts GitHub and this repository's releases for updates. It checks an update's hash, not its signature.
