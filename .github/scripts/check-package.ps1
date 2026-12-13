<#
.SYNOPSIS
    Checks the files of a release before anyone gets them, without installing anything.

.PARAMETER Version
    The version they should have.

.PARAMETER Packages
    The folder that pack.ps1 filled.

.PARAMETER AllowUnsigned
    For a rehearsal without signing: shows the signatures, and accepts missing ones.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)] [string] $Version,
    [Parameter(Mandatory)] [string] $Packages,
    [switch] $AllowUnsigned
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
. "$PSScriptRoot/signatures.ps1"
$Packages = (Resolve-Path $Packages).Path
$problems = [Collections.Generic.List[string]]::new()

$setup = 'RocketLeagueQuickChat-win-Setup.exe'
$portable = 'RocketLeagueQuickChat-win-Portable.zip'
$update = "RocketLeagueQuickChat-$Version-full.nupkg"
$index = 'releases.win.json'
$sums = 'SHA256SUMS.txt'

$names = (Get-ChildItem $Packages -File).Name | Sort-Object
$expected = $setup, $portable, $update, $index, $sums | Sort-Object
if (Compare-Object $names $expected) {
    throw "The release should have $($expected -join ', '), but it has $($names -join ', ')."
}

# What the app reads to find an update, and how it knows that a download is complete.
$assets = @((Get-Content "$Packages/$index" -Raw | ConvertFrom-Json).Assets)
$file = Get-Item "$Packages/$update"
if ($assets.Count -ne 1 -or $assets[0].Type -ne 'Full' -or $assets[0].Version -ne $Version -or $assets[0].FileName -ne $update `
        -or $assets[0].Size -ne $file.Length -or $assets[0].SHA256 -ne (Get-FileHash $file -Algorithm SHA256).Hash) {
    $problems.Add("$index doesn't describe $update")
}

foreach ($line in Get-Content "$Packages/$sums") {
    $hash, $name = $line -split '  ', 2
    if ((Get-FileHash "$Packages/$name" -Algorithm SHA256).Hash -ne $hash) {
        $problems.Add("$sums has the wrong hash for $name")
    }
}

$work = Join-Path ([IO.Path]::GetTempPath()) "rlqc-package-$([Guid]::NewGuid().ToString('N'))"
try {
    [IO.Compression.ZipFile]::ExtractToDirectory("$Packages/$portable", "$work/portable")
    [IO.Compression.ZipFile]::ExtractToDirectory("$Packages/$update", "$work/update")

    # The installer carries the update package, so this covers what it installs.
    $installer = New-Item -ItemType Directory "$work/installer"
    Copy-Item "$Packages/$setup" $installer
    $publisher = (Get-ProgramSignature $installer).Signer
    $count = 0
    foreach ($part in @{ Title = 'Installer'; Folder = $installer }, @{ Title = 'Update package'; Folder = "$work/update" },
        @{ Title = 'Portable copy'; Folder = "$work/portable" }) {
        $programs = @(Get-ProgramSignature $part.Folder)
        Write-SignatureReport $part.Title $programs -LogOnly:$AllowUnsigned
        $count += $programs.Count
        if (-not $AllowUnsigned) {
            Find-SignatureProblem $programs "$publisher" | ForEach-Object { $problems.Add("$($part.Title): $_") }
        }
    }

    # Two ways to the same app.
    $app = Get-ChildItem "$work/portable/current" -File | Where-Object Name -ne 'sq.version'
    foreach ($file in $app) {
        $twin = "$work/update/lib/app/$($file.Name)"
        if (-not (Test-Path $twin) -or (Get-FileHash $file).Hash -ne (Get-FileHash $twin).Hash) {
            $problems.Add("$($file.Name) isn't the same in the portable copy and the update package")
        }
    }

    # It has windows, so PowerShell only waits for it when its output goes somewhere.
    $reported = & "$work/portable/current/RLQC.exe" --version | Out-String
    if ($LASTEXITCODE -ne 0 -or $reported.Trim() -cne $Version) {
        $problems.Add("The app says it's version '$($reported.Trim())' (exit code $LASTEXITCODE)")
    }
}
finally {
    Remove-Item $work -Recurse -Force -ErrorAction SilentlyContinue
}

if ($problems) {
    $problems | ForEach-Object { Write-Host "Problem: $_" }
    throw "The package has $($problems.Count) problem(s)."
}

Write-Host "The package of $Version is fine: $count programs$($AllowUnsigned ? ', signatures not judged' : ', all validly signed')."
