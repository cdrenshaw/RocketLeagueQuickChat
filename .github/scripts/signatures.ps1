# Reads and judges signatures. For the check-*.ps1 scripts, which run this file with a dot in front.

<#
.SYNOPSIS
    The signature of every program in a folder, libraries included. A program is told by its first two bytes, not by its name.
#>
function Get-ProgramSignature {
    param([Parameter(Mandatory)] [string] $Folder)

    $Folder = (Resolve-Path $Folder).Path
    foreach ($file in Get-ChildItem $Folder -Recurse -File -Force | Sort-Object FullName) {
        $stream = $file.OpenRead()
        try {
            $isProgram = $stream.ReadByte() -eq 0x4D -and $stream.ReadByte() -eq 0x5A
        }
        finally {
            $stream.Dispose()
        }

        if ($isProgram) {
            $signature = Get-AuthenticodeSignature -LiteralPath $file.FullName
            [pscustomobject]@{
                File          = [IO.Path]::GetRelativePath($Folder, $file.FullName)
                Status        = $signature.Status
                Signer        = ${signature}?.SignerCertificate?.Subject
                IsMicrosofts  = ${signature}?.SignerCertificate?.Subject -match '(^|, )O=Microsoft Corporation(,|$)'
                HasTimestamp  = $null -ne $signature.TimeStamperCertificate
            }
        }
    }
}

<#
.SYNOPSIS
    What's wrong with the signatures, one line for each file. Nothing when every program is validly signed and timestamped, by
    Microsoft or by whoever signed the installer.
#>
function Find-SignatureProblem {
    param(
        [Parameter(Mandatory)] [object[]] $Programs,
        [Parameter(Mandatory)] [AllowEmptyString()] [string] $Publisher
    )

    foreach ($program in $Programs) {
        if ($program.Status -ne 'Valid') {
            "$($program.File): $($program.Status)"
        }
        elseif (-not $program.IsMicrosofts -and $program.Signer -cne $Publisher) {
            "$($program.File): signed by someone else than the installer"
        }
        elseif (-not $program.HasTimestamp) {
            "$($program.File): no timestamp, so the signature ends with its certificate"
        }
    }
}

<#
.SYNOPSIS
    Shows who signed what, in the log and in the summary of a GitHub Actions run. It doesn't name the publisher.

.PARAMETER LogOnly
    Leaves the summary alone. For packages that aren't meant to be signed: a release run has those too, from its CI part.
#>
function Write-SignatureReport {
    param(
        [Parameter(Mandatory)] [string] $Title,
        [Parameter(Mandatory)] [object[]] $Programs,
        [switch] $LogOnly
    )

    $groups = $Programs | Group-Object {
        if ($_.Status -ne 'Valid') { 'Not validly signed' } elseif ($_.IsMicrosofts) { 'Signed by Microsoft' } else { 'Signed by this project' }
    } | Sort-Object Name -Descending

    Write-Host "$Title`: $(($groups | ForEach-Object { "$($_.Name): $($_.Count)" }) -join '; ')"
    foreach ($group in $groups | Where-Object Name -ne 'Signed by Microsoft') {
        $group.Group | ForEach-Object { Write-Host "    $($group.Name): $($_.File)" }
    }

    if ($env:GITHUB_STEP_SUMMARY -and -not $LogOnly) {
        @(
            "## $Title"
            foreach ($group in $groups) {
                "<details><summary>$($group.Name): $($group.Count) files</summary>"
                ''
                $group.Group | ForEach-Object { "- ``$($_.File)``" }
                ''
                '</details>'
            }
            ''
        ) | Add-Content $env:GITHUB_STEP_SUMMARY
    }
}
