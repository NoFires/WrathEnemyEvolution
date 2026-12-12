#requires -Version 7.0
param(
    [Parameter(Mandatory)][string]$ManagerAssembly,
    [Parameter(Mandatory)][string]$ModAssembly,
    [string]$LegacySettings
)

$ErrorActionPreference = "Stop"
# Exercise the shipped UMM settings type without calling Main.Load or writing settings.
$null = [Reflection.Assembly]::LoadFrom((Resolve-Path -LiteralPath $ManagerAssembly).Path)
$mod = [Reflection.Assembly]::Load([IO.File]::ReadAllBytes((Resolve-Path -LiteralPath $ModAssembly).Path))
$type = $mod.GetType("WrathEnemyEvolution.Settings", $true)
$serializer = [Xml.Serialization.XmlSerializer]::new($type)
$defaults = $serializer.Deserialize([IO.StringReader]::new("<Settings/>"))
if ($defaults.SelectedTier -ne "MechanicsOnly" -or $defaults.EnableStoryBossPhases -or
    $defaults.IgnorePrologueGate -or $defaults.UnlockLevelThreshold -ne 5 -or
    -not $defaults.EnableSmallPartyProtection -or -not $defaults.EnableTempBuffSuppression) {
    throw "Unsafe defaults for new installations"
}

foreach ($invalid in @("NaN", "INF", "-INF", "-1", "0", "99")) {
    $text = "<Settings><FrameBudgetMs>$invalid</FrameBudgetMs><TargetLockSeconds>$invalid</TargetLockSeconds><FleeCooldownSeconds>$invalid</FleeCooldownSeconds></Settings>"
    $settings = $serializer.Deserialize([IO.StringReader]::new($text))
    $settings.ValidateTimers()
    if ($settings.FrameBudgetMs -ne 2.5 -or $settings.TargetLockSeconds -ne 4 -or $settings.FleeCooldownSeconds -ne 8) {
        throw "Unsafe AI timing value accepted: $invalid"
    }
}

function Test-SettingsRoundTrip([string]$Text) {
    $xml = [xml]$Text
    $settings = $serializer.Deserialize([IO.StringReader]::new($Text))
    $settings.ValidateTimers()
    $writer = [IO.StringWriter]::new()
    $serializer.Serialize($writer, $settings)
    $result = [xml]$writer.ToString()
    $fields = $xml.DocumentElement.SelectNodes("*")
    foreach ($field in $fields) {
        $after = $result.DocumentElement.SelectSingleNode($field.Name)
        if ($null -eq $after -or $after.InnerText -cne $field.InnerText) {
            throw "Setting changed during XML round trip: $($field.Name)"
        }
    }
    if (-not $xml.Settings.EnableStoryBossPhases -and $settings.EnableStoryBossPhases) {
        throw "Upgrade silently enabled story encounters"
    }
    Write-Host "Verified $($fields.Count) previous fields, $($result.DocumentElement.SelectNodes('*').Count) current fields"
}

Test-SettingsRoundTrip "<Settings><SelectedTier>HighPowerMultiMod</SelectedTier><Enabled>false</Enabled><UseChineseUi>false</UseChineseUi><FrameBudgetMs>2.5</FrameBudgetMs></Settings>"
Test-SettingsRoundTrip "<Settings><FrameBudgetMs>1</FrameBudgetMs><TargetLockSeconds>5</TargetLockSeconds><FleeCooldownSeconds>6</FleeCooldownSeconds></Settings>"
Test-SettingsRoundTrip "<Settings><FrameBudgetMs>5</FrameBudgetMs><TargetLockSeconds>3</TargetLockSeconds><FleeCooldownSeconds>10</FleeCooldownSeconds></Settings>"
if ($LegacySettings) {
    Test-SettingsRoundTrip ([IO.File]::ReadAllText((Resolve-Path -LiteralPath $LegacySettings).Path))
}
