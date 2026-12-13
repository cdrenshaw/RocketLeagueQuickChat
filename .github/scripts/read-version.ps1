<#
.SYNOPSIS
    Reads the version from a release tag, and stops at a tag that isn't one.

.DESCRIPTION
    v1.2.3 is version 1.2.3, and v1.2.3-rc.1 is a release candidate for it. Other suffixes aren't taken: the number has to stand
    alone after the dot, or rc10 would count as older than rc2.

.OUTPUTS
    The version. On GitHub Actions also the step output "version".
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)] [string] $Tag
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

if ($Tag -cnotmatch '^v(?<version>(0|[1-9]\d*)\.(0|[1-9]\d*)\.(0|[1-9]\d*)(-rc\.[1-9]\d*)?)$') {
    throw "The tag $Tag isn't v<major>.<minor>.<patch>, with or without -rc.<number>."
}

if ($env:GITHUB_OUTPUT) {
    "version=$($Matches.version)" >> $env:GITHUB_OUTPUT
}

$Matches.version
