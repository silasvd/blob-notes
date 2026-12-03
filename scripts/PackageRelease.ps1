[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [string]$Version,
    [ValidateSet('Debug', 'Release')]
    [string]$Configuration = 'Release'
)

$ErrorActionPreference = 'Stop'
if ($Version -notmatch '^\d+\.\d+\.\d+(?:-[0-9A-Za-z-]+(?:\.[0-9A-Za-z-]+)*)?$') {
    throw "Version must use SemVer (for example 0.1.42): $Version"
}

$root = Split-Path $PSScriptRoot -Parent
$publishScript = Join-Path $PSScriptRoot 'Publish.ps1'
& $publishScript -Configuration $Configuration -Version $Version
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

$publishedAssembly = Join-Path $root 'artifacts\publish\win-x64\BlobNotes.dll'
$embeddedVersion = [System.Diagnostics.FileVersionInfo]::GetVersionInfo($publishedAssembly).ProductVersion
if ($embeddedVersion -ne $Version) {
    throw "Published app version '$embeddedVersion' does not match package version '$Version'."
}

$packageOutput = Join-Path $root "artifacts\velopack\$Version"
dotnet vpk pack `
    --packId 'silasvd.BlobNotes' `
    --packVersion $Version `
    --packDir (Join-Path $root 'artifacts\publish\win-x64') `
    --packTitle 'BlobNotes' `
    --packAuthors 'silasvd' `
    --mainExe 'BlobNotes.exe' `
    --runtime 'win-x64' `
    --outputDir $packageOutput
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
