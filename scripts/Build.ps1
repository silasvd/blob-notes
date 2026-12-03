[CmdletBinding()]
param(
    [ValidateSet('Debug', 'Release')]
    [string]$Configuration = 'Release',
    [string]$Version
)

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent

$arguments = @('build', (Join-Path $root 'BlobNotes.slnx'), '--configuration', $Configuration)
if ($Version) {
    if ($Version -notmatch '^\d+\.\d+\.\d+(?:-[0-9A-Za-z-]+(?:\.[0-9A-Za-z-]+)*)?$') {
        throw "Version must use SemVer (for example 1.2.3): $Version"
    }
    $arguments += "-p:Version=$Version"
}

dotnet @arguments
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
