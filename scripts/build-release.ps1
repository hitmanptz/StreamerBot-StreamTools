param(
    [string]$Configuration = "Release",
    [string]$OutDir = "dist"
)

$ErrorActionPreference = "Stop"

# 1. Validate every module folder has a valid manifest.json
$moduleDirs = Get-ChildItem -Path "src/Modules" -Directory
if ($moduleDirs.Count -eq 0) {
    throw "No module directories found in src/Modules."
}

$manifestSummary = @()
foreach ($dir in $moduleDirs) {
    $manifestPath = Join-Path $dir.FullName "manifest.json"
    if (-not (Test-Path $manifestPath)) {
        throw "Missing manifest.json in module folder: $($dir.Name)"
    }

    $json = Get-Content $manifestPath -Raw | ConvertFrom-Json
    if ([string]::IsNullOrWhiteSpace($json.name) -or
        [string]::IsNullOrWhiteSpace($json.version) -or
        [string]::IsNullOrWhiteSpace($json.author)) {
        throw "Invalid manifest.json in $($dir.Name): 'name', 'version', and 'author' are required."
    }

    $collabs = if ($json.collaborators -and $json.collaborators.Count -gt 0) {
        $json.collaborators -join ", "
    } else {
        "None"
    }
    $manifestSummary += "- **$($json.name)** v$($json.version) by $($json.author) (Collaborators: $collabs)"
}

# 2. Build the main DLL
if (Test-Path $OutDir) {
    Remove-Item -Path $OutDir -Recurse -Force
}
New-Item -ItemType Directory -Force -Path $OutDir | Out-Null

dotnet build "src/StreamTools.csproj" -c $Configuration -o $OutDir
if ($LASTEXITCODE -ne 0) {
    throw "dotnet build failed with exit code $LASTEXITCODE"
}

# Keep only StreamTools.dll in dist/ (Newtonsoft.Json is already provided by Streamer.bot)
Get-ChildItem -Path $OutDir -Exclude "StreamTools.dll" | Remove-Item -Force

# 3. Write module manifest summary and GitHub Release notes
$modulesList = $manifestSummary -join "`n"
$modulesList | Set-Content (Join-Path $OutDir "MODULES.md") -Encoding UTF8

$releaseSections = @(
    "## Included Modules`n`n$modulesList"
)

if (Test-Path "INSTALL.md") {
    $installRaw = Get-Content -Path "INSTALL.md" -Raw -Encoding UTF8
    if (-not [string]::IsNullOrWhiteSpace($installRaw)) {
        $installText = ($installRaw -replace "`r`n", "`n").Trim()
        if ($installText -match '^#{1,2}\s+Install(ation)?\b') {
            $releaseSections += $installText
        } else {
            $releaseSections += "## Install`n`n$installText"
        }
    }
}

if (Test-Path "CHANGES.md") {
    $changesRaw = Get-Content -Path "CHANGES.md" -Raw -Encoding UTF8
    if (-not [string]::IsNullOrWhiteSpace($changesRaw)) {
        $changesText = ($changesRaw -replace "`r`n", "`n").Trim()
        if ($changesText -match '^#{1,2}\s+Changes\b') {
            $releaseSections += $changesText
        } else {
            $releaseSections += "## Changes`n`n$changesText"
        }
    }
}

$releaseSections -join "`n`n" | Set-Content (Join-Path $OutDir "RELEASE_NOTES.md") -Encoding UTF8
Write-Host "Built $OutDir/StreamTools.dll with $($moduleDirs.Count) modules."