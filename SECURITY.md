# Security policy

## Reporting a vulnerability

Report it privately: open this repository's **Security** tab and choose **Report a vulnerability**. Please don't open a public issue for a security problem.

A report helps most when it includes the version (Settings → About), what you did, what happened, and what you expected.

## Supported versions

Only the latest release gets fixes. The app updates itself from GitHub Releases, so a fix reaches installed copies with the next release.

## Release integrity

Every release is built by GitHub Actions from a version tag and signed with Azure Artifact Signing. Before it's published, the release run installs it and checks that every program in the install folder is validly signed. Releases are immutable: once published, a release's files and tag can't change.

To check a download, right-click it and look under **Properties → Digital Signatures**, or run:

```powershell
Get-AuthenticodeSignature .\RocketLeagueQuickChat-win-Setup.exe
```

`SHA256SUMS.txt` on the release page shows whether a download is complete. The GitHub CLI can also tell whether a file belongs to a release: `gh release verify-asset <tag> <file> --repo cdrenshaw/RocketLeagueQuickChat`.
