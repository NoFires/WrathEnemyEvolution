using System;
using System.Collections.Generic;

namespace WrathEnemyEvolution.Core
{
    public enum CounterplayTriggerKind
    {
        PainLinkBroken = 0,
        ApexTrampleInterrupted = 1,
        RunicResonanceShattered = 2,
        OverloadCircuitTriggered = 3,
        SpellCounterBaited = 4,
        WarCryCommanderKilled = 5,
        FormationBroken = 6,
        WaterElementalSteamMelt = 7,
        HundredFaceCoreOverload = 8,
        XanthirSwarmDispersed = 9,
        PlayfulDarknessHuntFoiled = 10,
        BossTelegraphInterrupted = 11
    }

    public readonly struct CounterplayPayoffProfile
    {
        public CounterplayPayoffProfile(
            CounterplayTriggerKind trigger,
            bool oneShotPerSource,
            float perSourceIcdSeconds,
            bool appliesEnemyExposed,
            float enemyExposedSeconds,
            bool appliesPartyMomentum,
            float partyMomentumSeconds,
            bool appliesSpellOpening,
            float spellOpeningSeconds,
            bool applyExposedToPartners)
        {
            Trigger = trigger;
            OneShotPerSource = oneShotPerSource;
            PerSourceIcdSeconds = perSourceIcdSeconds;
            AppliesEnemyExposed = appliesEnemyExposed;
            EnemyExposedSeconds = enemyExposedSeconds;
            AppliesPartyMomentum = appliesPartyMomentum;
            PartyMomentumSeconds = partyMomentumSeconds;
            AppliesSpellOpening = appliesSpellOpening;
            SpellOpeningSeconds = spellOpeningSeconds;
            ApplyExposedToPartners = applyExposedToPartners;
        }

        public CounterplayTriggerKind Trigger { get; }
        public bool OneShotPerSource { get; }
        public float PerSourceIcdSeconds { get; }
        public bool AppliesEnemyExposed { get; }
        public float EnemyExposedSeconds { get; }
        public bool AppliesPartyMomentum { get; }
        public float PartyMomentumSeconds { get; }
        public bool AppliesSpellOpening { get; }
        public float SpellOpeningSeconds { get; }
        public bool ApplyExposedToPartners { get; }
    }

    public readonly struct CounterplayPayoffDecision
    {
        public CounterplayPayoffDecision(
            bool accepted,
            CounterplayTriggerKind trigger,
            bool applyEnemyExposed,
            float enemyExposedSeconds,
            bool applyExposedToPartners,
            bool applyPartyMomentum,
            float partyMomentumSeconds,
            bool applySpellOpening,
            float spellOpeningSeconds)
        {
            Accepted = accepted;
            Trigger = trigger;
            ApplyEnemyExposed = applyEnemyExposed;
            EnemyExposedSeconds = enemyExposedSeconds;
            ApplyExposedToPartners = applyExposedToPartners;
            ApplyPartyMomentum = applyPartyMomentum;
            PartyMomentumSeconds = partyMomentumSeconds;
            ApplySpellOpening = applySpellOpening;
            SpellOpeningSeconds = spellOpeningSeconds;
        }

        public bool Accepted { get; }
        public CounterplayTriggerKind Trigger { get; }
        public bool ApplyEnemyExposed { get; }
        public float EnemyExposedSeconds { get; }
        public bool ApplyExposedToPartners { get; }
        public bool ApplyPartyMomentum { get; }
        public float PartyMomentumSeconds { get; }
        public bool ApplySpellOpening { get; }
        public float SpellOpeningSeconds { get; }
    }

    /// <summary>
    /// Pure, engine-free counterplay payoff rules and constants.
    /// Rewards skilled player counterplay with bounded short-lived openings without save/SR/Touch-AC bloat.
    /// </summary>
    public static class CounterplayPayoffPolicy
    {
        public const float PartyMomentumIcdSeconds = 3.0f;
        public const float PartySpellOpeningIcdSeconds = 3.0f;
        public const int TacticalOpeningAttackBonus = 2;
        public const int TacticalOpeningWeaponDamageBonus = 2;
        public const int TacticalOpeningSpellDamageBonusPercent = 10;
        public const int SpellOpeningAttackBonus = 2;
        public const int SpellOpeningSpellDamageBonusPercent = 15;
        public const int CounterplayExposedAcPenalty = -2;
        public const int CounterplayExposedIncomingDamageBonusPercent = 15;

        public static CounterplayPayoffProfile GetProfile(CounterplayTriggerKind trigger)
        {
            return trigger switch
            {
                CounterplayTriggerKind.PainLinkBroken => new CounterplayPayoffProfile(
                    trigger, oneShotPerSource: false, perSourceIcdSeconds: 8f,
                    appliesEnemyExposed: true, enemyExposedSeconds: 6f,
                    appliesPartyMomentum: true, partyMomentumSeconds: 6f,
                    appliesSpellOpening: false, spellOpeningSeconds: 0f,
                    applyExposedToPartners: false),

                CounterplayTriggerKind.ApexTrampleInterrupted => new CounterplayPayoffProfile(
                    trigger, oneShotPerSource: true, perSourceIcdSeconds: 12f,
                    appliesEnemyExposed: true, enemyExposedSeconds: 6f,
                    appliesPartyMomentum: true, partyMomentumSeconds: 6f,
                    appliesSpellOpening: false, spellOpeningSeconds: 0f,
                    applyExposedToPartners: false),

                CounterplayTriggerKind.RunicResonanceShattered => new CounterplayPayoffProfile(
                    trigger, oneShotPerSource: true, perSourceIcdSeconds: 12f,
                    appliesEnemyExposed: true, enemyExposedSeconds: 6f,
                    appliesPartyMomentum: true, partyMomentumSeconds: 6f,
                    appliesSpellOpening: false, spellOpeningSeconds: 0f,
                    applyExposedToPartners: false),

                CounterplayTriggerKind.OverloadCircuitTriggered => new CounterplayPayoffProfile(
                    trigger, oneShotPerSource: false, perSourceIcdSeconds: 10f,
                    appliesEnemyExposed: true, enemyExposedSeconds: 6f,
                    appliesPartyMomentum: true, partyMomentumSeconds: 6f,
                    appliesSpellOpening: false, spellOpeningSeconds: 0f,
                    applyExposedToPartners: false),

                CounterplayTriggerKind.SpellCounterBaited => new CounterplayPayoffProfile(
                    trigger, oneShotPerSource: false, perSourceIcdSeconds: 6f,
                    appliesEnemyExposed: false, enemyExposedSeconds: 0f,
                    appliesPartyMomentum: false, partyMomentumSeconds: 0f,
                    appliesSpellOpening: true, spellOpeningSeconds: 6f,
                    applyExposedToPartners: false),

                CounterplayTriggerKind.WarCryCommanderKilled => new CounterplayPayoffProfile(
                    trigger, oneShotPerSource: true, perSourceIcdSeconds: 12f,
                    appliesEnemyExposed: false, enemyExposedSeconds: 0f,
                    appliesPartyMomentum: true, partyMomentumSeconds: 6f,
                    appliesSpellOpening: false, spellOpeningSeconds: 0f,
                    applyExposedToPartners: false),

                CounterplayTriggerKind.FormationBroken => new CounterplayPayoffProfile(
                    trigger, oneShotPerSource: true, perSourceIcdSeconds: 12f,
                    appliesEnemyExposed: false, enemyExposedSeconds: 6f,
                    appliesPartyMomentum: true, partyMomentumSeconds: 12f,
                    appliesSpellOpening: false, spellOpeningSeconds: 0f,
                    applyExposedToPartners: true),

                CounterplayTriggerKind.WaterElementalSteamMelt => new CounterplayPayoffProfile(
                    trigger, oneShotPerSource: false, perSourceIcdSeconds: 10f,
                    appliesEnemyExposed: true, enemyExposedSeconds: 6f,
                    appliesPartyMomentum: true, partyMomentumSeconds: 6f,
                    appliesSpellOpening: false, spellOpeningSeconds: 0f,
                    applyExposedToPartners: false),

                CounterplayTriggerKind.HundredFaceCoreOverload => new CounterplayPayoffProfile(
                    trigger, oneShotPerSource: false, perSourceIcdSeconds: 10f,
                    appliesEnemyExposed: true, enemyExposedSeconds: 6f,
                    appliesPartyMomentum: true, partyMomentumSeconds: 12f,
                    appliesSpellOpening: false, spellOpeningSeconds: 0f,
                    applyExposedToPartners: false),

                CounterplayTriggerKind.XanthirSwarmDispersed => new CounterplayPayoffProfile(
                    trigger, oneShotPerSource: false, perSourceIcdSeconds: 10f,
                    appliesEnemyExposed: true, enemyExposedSeconds: 12f,
                    appliesPartyMomentum: true, partyMomentumSeconds: 12f,
                    appliesSpellOpening: false, spellOpeningSeconds: 0f,
                    applyExposedToPartners: false),

                CounterplayTriggerKind.PlayfulDarknessHuntFoiled => new CounterplayPayoffProfile(
                    trigger, oneShotPerSource: false, perSourceIcdSeconds: 8f,
                    appliesEnemyExposed: true, enemyExposedSeconds: 12f,
                    appliesPartyMomentum: true, partyMomentumSeconds: 12f,
                    appliesSpellOpening: false, spellOpeningSeconds: 0f,
                    applyExposedToPartners: false),

                CounterplayTriggerKind.BossTelegraphInterrupted => new CounterplayPayoffProfile(
                    trigger, oneShotPerSource: false, perSourceIcdSeconds: 8f,
                    appliesEnemyExposed: true, enemyExposedSeconds: 12f,
                    appliesPartyMomentum: true, partyMomentumSeconds: 12f,
                    appliesSpellOpening: false, spellOpeningSeconds: 0f,
                    applyExposedToPartners: false),

                _ => new CounterplayPayoffProfile(
                    trigger, oneShotPerSource: false, perSourceIcdSeconds: 0f,
                    appliesEnemyExposed: false, enemyExposedSeconds: 0f,
                    appliesPartyMomentum: false, partyMomentumSeconds: 0f,
                    appliesSpellOpening: false, spellOpeningSeconds: 0f,
                    applyExposedToPartners: false)
            };
        }

        public static int ResolveSpellDamageBonusPercent(bool hasTacticalOpening, bool hasSpellOpening)
        {
            if (hasSpellOpening)
                return SpellOpeningSpellDamageBonusPercent;
            if (hasTacticalOpening)
                return TacticalOpeningSpellDamageBonusPercent;
            return 0;
        }

        public static float ResolveIncomingDamageBonusRatio(bool hasCounterplayExposed)
        {
            return hasCounterplayExposed ? CounterplayExposedIncomingDamageBonusPercent / 100f : 0f;
        }

        public static (string Cn, string En) GetTriggerLabel(CounterplayTriggerKind trigger)
        {
            return trigger switch
            {
                CounterplayTriggerKind.PainLinkBroken => ("斩断痛楚链接", "Pain Link Broken"),
                CounterplayTriggerKind.ApexTrampleInterrupted => ("打断领主践踏", "Apex Trample Interrupted"),
                CounterplayTriggerKind.RunicResonanceShattered => ("击碎符文共鸣", "Runic Resonance Shattered"),
                CounterplayTriggerKind.OverloadCircuitTriggered => ("触发回路过载", "Overload Circuit Triggered"),
                CounterplayTriggerKind.SpellCounterBaited => ("骗出法术反制", "Spell Counter Baited"),
                CounterplayTriggerKind.WarCryCommanderKilled => ("击杀战吼指挥官", "War Cry Commander Slain"),
                CounterplayTriggerKind.FormationBroken => ("击破精英阵型", "Elite Formation Broken"),
                CounterplayTriggerKind.WaterElementalSteamMelt => ("蒸汽融甲破防", "Steam Armor Melted"),
                CounterplayTriggerKind.HundredFaceCoreOverload => ("百面核心过载", "Arcane Core Overloaded"),
                CounterplayTriggerKind.XanthirSwarmDispersed => ("驱散赞希尔虫群", "Xanthir Swarm Dispersed"),
                CounterplayTriggerKind.PlayfulDarknessHuntFoiled => ("阻断暗影狩猎", "Shadow Hunt Foiled"),
                CounterplayTriggerKind.BossTelegraphInterrupted => ("打断首领蓄力", "Boss Telegraph Interrupted"),
                _ => ("战术破局", "Tactical Counterplay")
            };
        }

        internal static bool IsDefinedTrigger(CounterplayTriggerKind trigger)
        {
            return trigger >= CounterplayTriggerKind.PainLinkBroken
                && trigger <= CounterplayTriggerKind.BossTelegraphInterrupted;
        }
    }

    public sealed class CounterplayPayoffTracker
    {
        private readonly Dictionary<SourceTriggerKey, float> _lastSourceTriggerSec =
            new Dictionary<SourceTriggerKey, float>();
        private readonly HashSet<SourceTriggerKey> _oneShotFired =
            new HashSet<SourceTriggerKey>();

        private float _lastPartyMomentumSec = float.NegativeInfinity;
        private float _lastSpellOpeningSec = float.NegativeInfinity;

        public int TotalTriggered { get; private set; }
        public CounterplayTriggerKind? LastTrigger { get; private set; }
        public float LastTriggerSeconds { get; private set; } = float.NegativeInfinity;

        public void Reset()
        {
            _lastSourceTriggerSec.Clear();
            _oneShotFired.Clear();
            _lastPartyMomentumSec = float.NegativeInfinity;
            _lastSpellOpeningSec = float.NegativeInfinity;
            TotalTriggered = 0;
            LastTrigger = null;
            LastTriggerSeconds = float.NegativeInfinity;
        }

        public CounterplayPayoffDecision Evaluate(
            CounterplayTriggerKind trigger,
            string sourceId,
            float nowSeconds,
            bool enabled = true,
            bool sourceAlive = true,
            bool hasLivingPartners = false)
        {
            if (!enabled
                || string.IsNullOrWhiteSpace(sourceId)
                || float.IsNaN(nowSeconds)
                || float.IsInfinity(nowSeconds)
                || nowSeconds < 0f
                || !CounterplayPayoffPolicy.IsDefinedTrigger(trigger))
            {
                return Rejected(trigger);
            }

            var profile = CounterplayPayoffPolicy.GetProfile(trigger);
            var key = new SourceTriggerKey(sourceId, trigger);

            if (profile.OneShotPerSource && _oneShotFired.Contains(key))
                return Rejected(trigger);

            if (_lastSourceTriggerSec.TryGetValue(key, out float lastSec)
                && (nowSeconds < lastSec || nowSeconds - lastSec < profile.PerSourceIcdSeconds))
            {
                return Rejected(trigger);
            }

            bool applyExposed = profile.AppliesEnemyExposed && sourceAlive;
            bool applyPartnerExposed = profile.ApplyExposedToPartners && hasLivingPartners;
            bool applyMomentum = profile.AppliesPartyMomentum
                && nowSeconds >= _lastPartyMomentumSec
                && (nowSeconds - _lastPartyMomentumSec >= CounterplayPayoffPolicy.PartyMomentumIcdSeconds);
            bool applySpellOpening = profile.AppliesSpellOpening
                && nowSeconds >= _lastSpellOpeningSec
                && (nowSeconds - _lastSpellOpeningSec >= CounterplayPayoffPolicy.PartySpellOpeningIcdSeconds);

            if (!applyExposed && !applyPartnerExposed && !applyMomentum && !applySpellOpening)
                return Rejected(trigger);

            _lastSourceTriggerSec[key] = nowSeconds;
            if (profile.OneShotPerSource)
                _oneShotFired.Add(key);
            if (applyMomentum)
                _lastPartyMomentumSec = nowSeconds;
            if (applySpellOpening)
                _lastSpellOpeningSec = nowSeconds;

            TotalTriggered++;
            LastTrigger = trigger;
            LastTriggerSeconds = nowSeconds;

            return new CounterplayPayoffDecision(
                accepted: true,
                trigger: trigger,
                applyEnemyExposed: applyExposed,
                enemyExposedSeconds: (applyExposed || applyPartnerExposed) ? profile.EnemyExposedSeconds : 0f,
                applyExposedToPartners: applyPartnerExposed,
                applyPartyMomentum: applyMomentum,
                partyMomentumSeconds: applyMomentum ? profile.PartyMomentumSeconds : 0f,
                applySpellOpening: applySpellOpening,
                spellOpeningSeconds: applySpellOpening ? profile.SpellOpeningSeconds : 0f);
        }

        private static CounterplayPayoffDecision Rejected(CounterplayTriggerKind trigger)
        {
            return new CounterplayPayoffDecision(
                accepted: false,
                trigger: trigger,
                applyEnemyExposed: false,
                enemyExposedSeconds: 0f,
                applyExposedToPartners: false,
                applyPartyMomentum: false,
                partyMomentumSeconds: 0f,
                applySpellOpening: false,
                spellOpeningSeconds: 0f);
        }

        private readonly struct SourceTriggerKey : IEquatable<SourceTriggerKey>
        {
            private readonly string _sourceId;
            private readonly CounterplayTriggerKind _trigger;

            public SourceTriggerKey(string sourceId, CounterplayTriggerKind trigger)
            {
                _sourceId = sourceId;
                _trigger = trigger;
            }

            public bool Equals(SourceTriggerKey other)
            {
                return _trigger == other._trigger
                    && string.Equals(_sourceId, other._sourceId, StringComparison.Ordinal);
            }

            public override bool Equals(object obj)
            {
                return obj is SourceTriggerKey other && Equals(other);
            }

            public override int GetHashCode()
            {
                unchecked
                {
                    int hash = StringComparer.Ordinal.GetHashCode(_sourceId ?? string.Empty);
                    return (hash * 397) ^ (int)_trigger;
                }
            }
        }
    }
}
