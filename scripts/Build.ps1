[CmdletBinding()]
param(
    [ValidateSet('Debug', 'Release')]
    [string]$Configuration = 'Release'
)

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent

dotnet build (Join-Path $root 'BlobNotes.slnx') --configuration $Configuration
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
