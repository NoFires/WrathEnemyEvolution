using UnityModManagerNet;
using WrathEnemyEvolution.Core;

namespace WrathEnemyEvolution
{
    public sealed class Settings : UnityModManager.ModSettings
    {
        public bool Enabled = true;
        public bool UseChineseUi = true;
        public bool EnableT2ActionPacks = true;
        public bool EnableT3AiTargeting = true;
        public bool EnableSmartScoring = true;
        public float TargetLockSeconds = 4f;
        public float FleeCooldownSeconds = 8f;
        public bool EnableSmallPartyProtection = true;
        public bool EnableTacticalMetamagic = true;
        public bool EnableCombatLog = true;
        public bool EnableBarks = true;
        public bool EnableEliteSystem = true;
        public int DynamicPromotionChancePercent = 40;
        public bool EnableTempBuffSuppression = true;
        public bool EnableCasterTacticalFlee = true;
        public bool EnableSquadBlackboard = true;
        public int UnlockLevelThreshold = 5;
        public bool IgnorePrologueGate = false;
        public float FrameBudgetMs = 2.5f;
        public DifficultyPresetTier SelectedTier = DifficultyPresetTier.MechanicsOnly;
        public int CustomHpPercentBonus = 0;
        public int CustomAbBonus = 0;
        public int CustomAcBonus = 0;
        public int CustomDcBonus = 0;
        public int CustomClBonus = 0;
        public bool CustomEnableMentalResilience = false;

        // Boss phases, anti-cheese and iconic encounters
        public bool EnableBossPhaseSystem = true;
        public bool EnablePhaseShields = true;
        public bool EnableBossGuards = true;
        public bool EnableStoryBossPhases = false;
        public bool EnablePrologueWaterElementalTrial = true;
        public BossDeathProtectionMode BossDeathProtectionMode = BossDeathProtectionMode.PhaseDeathBreaker;
        public bool EnableBossDamageOnMiss = true;
        public bool EnableBossElementalPenetration = true;
        public bool EnableIconicEliteTuning = true;
        public bool EnableCounterplayPayoffs = true;
        public bool EnableEliteFormations = true;
        public bool EnableTurnBasedCounterplay = true;
        public bool EnableCombatHud = true;
        public float CombatHudPosX = CombatHudPolicy.DefaultPosX;
        public float CombatHudPosY = CombatHudPolicy.DefaultPosY;

        public bool EnableDebugLogging = false;

        public override void Save(UnityModManager.ModEntry modEntry)
        {
            Save(this, modEntry);
        }

        public static Settings Load(UnityModManager.ModEntry modEntry)
        {
            var settings = Load<Settings>(modEntry) ?? new Settings();
            settings.ValidateTimers();
            return settings;
        }

        public void ValidateTimers()
        {
            // XML accepts NaN and infinities. Only accept values within the UMM slider ranges.
            if (!(FrameBudgetMs >= 1f && FrameBudgetMs <= 5f))
                FrameBudgetMs = 2.5f;
            if (!(TargetLockSeconds >= 3f && TargetLockSeconds <= 5f))
                TargetLockSeconds = 4f;
            if (!(FleeCooldownSeconds >= 6f && FleeCooldownSeconds <= 10f))
                FleeCooldownSeconds = 8f;
            CombatHudPosX = CombatHudPolicy.SanitizeSavedCoordinate(
                CombatHudPosX,
                CombatHudPolicy.DefaultPosX,
                CombatHudPolicy.MaxPosX);
            CombatHudPosY = CombatHudPolicy.SanitizeSavedCoordinate(
                CombatHudPosY,
                CombatHudPolicy.DefaultPosY,
                CombatHudPolicy.MaxPosY);
        }
    }
}
