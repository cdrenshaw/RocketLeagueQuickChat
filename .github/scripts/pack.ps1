<#
.SYNOPSIS
    Packs the built app into the files of a release: the installer, the portable copy, the update package with its index, and the
    checksums.

.PARAMETER Version
    The version the app was built with.

.PARAMETER App
    The folder that publish.ps1 filled.

.PARAMETER Output
    A folder that doesn't exist yet, or is empty.

.PARAMETER Sign
    Signs every program that doesn't have a trusted signature yet, through Azure Artifact Signing. The Azure CLI has to be signed
    in, and AZURE_SIGNING_ENDPOINT, AZURE_SIGNING_ACCOUNT and AZURE_SIGNING_PROFILE have to be set. Without it the files are for
    trying out only.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)] [string] $Version,
    [Parameter(Mandatory)] [string] $App,
    [Parameter(Mandatory)] [string] $Output,
    [switch] $Sign
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
$root = Resolve-Path "$PSScriptRoot/../.."

if (Test-Path "$Output/*") {
    throw "$Output isn't empty."
}

$Output = (New-Item -ItemType Directory -Force $Output).FullName
$App = (Resolve-Path $App).Path

# No deltas: the app checks the hash of a package it downloads whole, but nothing checks one that it puts together from a delta
# (ADR 0006).
$arguments = @(
    'pack'
    '--packId', 'RocketLeagueQuickChat'
    '--packVersion', $Version
    '--packDir', $App
    '--mainExe', 'RLQC.exe'
    '--packTitle', 'RL Quick Chat'
    '--packAuthors', 'RL Quick Chat contributors'
    '--icon', "$root/src/RocketLeagueQuickChat.UI/Assets/app.ico"
    '--runtime', 'win-x64'
    '--channel', 'win'
    '--shortcuts', 'StartMenuRoot'
    '--delta', 'None'
    '--outputDir', $Output
    '--skip-updates'
)

$attempts = 1
$metadata = $null
if ($Sign) {
    # Signing needs the network for every file, and one failure ends the whole run. Nothing is left behind then.
    $attempts = 3
    foreach ($name in 'AZURE_SIGNING_ENDPOINT', 'AZURE_SIGNING_ACCOUNT', 'AZURE_SIGNING_PROFILE') {
        if (-not [Environment]::GetEnvironmentVariable($name)) {
            throw "$name isn't set."
        }
    }

    # Only the Azure CLI's sign-in counts. The signer would otherwise try the others one by one, and end up waiting for a browser.
    # It ignores a name that isn't spelled exactly like this.
    $metadata = Join-Path ([IO.Path]::GetTempPath()) "signing-$([Guid]::NewGuid().ToString('N')).json"
    [ordered]@{
        Endpoint               = $env:AZURE_SIGNING_ENDPOINT
        CodeSigningAccountName = $env:AZURE_SIGNING_ACCOUNT
        CertificateProfileName = $env:AZURE_SIGNING_PROFILE
        ExcludeCredentials     = @(
            'EnvironmentCredential', 'WorkloadIdentityCredential', 'ManagedIdentityCredential', 'SharedTokenCacheCredential'
            'VisualStudioCredential', 'VisualStudioCodeCredential', 'AzurePowerShellCredential', 'AzureDeveloperCliCredential'
            'InteractiveBrowserCredential'
        )
    } | ConvertTo-Json | Set-Content $metadata
    $arguments += '--azureTrustedSignFile', $metadata
}

# The tool is in the repository's manifest, which dotnet looks for from the current folder up.
Push-Location $root
try {
    for ($attempt = 1; ; $attempt++) {
        dotnet vpk @arguments
        if ($LASTEXITCODE -eq 0) {
            break
        }

        if ($attempt -eq $attempts) {
            throw "Packing failed $attempt time(s), the last time with exit code $LASTEXITCODE."
        }

        Write-Warning "Packing failed with exit code $LASTEXITCODE. Trying again in a minute."
        Start-Sleep -Seconds 60
    }
}
finally {
    Pop-Location
    if ($metadata) {
        Remove-Item $metadata
    }
}

# An index for a tool that came before Velopack, and a list for an upload command that isn't used here.
Remove-Item "$Output/RELEASES", "$Output/assets.win.json"

# In the form that sha256sum takes, which is particular about line ends.
$lines = Get-ChildItem $Output -File | Sort-Object Name | ForEach-Object {
    "$((Get-FileHash $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant())  $($_.Name)`n"
}
Set-Content "$Output/SHA256SUMS.txt" (-join $lines) -NoNewline

Write-Host "Packed $Version into $Output."
