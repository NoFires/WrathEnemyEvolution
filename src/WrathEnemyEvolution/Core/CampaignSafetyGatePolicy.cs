using System;

namespace WrathEnemyEvolution.Core
{
    public enum SafetyGatePhase
    {
        PrologueSilent = 0,
        EarlyGentle = 1,
        ActiveFull = 2
    }

    public sealed class SafetyGateDecision
    {
        public SafetyGateDecision(
            SafetyGatePhase phase,
            bool allowT2ActionPacks,
            bool allowT3Targeting,
            bool allowDynamicElites,
            int maxBacklineDivers,
            bool allowHighTierMetamagic)
        {
            Phase = phase;
            AllowT2ActionPacks = allowT2ActionPacks;
            AllowT3Targeting = allowT3Targeting;
            AllowDynamicElites = allowDynamicElites;
            MaxBacklineDivers = maxBacklineDivers;
            AllowHighTierMetamagic = allowHighTierMetamagic;
        }

        public SafetyGatePhase Phase { get; }
        public bool AllowT2ActionPacks { get; }
        public bool AllowT3Targeting { get; }
        public bool AllowDynamicElites { get; }
        public int MaxBacklineDivers { get; }
        public bool AllowHighTierMetamagic { get; }
    }

    /// <summary>
    /// Enforces early-campaign safety (prologue dormancy up to Lv 2, gentle targeting at Lv 3-4,
    /// and adaptive scaling down when active party size is under 4).
    /// </summary>
    public static class CampaignSafetyGatePolicy
    {
        internal static bool CountsAsParticipant(
            bool present, bool conscious, bool passive, bool ignoredByCombat,
            bool partyInCombat, bool groupInCombat)
        {
            // The engine joins allies one at a time and updates the party flag after the scan.
            return present && conscious && !passive && !ignoredByCombat && (!partyInCombat || groupInCombat);
        }

        public static SafetyGateDecision Evaluate(
            int partyMaxLevel,
            int activePartyCount,
            int unlockLevelThreshold = 5,
            bool ignorePrologueGate = false,
            bool protectSmallParty = true,
            bool inPrologue = false)
        {
            int clampedLevel = Math.Max(1, partyMaxLevel);
            int clampedThreshold = Math.Max(1, unlockLevelThreshold);

            if (activePartyCount <= 0 || ((inPrologue || clampedLevel <= 2) && !ignorePrologueGate))
            {
                return new SafetyGateDecision(
                    SafetyGatePhase.PrologueSilent,
                    allowT2ActionPacks: false,
                    allowT3Targeting: false,
                    allowDynamicElites: false,
                    maxBacklineDivers: 0,
                    allowHighTierMetamagic: false);
            }

            if (clampedLevel < clampedThreshold)
            {
                return new SafetyGateDecision(
                    SafetyGatePhase.EarlyGentle,
                    allowT2ActionPacks: false,
                    allowT3Targeting: true,
                    allowDynamicElites: false,
                    maxBacklineDivers: 0,
                    allowHighTierMetamagic: false);
            }

            bool smallParty = protectSmallParty && activePartyCount < 4;
            return new SafetyGateDecision(
                SafetyGatePhase.ActiveFull,
                allowT2ActionPacks: true,
                allowT3Targeting: true,
                allowDynamicElites: !smallParty,
                maxBacklineDivers: smallParty || clampedLevel <= 6 ? 1 : 2,
                allowHighTierMetamagic: !smallParty && clampedLevel >= 10);
        }
    }
}
