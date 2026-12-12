#requires -Version 7.0
param([string]$Blueprints, [string]$ModAssembly = "$PSScriptRoot/../src/WrathEnemyEvolution/bin/Release/WrathEnemyEvolution.dll")
$ErrorActionPreference = "Stop"
$src = Join-Path $PSScriptRoot "../src/WrathEnemyEvolution"
if (!$Blueprints) {
    $gameDir = dotnet msbuild "$src/WrathEnemyEvolution.csproj" -getProperty:WrathInstallDir -nologo
    if ($LASTEXITCODE -ne 0) { throw "Cannot read WrathInstallDir" }
    $Blueprints = Join-Path $gameDir "blueprints.zip"
}
$mod = [Reflection.Assembly]::Load([IO.File]::ReadAllBytes((Resolve-Path -LiteralPath $ModAssembly).Path))
$guids = $mod.GetType("WrathEnemyEvolution.Blueprints.VanillaGuids", $true)
$catalog = $mod.GetType("WrathEnemyEvolution.Core.BossCatalog", $true)::Encounters
$machine = $mod.GetType("WrathEnemyEvolution.Core.BossPhaseMachine", $true)
$loadout = $mod.GetType("WrathEnemyEvolution.Core.TacticalLoadout", $true)
$stateType = $mod.GetType("WrathEnemyEvolution.Core.BossRuntimeState", $true)
$registry = Get-Content -Raw -LiteralPath "$src/Blueprints/IconicEncounterRegistry.cs"
$forms = [regex]::Matches($registry, '(?m)^\s*AddBoss\(VanillaGuids\.(\w+),\s*BossId\.(\w+)')
# Independent expectations: tactic, minimum party level, minimum enemy CR.
$gates = @{
    StauntonVane = "DivineSearingLight",7,6; MinaghoDrezen = "ArcaneHoldPerson",7,6; Mephistopheles = "ArcaneFireball",7,6
    HundredFaces = "ArcaneChainLightning",10,13; Khorramzadeh = "ArcaneChainLightning",10,13
    Melazmera = "ArcaneFear",10,13; PatheticQuasit = "DivineCommandGreater",10,13
    Alderpash = "ArcaneIcyPrison",10,13; Areshkagal = "ArcaneHoldMonsterMass",15,20
}

function Read-BossAsset([string]$Guid) {
    if (!$entries[$Guid]) { throw "Missing blueprint $Guid" }
    $reader = [IO.StreamReader]::new($entries[$Guid].Open())
    try { return ($reader.ReadToEnd() | ConvertFrom-Json -AsHashtable).Data }
    finally { $reader.Dispose() }
}

$entries, $brains, $seen, $units = @{}, @{}, @{}, @{}
$checks = $thresholds = 0
$zip = [IO.Compression.ZipFile]::OpenRead((Resolve-Path -LiteralPath $Blueprints).Path)
try {
    # Index only the header of each 2.7 unit/brain asset. Decode JSON only for referenced GUIDs.
    foreach ($entry in $zip.Entries) {
        if ($entry.FullName -notmatch '^(Units|Brain)/.+\.jbp$') { continue }
        $reader = [IO.StreamReader]::new($entry.Open())
        try {
            $null = $reader.ReadLine()
            if ($reader.ReadLine() -match '"AssetId":\s*"([a-f0-9]{32})"') { $entries[$Matches[1]] = $entry }
        } finally { $reader.Dispose() }
    }
    foreach ($form in $forms) {
        $name, $id = $form.Groups[1].Value, $form.Groups[2].Value
        $def = $catalog.get_Item($id)
        $units.Add($guids::$name, $id)
        $unit = Read-BossAsset $guids::$name
        [int]$cr = @($unit.Components | Where-Object { $_.'$type' -match ', Experience$' }).CR
        if ($unit.'$type' -notmatch ', BlueprintUnit$' -or $cr -le 0) { throw "Invalid unit or CR for $name" }
        $brain = $unit.m_Brain -replace '^!bp_', ''
        if (!$brains[$brain]) {
            $ai = Read-BossAsset $brain
            if ($ai.'$type' -notmatch ', BlueprintBrain$' -or !($ai.m_Actions -match '^!bp_[a-f0-9]{32}$')) { throw "No AI actions for $name" }
            $brains[$brain] = $true
        }
        $seen[$id] = $true
        $tactic, $levelMin, $crMin = $gates[$id]
        $state = $stateType::new()
        $state.BossId = $def.BossId
        $trigger = if ($def.PartnerBossId -eq "None") { "EvaluateHpTransition" } else { "EvaluatePartnerTrigger" }
        foreach ($phase in $def.Phases) {
            $hp = $phase.ThresholdPercent / 100
            if ($null -ne $machine::AvailableBonus($def, $state, 0, $false)) { throw "Premature tactic for $name at $hp" }
            if ($machine::$trigger($def, $state, $hp + 0.01) -or $machine::$trigger($def, $state, $hp) -ne $phase -or
                $machine::$trigger($def, $state, $hp)) { throw "Invalid $trigger for $name at $hp" }
            $thresholds++
        }
        foreach ($level in 1..20) {
            $band = $loadout::ResolveBand($level, $cr)
            foreach ($small in $false, $true) {
                $live = if (!$small) { $tactic }
                $expected = if ($live -and $level -ge $levelMin -and $cr -ge $crMin) { $live }
                if ("$($loadout::ReserveBonus($def, $band, $small))" -cne "$expected" -or
                    "$($machine::AvailableBonus($def, $state, 0, $small))" -cne "$live") { throw "Wrong tactic for $name CR $cr level $level small=$small" }
                $checks++
            }
        }
    }
} finally { $zip.Dispose() }
if ($seen.Count -ne 19 -or $brains.Count -ne 22 -or $thresholds -ne 31 -or $checks -ne 1040) { throw "Incomplete boss coverage" }
Write-Host "Verified $($units.Count) forms, $($brains.Count) brains, $($gates.Count) tactic gates, $checks combinations and $thresholds transitions"
