# Releasing

Pushing a tag makes a release. `v1.2.3` is version 1.2.3, and `v1.2.3-rc.1` is a release candidate for it. There is no version number in the source. [ADR 0006](../adr/0006-packaging-signing-and-updates.md) has the reasons behind all this.

The tag starts [`release.yml`](../../.github/workflows/release.yml), which:

1. checks that the tag is a version and is on `main`;
2. runs CI, and builds the app;
3. waits for a person to approve, then signs and packs it;
4. checks the packages, installs the app, checks the signature of every installed file and what the installer wrote, starts the app, and uninstalls it;
5. puts the files into a **draft** release. Nobody but the maintainers can see it.

**You** install the app from the draft, and publish it. A published release can't be changed or replaced.

## Make a release

1. Check that `main` is green, and go through the parts of the [manual checklist](../testing/manual-checklist.md) that the changes touch. After a change to the packaging, start with a release candidate.
2. Tag `main` and push the tag. Only repository admins can.

   ```powershell
   git switch main; git pull
   git tag -a v1.2.3 -m "RL Quick Chat 1.2.3"
   git push origin v1.2.3
   ```

3. Approve the run in the repository's **Actions** tab when it asks. When its `check` job is done, the run's summary lists every program and who signed it.
4. Open the draft under **Releases**, download `RocketLeagueQuickChat-win-Setup.exe` with a browser, as a player would, and do the checklist's "The installed app". To try the update as well, see [below](#try-it-without-a-release).
5. Write what changed above the first line of the notes, without names. Then choose **Publish release**. Installed copies find it at their next start.
6. Do the checklist's "An update". If something is wrong there, release a new patch version.

Publish versions in order. The app looks only at the ten newest releases, so don't publish a patch for an old version after many newer ones.

## When something goes wrong

**Before publishing, everything can be undone.** No copy of the app finds the version yet.

- **The cause was outside the repository,** such as Azure or the network: choose **Re-run failed jobs**. The tag stays.
- **The cause is in the code or the workflow:** fix it on `main`, then use the same version again. Delete the draft if there is one, then the run and the tag. The run goes because anyone signed in to GitHub can download its packages for seven days, and a copy installed from them wouldn't update to the real release of the same version.

  ```powershell
  gh run list --workflow release.yml
  gh run delete <run-id>
  git push --delete origin v1.2.3
  git tag -d v1.2.3
  ```

**After publishing, release a new patch version.** Deleting a published release doesn't bring its tag name back: GitHub never lets an immutable release's tag be used again. Delete one only if it does harm, and release the patch right away: deleting only stops new downloads. Copies that downloaded it already still install it at their next start, and find the patch 30 seconds later.

## Try it without a release

The scripts need only the .NET SDK and PowerShell 7. Without `-Sign` the packages are for trying out only, and Windows warns about them.

```powershell
dotnet tool restore
./.github/scripts/publish.ps1 -Version 0.0.1-try.1 -Output publish/try/app
./.github/scripts/pack.ps1 -Version 0.0.1-try.1 -App publish/try/app -Output publish/try/packages
./.github/scripts/check-package.ps1 -Version 0.0.1-try.1 -Packages publish/try/packages -AllowUnsigned
```

This installs the app on your PC, starts it with data of its own, and uninstalls it. It refuses if the app is already there:

```powershell
./.github/scripts/check-install.ps1 -Version 0.0.1-try.1 -Setup publish/try/packages/RocketLeagueQuickChat-win-Setup.exe -AllowUnsigned
```

**To try an update,** unpack the portable copy of one version, create a folder `packages` next to its `current`, and put the `-full.nupkg` of a newer version in there. The app installs it at the next start.

## Every month

The app carries its own .NET, so fixes to .NET reach players only through a release.

1. Bump the SDK in `global.json`, and the EF Core and Microsoft.Extensions packages in `Directory.Packages.props`.
2. Merge what Dependabot proposes. The `vpk` tool in `.config/dotnet-tools.json` and the `Velopack` package must have the same version; a test checks it.
3. Release a patch version.

## What to look at when a player's update fails

- The app's own log: **Settings → Data → Log**. The entries from `UpdateCoordinator` say when it checked, what it found, and when it handed over to the updater.
- The updater's log: `%LOCALAPPDATA%\velopack\velopack_RocketLeagueQuickChat.log`. The installer's is `velopack.log` next to it.

Running the newest installer repairs a broken install. The player's data isn't in the install folder, so it stays.

## Set it up once

You need an [Azure Artifact Signing](https://learn.microsoft.com/azure/artifact-signing/) account with a certificate profile, and an app registration in Microsoft Entra ID that has the role **Artifact Signing Certificate Profile Signer** on it.

### 1. The repository

- An environment named `release` (**Settings → Environments**) that takes only tags matching `v*` and has a required reviewer.
- A ruleset for all tags that lets only repository admins create, change or delete them.
- Immutable releases (**Settings → General → Releases**).

### 2. Azure trusts the environment

Ask GitHub what its tokens for this repository look like, because the format depends on the repository:

```powershell
gh api repos/<owner>/<repository>/actions/oidc/customization/sub
```

Add a federated credential to the app registration (**Certificates & secrets → Federated credentials**):

| Field | Value |
|---|---|
| Issuer | `https://token.actions.githubusercontent.com` |
| Subject | `<prefix from above>:environment:release` |
| Audience | `api://AzureADTokenExchange` |

A subject that doesn't match exactly fails the sign-in with `AADSTS700213`, and the message shows the subject that GitHub sent.

### 3. The environment's secrets

| Secret | Value |
|---|---|
| `AZURE_TENANT_ID` | `<tenant-id>` |
| `AZURE_CLIENT_ID` | `<client-id>` of the app registration |
| `AZURE_SIGNING_ENDPOINT` | The signing account's region, such as `https://eus.codesigning.azure.net` |
| `AZURE_SIGNING_ACCOUNT` | The signing account's name |
| `AZURE_SIGNING_PROFILE` | The certificate profile's name |

None of them is a password, but they say whose account it is, so they don't belong in the repository.
