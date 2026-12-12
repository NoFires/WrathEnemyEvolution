#requires -Version 7.0
param(
    [Parameter(Mandatory)][string]$GameAssembly,
    [Parameter(Mandatory)][string]$ModAssembly
)

$ErrorActionPreference = "Stop"

# Resolve the same UMM and Harmony references used by the project. No game startup or patching.
$managed = Split-Path -Parent $GameAssembly
foreach ($file in @("UnityModManager\0Harmony.dll", "UnityModManager\UnityModManager.dll", "Assembly-CSharp.dll",
                    "UnityEngine.CoreModule.dll", "UnityEngine.IMGUIModule.dll")) {
    $null = [Reflection.Assembly]::LoadFrom((Join-Path $managed $file))
}
$mod = [Reflection.Assembly]::Load([IO.File]::ReadAllBytes((Resolve-Path -LiteralPath $ModAssembly).Path))
$types = $mod.GetTypes()

function Test-AssemblyMethods([string]$Path, [hashtable]$Expected) {
    $reader = [System.Reflection.PortableExecutable.PEReader]::new([IO.File]::OpenRead($Path))
    try {
        $metadata = [System.Reflection.Metadata.PEReaderExtensions]::GetMetadataReader($reader)
        $found = @{}
        foreach ($handle in $metadata.TypeDefinitions) {
            $type = $metadata.GetTypeDefinition($handle)
            $name = $metadata.GetString($type.Namespace) + "." + $metadata.GetString($type.Name)
            if (-not $Expected.ContainsKey($name)) { continue }
            foreach ($methodHandle in $type.GetMethods()) {
                $method = $metadata.GetMethodDefinition($methodHandle)
                if ($metadata.GetString($method.Name) -cne $Expected[$name][0]) { continue }
                $params = foreach ($arg in $method.GetParameters()) {
                    $param = $metadata.GetParameter($arg)
                    if ($param.SequenceNumber -gt 0) { $metadata.GetString($param.Name) }
                }
                if ($found.ContainsKey($name) -or ($params -join ",") -cne $Expected[$name][1]) {
                    throw "Unexpected overload or parameters for $name.$($Expected[$name][0])"
                }
                if ($Path -eq $ModAssembly -and (-not $method.Attributes.HasFlag([Reflection.MethodAttributes]::Static) -or
                    ($method.Attributes -band [Reflection.MethodAttributes]::MemberAccessMask) -ne [Reflection.MethodAttributes]::Public)) {
                    throw "UMM entry method must be public static"
                }
                $found[$name] = $true
            }
        }
        foreach ($name in $Expected.Keys) {
            if (-not $found.ContainsKey($name)) { throw "Missing $name.$($Expected[$name][0]) in $Path" }
        }
        if ($Path -eq $ModAssembly) {
            # UnitUseAbility.Init interrupts casts created with only a blueprint and a caster.
            $factConstructor = $false
            $verified = 0
            foreach ($handle in $metadata.MemberReferences) {
                $member = $metadata.GetMemberReference($handle)
                if ($member.Parent.Kind -ne "TypeReference") { continue }
                $parent = $metadata.GetTypeReference([Reflection.Metadata.TypeReferenceHandle]$member.Parent)
                if ($metadata.GetString($parent.Namespace) -match '^(Kingmaker|Unity|HarmonyLib|TurnBased|Owlcat|Pathfinding)') {
                    $token = [Reflection.Metadata.Ecma335.MetadataTokens]::GetToken([Reflection.Metadata.EntityHandle]$handle)
                    $null = $mod.ManifestModule.ResolveMember($token)
                    $verified++
                }
                if ($metadata.GetString($member.Name) -cne ".ctor") { continue }
                if ($metadata.GetString($parent.Name) -cne "AbilityData") { continue }
                $signature = $metadata.GetBlobReader($member.Signature)
                $null = $signature.ReadSignatureHeader()
                $arity = $signature.ReadCompressedInteger()
                $null = $signature.ReadSignatureTypeCode()
                if ($arity -lt 1 -or $signature.ReadSignatureTypeCode() -ne "TypeHandle") { continue }
                $first = $metadata.GetTypeReference([Reflection.Metadata.TypeReferenceHandle]$signature.ReadTypeHandle())
                $source = $metadata.GetString($first.Name)
                if ($arity -eq 2 -and $source -eq "BlueprintAbility") { throw "AbilityData(blueprint, caster) has no active ability fact" }
                if ($arity -eq 1 -and $source -eq "Ability") { $factConstructor = $true }
            }
            if (-not $factConstructor) { throw "Missing AbilityData(Ability) for tactical casts" }
            Write-Host "Resolved $($types.Count) mod types and $verified direct engine and UMM member references"
        } else {
            $targets = @{}
            foreach ($type in $types) {
                foreach ($attr in $type.CustomAttributes) {
                    if ($attr.AttributeType.FullName -ne "HarmonyLib.HarmonyPatch") { continue }
                    $owner = $attr.ConstructorArguments[0].Value.FullName
                    $method = $attr.ConstructorArguments[1].Value
                    if ($targets.ContainsKey($owner) -or -not $Expected.ContainsKey($owner) -or $Expected[$owner][0] -cne $method) {
                        throw "Unexpected Harmony patch on $owner.$method"
                    }
                    $targets[$owner] = $method
                }
            }
            if ($targets.Count -ne $Expected.Count) { throw "Missing Harmony patch attributes" }
        }
        Write-Host "Verified $($found.Count) method bindings in $([IO.Path]::GetFileName($Path))"
    } finally { $reader.Dispose() }
}

Test-AssemblyMethods $GameAssembly @{
    "Kingmaker.Blueprints.JsonSystem.BlueprintsCache" = @("Init", "")
    "Kingmaker.UnitLogic.UnitBrain" = @("RestoreAvailableActions", "")
    "Kingmaker.UnitLogic.CombatAiData" = @("UseAction", "action,cmd")
    "Kingmaker.UnitLogic.Mechanics.Actions.ContextActionKill" = @("RunAction", "")
    "Kingmaker.AI.AiAction" = @("ScoreTarget", "context,debugScope")
    "Kingmaker.AI.AiBrainController" = @("TickBrain", "unit")
    "Kingmaker.EntitySystem.Persistence.SaveManager" = @("SaveRoutine", "saveInfo,forceAuto")
    "Kingmaker.RuleSystem.Rules.RuleDispelMagic" = @("RemoveBuff", "")
}
Test-AssemblyMethods $ModAssembly @{ "WrathEnemyEvolution.Main" = @("Load", "modEntry") }
