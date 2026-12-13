<#
.SYNOPSIS
    Installs a release on this PC, checks every installed file and everything else the installer wrote, starts the app, and
    uninstalls it again.

.DESCRIPTION
    Needs a PC without RL Quick Chat, and stops at once when it finds one that has it. The app only gets to see data in a temporary
    folder, so a player's quick chats are never touched.

.PARAMETER Version
    The version the installer should have.

.PARAMETER Setup
    The installer.

.PARAMETER AllowUnsigned
    For a rehearsal without signing: shows the signatures, and accepts missing ones.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)] [string] $Version,
    [Parameter(Mandatory)] [string] $Setup,
    [switch] $AllowUnsigned
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
. "$PSScriptRoot/signatures.ps1"

$Setup = (Resolve-Path $Setup).Path
$install = "$env:LOCALAPPDATA\RocketLeagueQuickChat"
$app = "$install\current\RLQC.exe"
$runKey = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run'
$uninstallKey = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall'
$shortcuts = "$env:APPDATA\Microsoft\Windows\Start Menu\Programs", [Environment]::GetFolderPath('Desktop') | Where-Object { $_ }
$problems = [Collections.Generic.List[string]]::new()

# The names of the programs that start with Windows. A new Windows account has none, and not even the key for them.
function Get-Autostart {
    (Get-Item $runKey -ErrorAction SilentlyContinue)?.Property | Where-Object { $_ }
}

# Everything an installer for one user could reasonably have written to. One line for each thing that is there.
function Get-Footprint {
    foreach ($folder in 'LOCALAPPDATA', 'APPDATA', 'ProgramData', 'ProgramFiles') {
        Get-ChildItem ([Environment]::GetEnvironmentVariable($folder)) -Force -ErrorAction SilentlyContinue |
            ForEach-Object { "%$folder%\$($_.Name)" }
    }

    foreach ($folder in $shortcuts) {
        Get-ChildItem $folder -Recurse -File -ErrorAction SilentlyContinue | ForEach-Object { "Shortcut $($_.Name) in $(Split-Path $folder -Leaf)" }
    }

    Get-Autostart | ForEach-Object { "Starts with Windows: $_" }
    foreach ($hive in 'HKCU:', 'HKLM:') {
        Get-ChildItem "$hive\Software\Microsoft\Windows\CurrentVersion\Uninstall" -ErrorAction SilentlyContinue |
            ForEach-Object { "Installed app $hive $($_.PSChildName)" }
    }

    Get-Service -ErrorAction SilentlyContinue | ForEach-Object { "Service $($_.Name)" }
    Get-ScheduledTask -ErrorAction SilentlyContinue | ForEach-Object { "Scheduled task $($_.TaskPath)$($_.TaskName)" }
}

# Waits for something that another program does. False when it took too long.
function Wait-Until([scriptblock] $Condition, [int] $Seconds) {
    $end = [DateTime]::UtcNow.AddSeconds($Seconds)
    while (-not (& $Condition)) {
        if ([DateTime]::UtcNow -gt $end) {
            return $false
        }

        Start-Sleep -Milliseconds 200
    }

    $true
}

function Invoke-Program([string] $Program, [string[]] $Arguments) {
    $process = Start-Process $Program $Arguments -PassThru
    if (-not $process.WaitForExit(300000)) {
        throw "$Program is still running after five minutes."
    }

    if ($process.ExitCode -ne 0) {
        throw "$Program ended with exit code $($process.ExitCode)."
    }
}

if ((Test-Path $install) -or (Get-Process RLQC -ErrorAction SilentlyContinue)) {
    throw 'RL Quick Chat is already on this PC, or running. This check would replace it.'
}

if ('RLQC' -in @(Get-Autostart)) {
    throw 'A copy of RL Quick Chat already starts with Windows on this PC. This check would take that away.'
}

$running = $null
$data = Join-Path ([IO.Path]::GetTempPath()) "rlqc-install-$([Guid]::NewGuid().ToString('N'))"
try {
    $before = Get-Footprint
    Invoke-Program $Setup '--silent'
    $written = Compare-Object @($before) @(Get-Footprint) | Where-Object SideIndicator -eq '=>' | ForEach-Object InputObject

    Write-Host 'The installer wrote:'
    $written | ForEach-Object { Write-Host "    $_" }
    $expected = @(
        '%LOCALAPPDATA%\RocketLeagueQuickChat'
        'Installed app HKCU: RocketLeagueQuickChat'
        'Shortcut RL Quick Chat.lnk in Programs'
    )
    $expected | Where-Object { $_ -notin $written } | ForEach-Object { $problems.Add("The installer didn't write: $_") }

    # The last one is the installer's own log, which may be there from before.
    $written | Where-Object { $_ -notin $expected -and $_ -ne '%LOCALAPPDATA%\velopack' } |
        ForEach-Object { $problems.Add("The installer also wrote: $_") }

    $entry = Get-ItemProperty "$uninstallKey\RocketLeagueQuickChat"
    Write-Host "Windows lists it as '$($entry.DisplayName)' $($entry.DisplayVersion) by '$($entry.Publisher)'."

    # What the player ends up with, file by file.
    $installer = New-Item -ItemType Directory "$data/installer"
    Copy-Item $Setup $installer
    $publisher = (Get-ProgramSignature $installer).Signer
    $programs = @(Get-ProgramSignature $install)
    Write-SignatureReport 'Installed files' $programs -LogOnly:$AllowUnsigned
    if (-not $AllowUnsigned) {
        Find-SignatureProblem $programs "$publisher" | ForEach-Object { $problems.Add($_) }
    }

    $reported = & $app --version | Out-String
    if ($reported.Trim() -cne $Version) {
        $problems.Add("The app says it's version '$($reported.Trim())'")
    }

    # The app's own log says when it's up: the database and the keyboard work then. Windows may still have refused the tray icon,
    # and the app asks again later.
    $env:RLQC_DATA_FOLDER = "$data/data"
    $running = Start-Process $app '--tray' -PassThru
    $isUp = Wait-Until { $running.HasExited -or ((Test-Path "$data/data/logs/*.log") -and (Select-String "$data/data/logs/*.log" -Pattern '\[5101\]' -Quiet)) } 60
    if (-not $isUp -or $running.HasExited) {
        $problems.Add('The app did not start')
        Get-Content "$data/data/logs/*.log" -ErrorAction SilentlyContinue | ForEach-Object { Write-Host "    $_" }
    }

    if ((Test-Path "$data/data/logs/*.log") -and (Select-String "$data/data/logs/*.log" -Pattern '\[5107\]' -Quiet)) {
        Write-Host "Windows didn't take the tray icon at the first try, so this run says nothing about it."
    }

    # As if the player had turned on Start with Windows. The uninstaller has to take it away, and to close the app.
    if (-not (Test-Path $runKey)) {
        $null = New-Item $runKey -Force
    }

    Set-ItemProperty $runKey RLQC "`"$app`" --tray"
    Invoke-Program "$install\Update.exe" '--uninstall', '--silent'

    # The uninstaller can't delete itself, so a command does that a few seconds later.
    $null = Wait-Until { -not (Test-Path $install) } 30
    $left = Compare-Object @($before) @(Get-Footprint) | Where-Object SideIndicator -eq '=>' | ForEach-Object InputObject
    Write-Host "Left after uninstalling: $($left ? ($left -join ', ') : 'nothing')"
    $left | Where-Object { $_ -ne '%LOCALAPPDATA%\velopack' } | ForEach-Object { $problems.Add("Still there after uninstalling: $_") }
    if (-not $running.HasExited) {
        $problems.Add('The app still runs after uninstalling')
        $running.Kill()
    }

    if (-not (Test-Path "$data/data/quickchat.db")) {
        $problems.Add("The player's data is gone")
    }
}
finally {
    # After a failure halfway. There was no copy before this one, so whatever is there came from here.
    $env:RLQC_DATA_FOLDER = $null
    if ($running -and -not $running.HasExited) {
        $running.Kill()
    }

    if (Test-Path "$install\Update.exe") {
        Start-Process "$install\Update.exe" '--uninstall', '--silent' -Wait
    }

    if ('RLQC' -in @(Get-Autostart)) {
        Remove-ItemProperty $runKey RLQC
    }

    Remove-Item $data -Recurse -Force -ErrorAction SilentlyContinue
}

if ($problems) {
    $problems | ForEach-Object { Write-Host "Problem: $_" }
    throw "The install has $($problems.Count) problem(s)."
}

Write-Host "Installing $Version works: $($programs.Count) programs$($AllowUnsigned ? ', signatures not judged' : ', all validly signed')."
