using System;
using System.Collections.Generic;

namespace WrathEnemyEvolution.Core
{
    public enum SquadFormationId
    {
        None = 0,
        SpellbreakerPhalanx = 1,
        ArcaneCabal = 2,
        DecapitationHunt = 3,
        WarbandRampage = 4
    }

    public enum EliteRoleVisualId
    {
        Bulwark = 0,
        Arcane = 1,
        Divine = 2,
        Assassin = 3,
        Sniper = 4,
        Commander = 5
    }

    public readonly struct SquadFormationMember
    {
        public SquadFormationMember(
            string unitId,
            string displayName,
            RoleArchetype role,
            RaceTraitId raceTrait,
            UniversalAffixId affix,
            int effectiveCr,
            bool isAlive = true)
        {
            UnitId = unitId;
            DisplayName = displayName;
            Role = role;
            RaceTrait = raceTrait;
            Affix = affix;
            EffectiveCr = effectiveCr;
            IsAlive = isAlive;
        }

        public string UnitId { get; }
        public string DisplayName { get; }
        public RoleArchetype Role { get; }
        public RaceTraitId RaceTrait { get; }
        public UniversalAffixId Affix { get; }
        public int EffectiveCr { get; }
        public bool IsAlive { get; }
    }

    public sealed class SquadFormationMatch
    {
        public SquadFormationMatch(
            SquadFormationId formation,
            string anchorUnitId,
            string anchorDisplayName,
            IReadOnlyList<string> memberUnitIds,
            string cnName,
            string enName,
            string cnCounterplayHint,
            string enCounterplayHint)
        {
            Formation = formation;
            AnchorUnitId = anchorUnitId;
            AnchorDisplayName = anchorDisplayName;
            MemberUnitIds = memberUnitIds;
            CnName = cnName;
            EnName = enName;
            CnCounterplayHint = cnCounterplayHint;
            EnCounterplayHint = enCounterplayHint;
        }

        public SquadFormationId Formation { get; }
        public string AnchorUnitId { get; }
        public string AnchorDisplayName { get; }
        public IReadOnlyList<string> MemberUnitIds { get; }
        public string CnName { get; }
        public string EnName { get; }
        public string CnCounterplayHint { get; }
        public string EnCounterplayHint { get; }
    }

    /// <summary>
    /// Pure, engine-free squad formation matching, anchor selection, and role visual resolution.
    /// Strict Redline A compliance: synergy grants +1 Attack and +1 Natural Armor AC only (zero Saves/SR/Touch AC).
    /// </summary>
    public static class SquadFormationPolicy
    {
        public const int FormationSynergyAttackBonus = 1;
        public const int FormationSynergyNaturalArmorBonus = 1;

        public static EliteRoleVisualId ResolveRoleVisual(RoleArchetype role)
        {
            return role switch
            {
                RoleArchetype.MeleeVanguard => EliteRoleVisualId.Bulwark,
                RoleArchetype.ArcaneController => EliteRoleVisualId.Arcane,
                RoleArchetype.DivineSupport => EliteRoleVisualId.Divine,
                RoleArchetype.SkirmisherAssassin => EliteRoleVisualId.Assassin,
                RoleArchetype.RangedSniper => EliteRoleVisualId.Sniper,
                RoleArchetype.CommanderBoss => EliteRoleVisualId.Commander,
                _ => EliteRoleVisualId.Bulwark
            };
        }

        public static SquadFormationMatch Evaluate(IReadOnlyList<SquadFormationMember> members, bool enabled = true)
        {
            if (!enabled || members == null)
                return null;

            var living = new List<SquadFormationMember>(members.Count);
            var seenIds = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < members.Count; i++)
            {
                var m = members[i];
                if (!m.IsAlive || string.IsNullOrWhiteSpace(m.UnitId))
                    continue;
                if (seenIds.Add(m.UnitId))
                    living.Add(m);
            }

            if (living.Count < 2)
                return null;

            if (MatchesSpellbreakerPhalanx(living))
                return BuildMatch(SquadFormationId.SpellbreakerPhalanx, living, RankSpellbreakerPhalanxAnchor);

            if (MatchesArcaneCabal(living))
                return BuildMatch(SquadFormationId.ArcaneCabal, living, RankArcaneCabalAnchor);

            if (MatchesDecapitationHunt(living))
                return BuildMatch(SquadFormationId.DecapitationHunt, living, RankDecapitationHuntAnchor);

            if (MatchesWarbandRampage(living))
                return BuildMatch(SquadFormationId.WarbandRampage, living, RankWarbandRampageAnchor);

            return null;
        }

        public static bool ShouldBreakFormation(
            SquadFormationId activeFormation,
            string anchorUnitId,
            string dyingUnitId,
            bool alreadyBroken)
        {
            return activeFormation != SquadFormationId.None
                && !alreadyBroken
                && !string.IsNullOrWhiteSpace(anchorUnitId)
                && string.Equals(anchorUnitId, dyingUnitId, StringComparison.Ordinal);
        }

        private static bool MatchesSpellbreakerPhalanx(List<SquadFormationMember> living)
        {
            for (int i = 0; i < living.Count; i++)
            {
                var a = living[i];
                bool aAntiMagic = a.Affix == UniversalAffixId.SpellbreakerFocus
                    || a.Affix == UniversalAffixId.SpellCounter;
                if (!aAntiMagic)
                    continue;

                for (int j = 0; j < living.Count; j++)
                {
                    if (i == j)
                        continue;

                    var b = living[j];
                    bool bProtector = b.Affix == UniversalAffixId.AbyssalPainLink
                        || b.Affix == UniversalAffixId.FortifiedBarrier
                        || b.Affix == UniversalAffixId.AdaptiveCarapace
                        || b.Role == RoleArchetype.MeleeVanguard
                        || b.Role == RoleArchetype.CommanderBoss;
                    if (bProtector)
                        return true;
                }
            }

            return false;
        }

        private static bool MatchesArcaneCabal(List<SquadFormationMember> living)
        {
            int casterCount = 0;
            int arcaneKitCount = 0;
            for (int i = 0; i < living.Count; i++)
            {
                var m = living[i];
                if (m.Role == RoleArchetype.ArcaneController || m.Role == RoleArchetype.DivineSupport)
                    casterCount++;

                if (m.Affix == UniversalAffixId.SpellCounter
                    || m.Affix == UniversalAffixId.SpellbreakerFocus
                    || m.Affix == UniversalAffixId.AdaptiveCarapace
                    || m.RaceTrait == RaceTraitId.RunicResonance
                    || m.RaceTrait == RaceTraitId.OverloadCircuit)
                {
                    arcaneKitCount++;
                }
            }

            return casterCount >= 2 || (casterCount >= 1 && arcaneKitCount >= 2);
        }

        private static bool MatchesDecapitationHunt(List<SquadFormationMember> living)
        {
            for (int i = 0; i < living.Count; i++)
            {
                var role = living[i].Role;
                if (role == RoleArchetype.SkirmisherAssassin || role == RoleArchetype.RangedSniper)
                    return true;
            }

            return false;
        }

        private static bool MatchesWarbandRampage(List<SquadFormationMember> living)
        {
            int pressureCount = 0;
            int frontlineCount = 0;
            int warbandKitCount = 0;

            for (int i = 0; i < living.Count; i++)
            {
                var m = living[i];
                bool hasPressure = m.Affix == UniversalAffixId.WarCry
                    || m.Affix == UniversalAffixId.BloodRage
                    || m.Affix == UniversalAffixId.DeathEmbers
                    || m.RaceTrait == RaceTraitId.ApexTrample
                    || m.RaceTrait == RaceTraitId.AbyssalBloodlust
                    || m.RaceTrait == RaceTraitId.FanaticSacrifice;

                if (hasPressure)
                    pressureCount++;

                if (m.Role == RoleArchetype.MeleeVanguard || m.Role == RoleArchetype.CommanderBoss)
                    frontlineCount++;

                if (hasPressure || m.Affix == UniversalAffixId.FortifiedBarrier)
                    warbandKitCount++;
            }

            return pressureCount >= 1 && (frontlineCount >= 2 || warbandKitCount >= 2);
        }

        private static int RankSpellbreakerPhalanxAnchor(SquadFormationMember m)
        {
            if (m.Affix == UniversalAffixId.SpellbreakerFocus)
                return 4;
            if (m.Affix == UniversalAffixId.AbyssalPainLink)
                return 3;
            if (m.Affix == UniversalAffixId.SpellCounter)
                return 2;
            if (m.Role == RoleArchetype.CommanderBoss || m.Role == RoleArchetype.MeleeVanguard)
                return 1;
            return 0;
        }

        private static int RankArcaneCabalAnchor(SquadFormationMember m)
        {
            if (m.Affix == UniversalAffixId.SpellCounter)
                return 4;
            if (m.Affix == UniversalAffixId.SpellbreakerFocus)
                return 3;
            if (m.Role == RoleArchetype.ArcaneController)
                return 2;
            if (m.Role == RoleArchetype.DivineSupport)
                return 1;
            return 0;
        }

        private static int RankDecapitationHuntAnchor(SquadFormationMember m)
        {
            if (m.Role == RoleArchetype.SkirmisherAssassin)
                return 4;
            if (m.Role == RoleArchetype.RangedSniper)
                return 3;
            if (m.RaceTrait == RaceTraitId.AbyssalBloodlust)
                return 2;
            if (m.Affix == UniversalAffixId.DeathEmbers)
                return 1;
            return 0;
        }

        private static int RankWarbandRampageAnchor(SquadFormationMember m)
        {
            if (m.Affix == UniversalAffixId.WarCry)
                return 4;
            if (m.Role == RoleArchetype.CommanderBoss)
                return 3;
            if (m.RaceTrait == RaceTraitId.ApexTrample)
                return 2;
            if (m.Affix == UniversalAffixId.BloodRage)
                return 1;
            return 0;
        }

        private static SquadFormationMatch BuildMatch(
            SquadFormationId formation,
            List<SquadFormationMember> living,
            Func<SquadFormationMember, int> rankSelector)
        {
            var anchor = SelectAnchor(living, rankSelector);
            string anchorName = string.IsNullOrWhiteSpace(anchor.DisplayName) ? anchor.UnitId : anchor.DisplayName;

            var memberIds = new string[living.Count];
            for (int i = 0; i < living.Count; i++)
                memberIds[i] = living[i].UnitId;

            string cnName;
            string enName;
            string cnHint;
            string enHint;

            switch (formation)
            {
                case SquadFormationId.SpellbreakerPhalanx:
                    cnName = "铁桶破魔阵";
                    enName = "Spellbreaker Phalanx";
                    cnHint = $"优先集火阵眼「{anchorName}」或先断链/骗反制，击杀阵眼可破阵并令余部破防！";
                    enHint = $"Focus formation anchor [{anchorName}] or sever links / bait counters; slaying the anchor breaks the phalanx and exposes survivors!";
                    break;

                case SquadFormationId.ArcaneCabal:
                    cnName = "双核法术阵";
                    enName = "Arcane Cabal";
                    cnHint = $"先用低环法术骗出反制并优先击杀施法核心「{anchorName}」，击破阵眼将触发全队战术破口！";
                    enHint = $"Bait counters with low-tier spells and eliminate caster anchor [{anchorName}] first to break the cabal and open a party tactical window!";
                    break;

                case SquadFormationId.DecapitationHunt:
                    cnName = "斩首围猎阵";
                    enName = "Decapitation Hunt";
                    cnHint = $"保护后排并优先控杀猎手阵眼「{anchorName}」，击杀后可破阵反打！";
                    enHint = $"Shield your backline and lock down hunter anchor [{anchorName}] first; slaying the anchor breaks the hunt and exposes the squad!";
                    break;

                case SquadFormationId.WarbandRampage:
                    cnName = "狂战压迫阵";
                    enName = "Warband Rampage";
                    cnHint = $"优先击杀战吼/压迫核心「{anchorName}」或打断蓄力，破阵即可夺回战场主动！";
                    enHint = $"Focus warband anchor [{anchorName}] or interrupt its windup to break the rampage and seize momentum!";
                    break;

                default:
                    return null;
            }

            return new SquadFormationMatch(
                formation: formation,
                anchorUnitId: anchor.UnitId,
                anchorDisplayName: anchorName,
                memberUnitIds: Array.AsReadOnly(memberIds),
                cnName: cnName,
                enName: enName,
                cnCounterplayHint: cnHint,
                enCounterplayHint: enHint);
        }

        private static SquadFormationMember SelectAnchor(
            List<SquadFormationMember> living,
            Func<SquadFormationMember, int> rankSelector)
        {
            var best = living[0];
            int bestRank = rankSelector(best);

            for (int i = 1; i < living.Count; i++)
            {
                var candidate = living[i];
                int candidateRank = rankSelector(candidate);
                if (candidateRank > bestRank
                    || (candidateRank == bestRank && candidate.EffectiveCr > best.EffectiveCr)
                    || (candidateRank == bestRank
                        && candidate.EffectiveCr == best.EffectiveCr
                        && StringComparer.Ordinal.Compare(candidate.UnitId, best.UnitId) < 0))
                {
                    best = candidate;
                    bestRank = candidateRank;
                }
            }

            return best;
        }
    }
}
