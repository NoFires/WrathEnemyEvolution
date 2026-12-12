#requires -Version 7.0
param(
    [ValidateSet("Release", "Debug")]
    [string]$Configuration = "Release",
    [string]$WrathInstallDir
)

$ErrorActionPreference = "Stop"
$RepoRoot = Split-Path -Parent $PSScriptRoot
$ProjPath = Join-Path $RepoRoot "src\WrathEnemyEvolution\WrathEnemyEvolution.csproj"

if (-not $WrathInstallDir) {
    $WrathInstallDir = dotnet msbuild $ProjPath -getProperty:WrathInstallDir -nologo
    if ($LASTEXITCODE -ne 0) { throw "Cannot read WrathInstallDir" }
}
if (-not (Test-Path -LiteralPath (Join-Path $WrathInstallDir "Wrath_Data\Managed\Assembly-CSharp.dll"))) {
    throw "Game assembly missing. Deployment cancelled."
}
if (Get-Process -Name Wrath -ErrorAction SilentlyContinue) {
    throw "Close the game before deployment."
}
& (Join-Path $PSScriptRoot "package-release.ps1") -WrathInstallDir $WrathInstallDir -Configuration $Configuration

$OutDir = Join-Path $RepoRoot "src\WrathEnemyEvolution\bin\$Configuration"
$TargetDir = Join-Path $WrathInstallDir "Mods\WrathEnemyEvolution"
New-Item -ItemType Directory -Force -Path $TargetDir | Out-Null

Copy-Item (Join-Path $OutDir "WrathEnemyEvolution.dll") $TargetDir -Force
Copy-Item (Join-Path $OutDir "Info.json") $TargetDir -Force
Copy-Item (Join-Path $OutDir "THIRD-PARTY-NOTICES.txt") $TargetDir -Force

Write-Host "Deployed WrathEnemyEvolution ($Configuration) -> $TargetDir"
