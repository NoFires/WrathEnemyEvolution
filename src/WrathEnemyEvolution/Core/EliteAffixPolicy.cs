using System;
using System.Collections.Generic;

namespace WrathEnemyEvolution.Core
{
    public enum RaceTraitId
    {
        AbyssalBloodlust = 0,
        FanaticSacrifice = 1,
        GraveChill = 2,
        OverloadCircuit = 3,
        RunicResonance = 4,
        ApexTrample = 5
    }

    public enum UniversalAffixId
    {
        FortifiedBarrier = 0,
        BloodRage = 1,
        WarCry = 2,
        AdaptiveCarapace = 3,
        SpellCounter = 4,
        DeathEmbers = 5,
        AbyssalPainLink = 6,
        SpellbreakerFocus = 7
    }

    public sealed class EliteLoadout
    {
        public EliteLoadout(RaceTraitId raceTrait, UniversalAffixId affix, bool grantMentalResilience)
        {
            RaceTrait = raceTrait;
            Affix = affix;
            GrantMentalResilience = grantMentalResilience;
        }

        public RaceTraitId RaceTrait { get; }
        public UniversalAffixId Affix { get; }
        public bool GrantMentalResilience { get; }
    }

    public sealed class ElementDamageMeter
    {
        private readonly Queue<(int Element, int Damage, float Time)> _hits = new Queue<(int, int, float)>();
        private readonly Dictionary<int, int> _total = new Dictionary<int, int>();
        private float _lastSwitch = float.NegativeInfinity;

        public bool TryAdapt(int element, int damage, int maxHp, float now)
        {
            if (damage <= 0 || maxHp <= 0 || now - _lastSwitch < EliteAffixPolicy.AdaptiveCarapaceIcdSeconds)
                return false;

            while (_hits.Count > 0 && now - _hits.Peek().Time >= 6f)
            {
                var hit = _hits.Dequeue();
                _total[hit.Element] -= hit.Damage;
            }
            _hits.Enqueue((element, damage, now));
            _total.TryGetValue(element, out int total);
            _total[element] = total + damage;
            if (!EliteAffixPolicy.CanSwitchAdaptiveCarapace(_total[element], maxHp, now, _lastSwitch))
                return false;
            _hits.Clear();
            _total.Clear();
            _lastSwitch = now;
            return true;
        }
    }

    internal sealed class EliteZoneTimer
    {
        public const float Windup = 2.5f;
        public float TriggerAt { get; }
        private readonly float _expires;
        private float _nextHit;
        public bool Trample { get; }
        public bool Finished { get; private set; }
        public bool Burning => !Trample && !Finished && _nextHit > TriggerAt;
        public float TimeLeft(float now) => Finished ? 0f : Math.Max(0f, (Burning ? _expires : TriggerAt) - now);

        public EliteZoneTimer(float now, bool trample)
        {
            Trample = trample;
            TriggerAt = now + Windup;
            _nextHit = TriggerAt;
            _expires = _nextHit + 6f;
        }

        public bool ShouldHit(float now, bool canTrample)
        {
            if (Finished || now >= _expires || (Trample && !canTrample))
            {
                Finished = true;
                return false;
            }
            if (now < _nextHit)
                return false;
            Finished = Trample;
            _nextHit = now + 2f;
            return true;
        }
    }

    public static class EliteAffixPolicy
    {
        public const float FortifiedBarrierHpThreshold = 0.60f;
        public const float LowHpBurstThreshold = 0.35f;
        public const int MaxBloodRageStacks = 6;
        public const float BloodRageIcdSeconds = 0.9f;
        public const float AdaptiveCarapaceThresholdRatio = 0.03f;
        public const float AdaptiveCarapaceIcdSeconds = 3.0f;
        public const float SpellCounterIcdSeconds = 6.0f;
        public const float SpellbreakerIcdSeconds = 6.0f;
        public const float WarCryIcdSeconds = 12.0f;
        public const int MaxActiveDeathEmbersCircles = 1;

        public static bool IsTakedown(int hpLeft, int damage) => hpLeft <= 0 && hpLeft + damage > 0;

        public static UniversalAffixId ResolveAvailableAffix(UniversalAffixId chosen, int chapter, bool suppression,
            bool hasLinkPartner = true, bool allowGround = true, ICollection<UniversalAffixId> assigned = null)
        {
            if (chapter <= 1 && chosen != UniversalAffixId.BloodRage)
                chosen = UniversalAffixId.FortifiedBarrier;
            else if (chapter == 2 && chosen >= UniversalAffixId.SpellCounter)
                chosen = UniversalAffixId.AdaptiveCarapace;
            else if (!suppression && chosen == UniversalAffixId.SpellbreakerFocus)
                chosen = UniversalAffixId.SpellCounter;
            else if (!hasLinkPartner && chosen == UniversalAffixId.AbyssalPainLink)
                chosen = UniversalAffixId.FortifiedBarrier;
            else if (!allowGround && chosen == UniversalAffixId.DeathEmbers)
                chosen = UniversalAffixId.BloodRage;

            if (assigned == null || !assigned.Contains(chosen))
                return chosen;

            // Curated duplicates and reinforcements should complement the whole group, not only the last pick.
            if (GetComplementaryPartnerAffix(chosen) is UniversalAffixId partner)
            {
                partner = ResolveAvailableAffix(partner, chapter, suppression, hasLinkPartner, allowGround);
                if (!assigned.Contains(partner))
                    return partner;
            }
            if (!assigned.Contains(UniversalAffixId.FortifiedBarrier))
                return UniversalAffixId.FortifiedBarrier;
            if (!assigned.Contains(UniversalAffixId.BloodRage))
                return UniversalAffixId.BloodRage;
            return chapter >= 2 ? UniversalAffixId.WarCry : chosen;
        }

        public static bool TryBurstBloodRage(float hpRatio, ref bool triggered)
        {
            if (!CanTriggerLowHpTraitBurst(hpRatio, triggered))
                return false;
            triggered = true;
            return true;
        }

        public static EliteLoadout AssignLoadout(
            RaceTraitId raceTrait,
            RoleArchetype archetype,
            int effectiveCr,
            int chapterEstimate,
            int deterministicSeed,
            UniversalAffixId? partnerAffix,
            DifficultyPresetTier tier,
            bool customMentalResilience = false)
        {
            var pool = BuildEligiblePool(archetype, Math.Max(1, chapterEstimate));
            UniversalAffixId chosen = PickAffix(pool, partnerAffix, deterministicSeed);

            bool resilience = ShouldGrantMentalResilience(
                tier,
                effectiveCr,
                isEliteOrBoss: true,
                customMentalResilience);

            return new EliteLoadout(raceTrait, chosen, resilience);
        }

        public static bool ShouldTriggerFortifiedBarrier(float hpRatio, bool alreadyTriggered)
        {
            return !alreadyTriggered && hpRatio > 0f && hpRatio < FortifiedBarrierHpThreshold;
        }

        public static bool CanAddBloodRageStack(int currentStacks, float nowSeconds, float lastStackSeconds)
        {
            return currentStacks < MaxBloodRageStacks && (nowSeconds - lastStackSeconds) >= BloodRageIcdSeconds;
        }

        public static int NextBloodRageRank(int current, float now, float lastStack, bool lowHpBurst)
        {
            if (lowHpBurst)
                return MaxBloodRageStacks;
            return CanAddBloodRageStack(current, now, lastStack) ? current + 1 : current;
        }

        public static bool CanTriggerLowHpTraitBurst(float hpRatio, bool alreadyTriggered)
        {
            return !alreadyTriggered && hpRatio > 0f && hpRatio <= LowHpBurstThreshold;
        }

        public static bool CanSwitchAdaptiveCarapace(int damageDealt, int maxHp, float nowSeconds, float lastSwitchSeconds)
        {
            if (maxHp <= 0 || damageDealt <= 0)
                return false;

            return damageDealt >= maxHp * AdaptiveCarapaceThresholdRatio
                && (nowSeconds - lastSwitchSeconds) >= AdaptiveCarapaceIcdSeconds;
        }

        public static bool CanTriggerSpellCounter(float nowSeconds, float lastTriggerSeconds)
        {
            return (nowSeconds - lastTriggerSeconds) >= SpellCounterIcdSeconds;
        }

        public static bool CanTriggerSpellbreakerFocus(float nowSeconds, float lastTriggerSeconds)
        {
            return (nowSeconds - lastTriggerSeconds) >= SpellbreakerIcdSeconds;
        }

        public static bool CanSpawnDeathEmbersCircle(int activeCirclesInCombat)
        {
            return activeCirclesInCombat < MaxActiveDeathEmbersCircles;
        }

        public static bool ShouldGrantMentalResilience(
            DifficultyPresetTier tier,
            int effectiveCr,
            bool isEliteOrBoss,
            bool customToggle = false)
        {
            if (!isEliteOrBoss || effectiveCr < 12)
                return false;

            if (tier == DifficultyPresetTier.HighPowerMultiMod)
                return true;

            return tier == DifficultyPresetTier.Custom && customToggle;
        }

        private static List<UniversalAffixId> BuildEligiblePool(RoleArchetype archetype, int chapter)
        {
            var pool = new List<UniversalAffixId>(8)
            {
                UniversalAffixId.FortifiedBarrier,
                UniversalAffixId.BloodRage
            };

            if (chapter >= 2)
            {
                pool.Add(UniversalAffixId.WarCry);
                pool.Add(UniversalAffixId.AdaptiveCarapace);
            }

            if (chapter >= 3)
            {
                if (archetype == RoleArchetype.ArcaneController || archetype == RoleArchetype.CommanderBoss)
                    pool.Add(UniversalAffixId.SpellCounter);

                if (archetype == RoleArchetype.DivineSupport || archetype == RoleArchetype.CommanderBoss || archetype == RoleArchetype.ArcaneController)
                    pool.Add(UniversalAffixId.SpellbreakerFocus);

                if (archetype == RoleArchetype.MeleeVanguard || archetype == RoleArchetype.SkirmisherAssassin)
                    pool.Add(UniversalAffixId.DeathEmbers);

                pool.Add(UniversalAffixId.AbyssalPainLink);
            }

            return pool;
        }

        private static UniversalAffixId PickAffix(
            List<UniversalAffixId> pool,
            UniversalAffixId? partnerAffix,
            int seed)
        {
            if (partnerAffix.HasValue)
            {
                UniversalAffixId? complement = GetComplementaryPartnerAffix(partnerAffix.Value);
                if (complement.HasValue && pool.Contains(complement.Value))
                    return complement.Value;
                pool.Remove(partnerAffix.Value);
            }

            int idx = Math.Abs(seed % pool.Count);
            return pool[idx];
        }

        private static UniversalAffixId? GetComplementaryPartnerAffix(UniversalAffixId first)
        {
            switch (first)
            {
                case UniversalAffixId.SpellbreakerFocus:
                    return UniversalAffixId.AbyssalPainLink;
                case UniversalAffixId.AbyssalPainLink:
                    return UniversalAffixId.SpellbreakerFocus;
                case UniversalAffixId.DeathEmbers:
                case UniversalAffixId.WarCry:
                    return UniversalAffixId.BloodRage;
                case UniversalAffixId.BloodRage:
                    return UniversalAffixId.DeathEmbers;
                case UniversalAffixId.AdaptiveCarapace:
                    return UniversalAffixId.SpellCounter;
                case UniversalAffixId.SpellCounter:
                    return UniversalAffixId.AdaptiveCarapace;
                default:
                    return null;
            }
        }
    }
}
