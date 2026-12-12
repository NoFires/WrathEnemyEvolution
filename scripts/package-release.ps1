#requires -Version 7.0
param(
    [string]$WrathInstallDir,
    [ValidateSet("Debug", "Release")]
    [string]$Configuration = "Release"
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$project = Join-Path $root "src\WrathEnemyEvolution\WrathEnemyEvolution.csproj"
$solution = Join-Path $root "WrathEnemyEvolution.sln"
if (-not $WrathInstallDir) {
    $WrathInstallDir = dotnet msbuild $project -getProperty:WrathInstallDir -nologo
    if ($LASTEXITCODE -ne 0) { throw "Cannot read WrathInstallDir" }
}
$WrathInstallDir = (Resolve-Path -LiteralPath $WrathInstallDir).Path
$bbp = Join-Path $WrathInstallDir "Bundles\blueprints-pack.bbp"
if (-not (Test-Path -LiteralPath $bbp -PathType Leaf)) { throw "Game data missing at $bbp" }

$blueprints = Join-Path $WrathInstallDir "blueprints.zip"
$auditArgs = @("--bbp", $bbp)
if (Test-Path -LiteralPath $blueprints -PathType Leaf) {
    $auditArgs += @("--blueprints", $blueprints)
} else {
    Write-Warning "blueprints.zip unavailable, skipping spell and boss tactic checks"
}
python (Join-Path $PSScriptRoot "audit-wc-guids.py") @auditArgs
if ($LASTEXITCODE -ne 0) { throw "Blueprint audit failed" }

dotnet build $solution -c $Configuration "-p:WrathInstallDir=$WrathInstallDir" --nologo
if ($LASTEXITCODE -ne 0) { throw "Build failed" }
dotnet test (Join-Path $root "tests\WrathEnemyEvolution.Tests") -c $Configuration --no-build --no-restore
if ($LASTEXITCODE -ne 0) { throw "Tests failed" }

$out = Join-Path $root "src\WrathEnemyEvolution\bin\$Configuration"
$info = Get-Content -Raw -Encoding UTF8 -LiteralPath (Join-Path $out "Info.json") | ConvertFrom-Json
if ($info.Id -ne "WrathEnemyEvolution" -or $info.AssemblyName -ne "WrathEnemyEvolution.dll" -or
    $info.EntryMethod -ne "WrathEnemyEvolution.Main.Load") { throw "Invalid UMM manifest" }
$dll = Join-Path $out $info.AssemblyName
& (Join-Path $PSScriptRoot "verify-settings.ps1") -ManagerAssembly (Join-Path $WrathInstallDir "Wrath_Data\Managed\UnityModManager\UnityModManager.dll") -ModAssembly $dll
& (Join-Path $PSScriptRoot "verify-bindings.ps1") -GameAssembly (Join-Path $WrathInstallDir "Wrath_Data\Managed\Assembly-CSharp.dll") -ModAssembly $dll
if (Test-Path -LiteralPath $blueprints -PathType Leaf) {
    & (Join-Path $PSScriptRoot "verify-boss-tactics.ps1") -Blueprints $blueprints -ModAssembly $dll
}
$assembly = [Reflection.AssemblyName]::GetAssemblyName($dll)
if ($assembly.Name -ne $info.Id -or $assembly.Version.ToString(3) -ne $info.Version) {
    throw "Assembly and manifest versions differ"
}

Add-Type -AssemblyName System.IO.Compression.FileSystem
$dist = Join-Path $root "dist"
New-Item -ItemType Directory -Force -Path $dist | Out-Null
$suffix = if ($Configuration -eq "Debug") { "-debug" } else { "" }
$archive = Join-Path $dist "$($info.Id)-$($info.Version)$suffix.zip"
$temp = Join-Path $dist "$([guid]::NewGuid()).tmp"
$files = @("Info.json", $info.AssemblyName, "THIRD-PARTY-NOTICES.txt")
try {
    $zip = [IO.Compression.ZipFile]::Open($temp, "Create")
    try {
        foreach ($file in $files) {
            [IO.Compression.ZipFileExtensions]::CreateEntryFromFile(
                $zip, (Join-Path $out $file), "$($info.Id)/$file") | Out-Null
        }
    } finally { $zip.Dispose() }
    $zip = [IO.Compression.ZipFile]::OpenRead($temp)
    try {
        if ($zip.Entries.Count -ne $files.Count) { throw "Unexpected ZIP contents" }
        foreach ($file in $files) {
            $stream = $zip.GetEntry("$($info.Id)/$file").Open()
            try {
                $hash = (Get-FileHash -InputStream $stream -Algorithm SHA256).Hash
                if ($hash -ne (Get-FileHash -LiteralPath (Join-Path $out $file) -Algorithm SHA256).Hash) {
                    throw "ZIP verification failed for $file"
                }
            } finally { $stream.Dispose() }
        }
    } finally { $zip.Dispose() }
    Move-Item -Force -LiteralPath $temp -Destination $archive
} finally {
    if (Test-Path -LiteralPath $temp) { Remove-Item -LiteralPath $temp }
}
Write-Host "Verified UMM archive $archive"
Write-Host "SHA256 $((Get-FileHash -LiteralPath $archive -Algorithm SHA256).Hash)"
