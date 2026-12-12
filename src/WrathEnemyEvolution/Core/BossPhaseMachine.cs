using System;
using System.Collections.Generic;

namespace WrathEnemyEvolution.Core
{
    public enum BossDeathProtectionMode
    {
        PhaseDeathBreaker = 0,
        PureVanillaInstantDeath = 1
    }

    public enum BossId
    {
        None = 0,
        WaterElemental = 1,
        Blightmaw = 2,
        HundredFaces = 3,
        PlayfulDarkness = 4,
        StauntonVane = 5,
        MinaghoDrezen = 6,
        Jeslyn,
        Xanthir,
        Hepzamirah,
        Baphomet,
        Deskari,
        Khorramzadeh,
        Areelu,
        Mephistopheles,
        MarketNabasu,
        Melazmera,
        PatheticQuasit,
        Alderpash,
        Areshkagal
    }

    public enum BossActionEffectKind
    {
        None = 0,
        FrostTideTelegraph = 1,
        DevourMawTelegraph = 2,
        ArcaneCoreChargeShield = 3,
        ShadowHuntPounce = 4,
        FallenOathSurge = 5,
        AbyssalDespairSurge = 6,
        Swarm,
        WarCry,
        SoulDrain,
        Labyrinth,
        Storm,
        Rift,
        Hellfire,
        ShadowBreath,
        Mischief,
        RuneSeal,
        Mirage,
        FinalTide
    }

    public enum BossCounterplayKind
    {
        None = 0,
        SteamArmorMeltOnFire = 1,
        CoreOverloadOnElectricity = 2
    }

    public sealed class BossPhaseDefinition
    {
        public string PhaseId { get; set; }
        public float ThresholdPercent { get; set; }
        public bool CleansesSoftCc { get; set; }
        public float ShieldDurationSeconds { get; set; }
        public BossActionEffectKind EffectKind { get; set; }
        public float TelegraphDelaySeconds { get; set; } = 2.5f;
        public float TelegraphRadiusMeters { get; set; } = 4.5f;
        public string BarkCn { get; set; }
        public string BarkEn { get; set; }
        public Tactic? BonusTactic { get; set; }
    }

    public sealed class BossEncounterDefinition
    {
        public BossId BossId { get; set; }
        public string DisplayNameCn { get; set; }
        public string DisplayNameEn { get; set; }
        public bool AllowDifficultyStatScaling { get; set; } = true;
        public bool AllowInPrologueWithToggle { get; set; }
        public BossId PartnerBossId { get; set; }
        public BossCounterplayKind CounterplayKind { get; set; }
        public float CounterplayIcdSeconds { get; set; } = 12.0f;
        public bool StorySensitive { get; set; }
        public bool AllowGraze { get; set; }
        public IReadOnlyList<BossPhaseDefinition> Phases { get; set; } = Array.Empty<BossPhaseDefinition>();
    }

    public sealed class BossRuntimeState
    {
        public string UnitId { get; set; }
        public BossId BossId { get; set; }
        public HashSet<string> TriggeredPhaseIds { get; } = new HashSet<string>(StringComparer.Ordinal);
        public int DeathBreakerCount { get; set; }
        public float LastDeathBreakerSeconds { get; set; } = -999f;
        public float LastCounterplaySeconds { get; set; } = -999f;
        internal int? SwarmEnergy;
    }

    public sealed class DeathBreakerResult
    {
        public bool Intercepted { get; set; }
        public BossPhaseDefinition ForcedPhase { get; set; }
        public bool BlockedByIcdOnly { get; set; }
        public int TargetHpAfterBreak { get; set; }
        public int BacklashDamage { get; set; }
        public bool StripShieldAndDr { get; set; }
        public int AcPenalty { get; set; }
        public float AcPenaltyDurationSeconds { get; set; }
        public bool InterruptCast { get; set; }
        public int SavePenalty { get; set; }
        public int NextProgressiveSaveBonus { get; set; }
    }

    /// <summary>
    /// Pure-logic Boss multi-phase state machine implementing:
    /// - Strictly non-reentrant phase transitions
    /// - Redline C / P0-1 Phase Death-Breaker (breaks shield + strips DR + -4 AC for 2r + cast interrupt,
    ///   NEVER lowers saves, enforces 6s phase-break ICD and progressive +4 Death/CC save per broken phase)
    /// - Positive counterplay hooks and capped CR/5 boss damage-on-miss.
    /// </summary>
    public static class BossPhaseMachine
    {
        public const float PhaseBreakIcdSeconds = 6.0f;
        public const int ProgressiveSaveBonusPerBreak = 4;
        public const int PhaseBreakerAcPenalty = -4;
        public const float PhaseBreakerExposedSeconds = 12.0f;
        public const float HuntDuration = 6f;

        public static float HuntScore(float distance, float hpRatio) =>
            distance * (2f - Math.Min(1f, Math.Max(0f, hpRatio)));

        public static float HuntWeight(float now, float startedAt, bool marked)
        {
            return !marked && now >= startedAt && now < startedAt + HuntDuration ? 0.35f : 1f;
        }

        public static bool CanGuardHunt(float distance, bool visible, bool summon) =>
            !summon && visible && distance >= 0f && distance <= 3f;

        public static bool TryScatterSwarm(BossRuntimeState state, int energyType)
        {
            if (state.BossId != BossId.Xanthir)
                return false;
            state.SwarmEnergy ??= energyType;
            return state.SwarmEnergy != energyType;
        }

        public static bool IsCounterplayActive(BossEncounterDefinition definition, BossRuntimeState state, float now) =>
            definition.CounterplayKind != BossCounterplayKind.None && now >= state.LastCounterplaySeconds
            && now - state.LastCounterplaySeconds < Math.Max(0.5f, definition.CounterplayIcdSeconds);

        // Rebuild access from the encounter ledger without replaying transition effects.
        public static Tactic? AvailableBonus(BossEncounterDefinition definition, BossRuntimeState state,
            float now, bool smallParty)
        {
            if (smallParty || definition.StorySensitive || definition.AllowInPrologueWithToggle
                || state.TriggeredPhaseIds.Count == 0 || IsCounterplayActive(definition, state, now))
                return null;
            for (int i = 0; i < definition.Phases.Count; i++)
            {
                var phase = definition.Phases[i];
                if (phase.BonusTactic.HasValue && state.TriggeredPhaseIds.Contains(phase.PhaseId))
                    return phase.BonusTactic;
            }
            return null;
        }

        public static int GuardCount(BossId id, bool enabled, bool smallParty)
        {
            return enabled && !smallParty && (id == BossId.Blightmaw || id == BossId.Mephistopheles) ? 2 : 0;
        }

        public static bool IsEncounterEnabled(BossEncounterDefinition definition, SafetyGatePhase gate,
            bool enableTrial, bool enableStoryBosses)
        {
            if (definition == null)
                return false;
            if (definition.AllowInPrologueWithToggle)
                return enableTrial;
            return gate == SafetyGatePhase.ActiveFull && (!definition.StorySensitive || enableStoryBosses);
        }

        public static bool InsideTelegraph(float x, float y, float z, float radius, float? forwardX, float? forwardZ)
        {
            float distanceSquared = x * x + z * z;
            if (!(radius > 0 && radius < float.PositiveInfinity && Math.Abs(y) <= 2f && distanceSquared <= radius * radius))
                return false;
            if (!forwardX.HasValue || !forwardZ.HasValue)
                return true;

            // 90-degree cone matching the fixed telegraph, even if the source turns.
            float dot = x * forwardX.Value + z * forwardZ.Value;
            return dot >= 0 && 2 * dot * dot >= distanceSquared;
        }

        public static bool IsFinalPhase(BossEncounterDefinition definition, BossRuntimeState state) =>
            NextPhase(definition, state) == null;

        internal static BossPhaseDefinition NextPhase(BossEncounterDefinition definition, BossRuntimeState state)
        {
            if (definition?.Phases == null || state == null)
                return null;

            for (int i = 0; i < definition.Phases.Count; i++)
            {
                var p = definition.Phases[i];
                if (p != null && !state.TriggeredPhaseIds.Contains(p.PhaseId))
                    return p;
            }
            return null;
        }

        public static int GetProgressiveDeathCcSaveBonus(BossRuntimeState state)
        {
            if (state == null || state.DeathBreakerCount <= 0)
                return 0;
            return state.DeathBreakerCount * ProgressiveSaveBonusPerBreak;
        }

        public static BossPhaseDefinition EvaluateHpTransition(
            BossEncounterDefinition definition,
            BossRuntimeState state,
            float hpRatio)
        {
            if (definition == null || definition.Phases == null || state == null || hpRatio <= 0f
                || definition.PartnerBossId != BossId.None)
                return null;

            for (int i = 0; i < definition.Phases.Count; i++)
            {
                var phase = definition.Phases[i];
                if (phase == null || state.TriggeredPhaseIds.Contains(phase.PhaseId))
                    continue;

                if (hpRatio <= phase.ThresholdPercent / 100f)
                {
                    state.TriggeredPhaseIds.Add(phase.PhaseId);
                    return phase;
                }
            }

            return null;
        }

        public static BossPhaseDefinition EvaluatePartnerTrigger(
            BossEncounterDefinition definition,
            BossRuntimeState state,
            float partnerHpRatio = 0f)
        {
            if (definition == null || definition.Phases == null || state == null || definition.PartnerBossId == BossId.None)
                return null;

            for (int i = 0; i < definition.Phases.Count; i++)
            {
                var phase = definition.Phases[i];
                if (phase == null || state.TriggeredPhaseIds.Contains(phase.PhaseId) || partnerHpRatio > phase.ThresholdPercent / 100f)
                    continue;

                state.TriggeredPhaseIds.Add(phase.PhaseId);
                return phase;
            }

            return null;
        }

        public static DeathBreakerResult EvaluateDeathBreaker(
            BossEncounterDefinition definition,
            BossRuntimeState state,
            BossDeathProtectionMode mode,
            float currentSeconds,
            int currentHp,
            int maxHp)
        {
            if (mode != BossDeathProtectionMode.PhaseDeathBreaker
                || definition == null
                || definition.StorySensitive
                || definition.PartnerBossId != BossId.None
                || currentHp <= 0 || maxHp <= 0
                || !(NextPhase(definition, state) is BossPhaseDefinition nextPhase))
            {
                return new DeathBreakerResult { Intercepted = false };
            }

            int thresholdHp = Math.Max(1, (int)(maxHp * (nextPhase.ThresholdPercent / 100.0)));

            // Prevent single-round multi-phase skipping via rapid quickened/multicast instant-death spells
            if ((currentSeconds - state.LastDeathBreakerSeconds) < PhaseBreakIcdSeconds)
            {
                int rawBacklash = Math.Min(150, Math.Max(15, (int)(maxHp * 0.15f)));
                int safeBacklash = Math.Min(rawBacklash, Math.Max(0, currentHp - thresholdHp - 1));
                return new DeathBreakerResult
                {
                    Intercepted = true,
                    BlockedByIcdOnly = true,
                    TargetHpAfterBreak = currentHp - safeBacklash,
                    BacklashDamage = safeBacklash,
                    SavePenalty = 0,
                    NextProgressiveSaveBonus = GetProgressiveDeathCcSaveBonus(state)
                };
            }

            state.TriggeredPhaseIds.Add(nextPhase.PhaseId);
            state.DeathBreakerCount++;
            state.LastDeathBreakerSeconds = currentSeconds;

            int targetHp = Math.Min(currentHp, thresholdHp);

            return new DeathBreakerResult
            {
                Intercepted = true,
                ForcedPhase = nextPhase,
                BlockedByIcdOnly = false,
                TargetHpAfterBreak = targetHp,
                BacklashDamage = currentHp - targetHp,
                StripShieldAndDr = true,
                AcPenalty = PhaseBreakerAcPenalty,
                AcPenaltyDurationSeconds = PhaseBreakerExposedSeconds,
                InterruptCast = true,
                SavePenalty = 0,
                NextProgressiveSaveBonus = GetProgressiveDeathCcSaveBonus(state)
            };
        }

        public static bool TryTriggerCounterplay(
            BossEncounterDefinition definition,
            BossRuntimeState state,
            BossCounterplayKind incomingKind,
            float currentSeconds)
        {
            if (definition == null || state == null || incomingKind == BossCounterplayKind.None)
                return false;

            if (definition.CounterplayKind != incomingKind)
                return false;

            if (IsCounterplayActive(definition, state, currentSeconds))
                return false;

            state.LastCounterplaySeconds = currentSeconds;
            return true;
        }

        public static int ComputeBossDamageOnMiss(
            int cr,
            bool isBoss,
            bool enabled,
            bool negatedByConcealmentOrMirrorImage)
        {
            if (!enabled || !isBoss || cr < 12 || negatedByConcealmentOrMirrorImage)
                return 0;

            return Math.Max(1, cr / 5);
        }
    }
}
