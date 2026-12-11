# Security policy

## Reporting a vulnerability

Report it privately: open this repository's **Security** tab and choose **Report a vulnerability**. Please don't open a public issue for a security problem.

A report helps most when it includes the version (Settings → About), what you did, what happened, and what you expected.

## Supported versions

Only the latest release gets fixes. The app updates itself from GitHub Releases, so a fix reaches installed copies with the next release.

## Release integrity

Every release is built by GitHub Actions from a version tag and signed with Azure Artifact Signing. Releases are immutable: once published, a release's files and tag can't change. Check that a download's Authenticode signature is valid before you run it, and compare it with `SHA256SUMS.txt` on the release page.
