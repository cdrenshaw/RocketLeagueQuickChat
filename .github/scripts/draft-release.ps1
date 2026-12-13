<#
.SYNOPSIS
    Puts the checked files of a release into a draft on GitHub. Publishing the draft is a person's step.

.DESCRIPTION
    A published release can't be changed any more, so this never touches one. Drafts that an earlier run left for the same tag are
    replaced. Needs the GitHub CLI, signed in with write access.

.PARAMETER Repository
    As <owner>/<repository>.

.PARAMETER Tag
    The release tag, which has to be on GitHub already.

.PARAMETER Packages
    The folder that pack.ps1 filled.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)] [string] $Repository,
    [Parameter(Mandatory)] [string] $Tag,
    [Parameter(Mandatory)] [string] $Packages
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
$version = $Tag.Substring(1)
$files = @(Get-ChildItem $Packages -File)

function Invoke-GitHub([string[]] $Arguments) {
    $output = gh @Arguments
    if ($LASTEXITCODE -ne 0) {
        throw "gh $($Arguments[0]) $($Arguments[1]) failed with exit code $LASTEXITCODE."
    }

    $output
}

# One line of JSON for each release of this tag. Looking one up by its tag doesn't find drafts.
function Get-Release {
    Invoke-GitHub 'api', '--paginate', "repos/$Repository/releases?per_page=100",
        '--jq', '.[] | {id, tag_name, draft, html_url, assets: [.assets[] | {name, digest}]}' | ConvertFrom-Json | Where-Object tag_name -ceq $Tag
}

foreach ($release in @(Get-Release)) {
    if (-not $release.draft) {
        throw "$Tag is published already. Release a new version instead."
    }

    Write-Host "Deleting the draft that an earlier run left ($($release.id))."
    $null = Invoke-GitHub 'api', '--method', 'DELETE', "repos/$Repository/releases/$($release.id)"
}

# No generated list of changes: GitHub would put account names in it.
$create = @('release', 'create', $Tag) + $files.FullName + @(
    '--repo', $Repository
    '--draft'
    '--verify-tag'
    '--title', "RL Quick Chat $version"
    '--notes-file', "$PSScriptRoot/../release-notes.md"
)
if ($version.Contains('-')) {
    $create += '--prerelease'
}

$null = Invoke-GitHub $create

# A new draft can take a moment to show up in the list.
for ($attempt = 1; ($drafts = @(Get-Release)).Count -eq 0 -and $attempt -le 5; $attempt++) {
    Start-Sleep -Seconds 3
}

if ($drafts.Count -ne 1) {
    throw "There should be one draft for $Tag, but there are $($drafts.Count)."
}

# GitHub works out the hash of what it received.
$sent = $files | ForEach-Object { "$($_.Name) sha256:$((Get-FileHash $_ -Algorithm SHA256).Hash.ToLowerInvariant())" } | Sort-Object
$received = $drafts[0].assets | ForEach-Object { "$($_.name) $($_.digest)" } | Sort-Object
if (Compare-Object $sent @($received)) {
    throw "The draft doesn't have the files that were sent. It has: $($received -join ', ')"
}

$message = "RL Quick Chat $version is a draft now: $($drafts[0].html_url)"
Write-Host $message
if ($env:GITHUB_STEP_SUMMARY) {
    "$message`n`nInstall it from there, say in its notes what changed, then publish the draft or delete it (docs/releasing)." >> $env:GITHUB_STEP_SUMMARY
}
