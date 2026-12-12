using System;
using System.Collections.Generic;

namespace WrathEnemyEvolution.Core
{
    public sealed class EliteCandidate
    {
        public string UnitId { get; set; }
        public int EffectiveCr { get; set; }
        public RoleArchetype Archetype { get; set; }
        public bool IsNamedMiniBoss { get; set; }
        public bool IsBoss { get; set; }
    }

    public sealed class EncounterPromotionRequest
    {
        public string GroupId { get; set; }
        public int Chapter { get; set; } = 2;
        public IReadOnlyList<EliteCandidate> Candidates { get; set; }
        public float LevelBaseline { get; set; }
        public int ActivePartyCount { get; set; } = 6;
        public int DynamicPromotionChancePercent { get; set; } = 40;
        public int EncountersSinceLastPromotion { get; set; }
        public int PromotionCooldownEncounters { get; set; } = 1;
        public int DeterministicRoll0To99 { get; set; }
        public bool? MediumRollPassed { get; set; }
        public Dictionary<string, RoleArchetype> PriorPromotions { get; } = new Dictionary<string, RoleArchetype>(StringComparer.Ordinal);
    }

    public enum PromotionSkipReason
    {
        None = 0,
        NoCandidates = 1,
        ObsoleteEncounter = 2,
        SmallEncounterNoMiniBoss = 3,
        CooldownOrChanceSkipped = 4
    }

    public sealed class EncounterPromotionResult
    {
        public EncounterPromotionResult(
            PromotionSkipReason skippedReason,
            IReadOnlyList<string> promotedUnitIds,
            bool consumedDynamicRoll)
        {
            SkippedReason = skippedReason;
            PromotedUnitIds = promotedUnitIds;
            ConsumedDynamicRoll = consumedDynamicRoll;
        }

        public PromotionSkipReason SkippedReason { get; }
        public IReadOnlyList<string> PromotedUnitIds { get; }
        public bool ConsumedDynamicRoll { get; }
    }

    /// <summary>
    /// Selects elites independently per CombatGroup:
    /// 1. Uses ΔCR strictly as an obsolete-encounter circuit-breaker (maxCR < LevelBaseline - 2).
    /// 2. Caps elites per CombatGroup (never shared globally).
    /// 3. Applies role-diversity quota (1 Frontline/Commander + 1 Caster/Dispel HVT) so
    ///    high-CR vanilla beasts do not crowd out casters/priests.
    /// 4. Gates medium encounters via probability (40% default) + encounter cooldown.
    /// </summary>
    public static class ElitePromotionPolicy
    {
        public static EncounterPromotionResult Evaluate(EncounterPromotionRequest request)
        {
            if (request == null || request.Candidates == null || request.Candidates.Count == 0)
            {
                return new EncounterPromotionResult(PromotionSkipReason.NoCandidates, Array.Empty<string>(), false);
            }

            var eligible = new List<EliteCandidate>(request.Candidates.Count);
            var seen = new HashSet<string>(StringComparer.Ordinal);
            int maxCr = int.MinValue;

            for (int i = 0; i < request.Candidates.Count; i++)
            {
                var c = request.Candidates[i];
                if (c == null || string.IsNullOrEmpty(c.UnitId) || c.IsBoss || !seen.Add(c.UnitId))
                    continue;

                if (c.EffectiveCr > maxCr)
                    maxCr = c.EffectiveCr;

                eligible.Add(c);
            }

            if (eligible.Count == 0)
            {
                return new EncounterPromotionResult(PromotionSkipReason.NoCandidates, Array.Empty<string>(), false);
            }

            if (maxCr < request.LevelBaseline - 2.0f)
            {
                return new EncounterPromotionResult(PromotionSkipReason.ObsoleteEncounter, Array.Empty<string>(), false);
            }

            bool hasMiniBoss = false;
            for (int i = 0; i < eligible.Count; i++)
            {
                if (eligible[i].IsNamedMiniBoss)
                {
                    hasMiniBoss = true;
                    break;
                }
            }

            int totalCount = eligible.Count;
            int cap;
            bool consumedRoll = false;

            if (request.Chapter <= 1 || totalCount <= 3)
            {
                if (!hasMiniBoss)
                    return new EncounterPromotionResult(PromotionSkipReason.SmallEncounterNoMiniBoss, Array.Empty<string>(), false);
                cap = 1;
            }
            else if (totalCount <= 7)
            {
                if (hasMiniBoss)
                {
                    cap = 1;
                }
                else
                {
                    int chance = Math.Max(0, Math.Min(100, request.DynamicPromotionChancePercent));
                    int roll = Math.Max(0, Math.Min(99, request.DeterministicRoll0To99));
                    bool passed = request.MediumRollPassed ?? (request.EncountersSinceLastPromotion >= request.PromotionCooldownEncounters && roll < chance);
                    if (!passed)
                    {
                        return new EncounterPromotionResult(PromotionSkipReason.CooldownOrChanceSkipped, Array.Empty<string>(), false);
                    }
                    consumedRoll = !request.MediumRollPassed.HasValue;
                    cap = request.ActivePartyCount >= 6 && totalCount >= 6 ? 2 : 1;
                }
            }
            else
            {
                if (request.ActivePartyCount < 4)
                    cap = 1;
                else
                    cap = totalCount >= 12 ? 3 : 2;
            }

            // Dead or converted leaders still occupy their original slot for this combat.
            cap -= request.PriorPromotions.Count;
            if (cap <= 0)
                return new EncounterPromotionResult(PromotionSkipReason.None, Array.Empty<string>(), false);
            eligible.RemoveAll(c => request.PriorPromotions.ContainsKey(c.UnitId));

            // Relative CR band keeps low-level stragglers from winning a specialist slot.
            int specialistFloor = maxCr - Math.Max(4, maxCr / 4);
            eligible.Sort((a, b) =>
            {
                int miniCmp = b.IsNamedMiniBoss.CompareTo(a.IsNamedMiniBoss);
                if (miniCmp != 0) return miniCmp;
                int crCmp = b.EffectiveCr.CompareTo(a.EffectiveCr);
                return crCmp != 0 ? crCmp : string.CompareOrdinal(a.UnitId, b.UnitId);
            });

            var selectedIds = new List<string>(cap);
            bool hasFront = false, hasCaster = false;
            foreach (var role in request.PriorPromotions.Values)
            {
                hasCaster |= IsCasterOrSupport(role);
                hasFront |= IsFrontline(role);
            }
            while (selectedIds.Count < cap && eligible.Count > 0)
            {
                var next = eligible[0];
                if ((selectedIds.Count > 0 || request.PriorPromotions.Count > 0) && (!hasCaster || !hasFront))
                {
                    next = eligible.Find(c => c.EffectiveCr >= specialistFloor && !hasCaster && IsCasterOrSupport(c.Archetype))
                        ?? eligible.Find(c => c.EffectiveCr >= specialistFloor && !hasFront && IsFrontline(c.Archetype))
                        ?? next;
                }
                selectedIds.Add(next.UnitId);
                eligible.Remove(next);
                hasFront |= IsFrontline(next.Archetype);
                hasCaster |= IsCasterOrSupport(next.Archetype);
            }

            return new EncounterPromotionResult(PromotionSkipReason.None, selectedIds, consumedRoll);
        }

        private static bool IsCasterOrSupport(RoleArchetype archetype) =>
            archetype == RoleArchetype.ArcaneController
            || archetype == RoleArchetype.DivineSupport;

        private static bool IsFrontline(RoleArchetype archetype) =>
            archetype == RoleArchetype.MeleeVanguard || archetype == RoleArchetype.CommanderBoss;
    }
}
