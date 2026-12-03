[CmdletBinding()]
param(
    [ValidateSet('Debug', 'Release')]
    [string]$Configuration = 'Release',
    [string]$NotesFolder
)

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
if (-not $NotesFolder) {
    $NotesFolder = Join-Path $root 'samples\Notes'
}
$notes = (Resolve-Path -LiteralPath $NotesFolder).Path
if (-not (Test-Path -LiteralPath $notes -PathType Container)) {
    throw "Not a notes directory: $notes"
}

$project = Join-Path $root 'tests\BlobNotes.Checks\BlobNotes.Checks.csproj'
dotnet build $project --configuration $Configuration
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

$reports = Join-Path $root 'artifacts\test-results'
New-Item -ItemType Directory -Force -Path $reports | Out-Null
$runner = Join-Path $root "tests\BlobNotes.Checks\bin\$Configuration\net10.0-windows\BlobNotes.Checks.dll"

dotnet $runner --selftest (Join-Path $reports 'selftest.txt')
if ($LASTEXITCODE -ne 0) {
    Get-Content -LiteralPath (Join-Path $reports 'selftest.txt')
    throw 'Self-tests failed.'
}
Get-Content -LiteralPath (Join-Path $reports 'selftest.txt')

dotnet $runner --roundtrip $notes (Join-Path $reports 'roundtrip.txt')
if ($LASTEXITCODE -ne 0) {
    Get-Content -LiteralPath (Join-Path $reports 'roundtrip.txt')
    throw 'Markdown roundtrip failed.'
}
Get-Content -LiteralPath (Join-Path $reports 'roundtrip.txt')
