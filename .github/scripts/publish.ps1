<#
.SYNOPSIS
    Builds the app for a release: self-contained, so that a player needs nothing else.

.PARAMETER Version
    Such as 1.2.3 or 1.2.3-rc.1. It's the only place the app gets its version from.

.PARAMETER Output
    A folder that doesn't exist yet, or is empty.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)] [string] $Version,
    [Parameter(Mandatory)] [string] $Output
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
$root = Resolve-Path "$PSScriptRoot/../.."

# What an earlier build left behind would be packed along.
if (Test-Path "$Output/*") {
    throw "$Output isn't empty."
}

dotnet publish "$root/src/RocketLeagueQuickChat.UI" `
    --configuration Release `
    --runtime win-x64 `
    --self-contained `
    --output $Output `
    -p:PublishReadyToRun=true `
    -p:PublishSingleFile=false `
    -p:DebugType=none `
    -p:Version=$Version
if ($LASTEXITCODE -ne 0) {
    throw "dotnet publish failed with exit code $LASTEXITCODE."
}

# A publish doesn't fail over a file that's missing or too many.
$needed = 'RLQC.exe', 'RLQC.dll', 'coreclr.dll', 'hostfxr.dll', 'wpfgfx_cor3.dll', 'e_sqlite3.dll', 'Velopack.dll',
    'LICENSE.txt', 'THIRD-PARTY-NOTICES.txt', 'DOTNET-THIRD-PARTY-NOTICES.txt'
$missing = $needed | Where-Object { -not (Test-Path "$Output/$_" -PathType Leaf) }
if ($missing) {
    throw "The build has no $($missing -join ', ')."
}

$surplus = Get-ChildItem $Output -Recurse | Where-Object { $_.PSIsContainer -or $_.Extension -in '.pdb', '.xml' }
if ($surplus) {
    throw "The build has folders, symbols or API docs that don't belong in it: $($surplus.Name -join ', ')."
}

# Windows has its own .NET on some PCs, and an app that needs it would still seem to work there.
$runtime = (Get-Content "$Output/RLQC.runtimeconfig.json" -Raw | ConvertFrom-Json -AsHashtable).runtimeOptions
if (-not $runtime.ContainsKey('includedFrameworks')) {
    throw 'The build needs a .NET that is already installed.'
}

Write-Host "Built $Version with $((Get-ChildItem $Output -File).Count) files."
