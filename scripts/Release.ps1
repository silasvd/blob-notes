[CmdletBinding(SupportsShouldProcess = $true, ConfirmImpact = 'High')]
param(
    [ValidateSet('Prerelease', 'Stable', 'Patch', 'Minor', 'Major')]
    [string]$Bump = 'Prerelease'
)

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
Push-Location $root
try {
    $branch = git branch --show-current
    if ($LASTEXITCODE -ne 0) { throw 'Could not determine the current Git branch.' }
    if ($branch -ne 'main') {
        throw 'Create releases only from main after merging the pull request.'
    }

    git fetch origin --tags
    if ($LASTEXITCODE -ne 0) { throw 'Could not fetch tags from origin.' }

    $head = git rev-parse HEAD
    if ($LASTEXITCODE -ne 0) { throw 'Could not determine the current commit.' }
    $remoteHead = git rev-parse origin/main
    if ($LASTEXITCODE -ne 0) { throw 'Could not determine origin/main.' }
    if ($head -ne $remoteHead) {
        throw 'Update main from origin before creating a release tag.'
    }

    if (-not $WhatIfPreference) {
        $workingTree = git status --porcelain
        if ($LASTEXITCODE -ne 0) { throw 'Could not check the working tree.' }
        if ($workingTree) {
            throw 'Commit or discard working-tree changes before creating a release tag.'
        }
    }

    $versionPattern = '^v(?<major>0|[1-9]\d*)\.(?<minor>0|[1-9]\d*)\.(?<patch>0|[1-9]\d*)(?:-(?<prerelease>[0-9A-Za-z-]+(?:\.[0-9A-Za-z-]+)*))?$'
    $latestTag = git tag --list 'v*' --sort=-version:refname |
        Where-Object { $_ -match $versionPattern } |
        Select-Object -First 1
    if ($LASTEXITCODE -ne 0) { throw 'Could not read existing version tags.' }

    if ($latestTag) {
        $match = [regex]::Match($latestTag, $versionPattern)
        $major = [long]$match.Groups['major'].Value
        $minor = [long]$match.Groups['minor'].Value
        $patch = [long]$match.Groups['patch'].Value
        $prerelease = $match.Groups['prerelease'].Value
    }
    else {
        $major = 0
        $minor = 1
        $patch = 0
        $prerelease = ''
    }

    switch ($Bump) {
        'Prerelease' {
            if ($prerelease) {
                $suffix = [regex]::Match($prerelease, '^(?<label>.+?)(?:\.(?<number>\d+))?$')
                $number = if ($suffix.Groups['number'].Success) {
                    [long]$suffix.Groups['number'].Value + 1
                }
                else {
                    1
                }
                $prerelease = "$($suffix.Groups['label'].Value).$number"
            }
            elseif ($latestTag) {
                $patch++
                $prerelease = 'alpha.1'
            }
            else {
                $prerelease = 'alpha.1'
            }
        }
        'Stable' {
            if (-not $prerelease -and $latestTag) {
                $patch++
            }
            $prerelease = ''
        }
        'Patch' {
            $patch++
            $prerelease = ''
        }
        'Minor' {
            $minor++
            $patch = 0
            $prerelease = ''
        }
        'Major' {
            $major++
            $minor = 0
            $patch = 0
            $prerelease = ''
        }
    }

    $version = "$major.$minor.$patch"
    if ($prerelease) { $version += "-$prerelease" }
    $tag = "v$version"

    if ($latestTag) {
        Write-Host "Latest tag:     $latestTag"
    }
    else {
        Write-Host 'No existing version tags found.'
    }
    Write-Host "Suggested tag:  $tag"
    Write-Host "Version bump:   $Bump"

    if (-not $PSCmdlet.ShouldProcess("origin/$tag", 'Create and push release tag')) {
        return
    }

    git tag -a $tag -m "Release $tag"
    if ($LASTEXITCODE -ne 0) { throw "Could not create tag $tag." }

    git push origin $tag
    if ($LASTEXITCODE -ne 0) {
        throw "Push failed. The local tag remains; retry with: git push origin $tag"
    }

    Write-Host "Pushed $tag. GitHub Actions will build and create the draft release."
}
finally {
    Pop-Location
}
