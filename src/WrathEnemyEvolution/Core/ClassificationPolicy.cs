using System;

namespace WrathEnemyEvolution.Core
{
    public enum UnitTier
    {
        Minion = 0,
        Elite = 1,
        Boss = 2
    }

    public enum RoleArchetype
    {
        MeleeVanguard = 0,
        SkirmisherAssassin = 1,
        RangedSniper = 2,
        ArcaneController = 3,
        DivineSupport = 4,
        CommanderBoss = 5
    }

    public enum CrBand
    {
        Low = 0,
        Mid = 1,
        High = 2,
        MythicEndgame = 3
    }

    public sealed class UnitClassificationInput
    {
        public int Cr { get; set; }
        public int MaxHp { get; set; }
        public bool IsBossOrUnique { get; set; }
        public bool HasArcaneSpellbook { get; set; }
        public bool HasDivineSpellbook { get; set; }
        public bool PrimaryRanged { get; set; }
        public bool HasSneakOrHighMobility { get; set; }
        public bool HasLeadershipOrCommanderTag { get; set; }
        public bool IsMythicDemonCommon { get; set; }

        public void ObserveSpellbook(int maxSpellLevel, bool arcane, bool alchemist)
        {
            // Four-level spellbooks supplement martial classes. Alchemical extracts are not divine spells.
            if (maxSpellLevel >= 0 && maxSpellLevel <= 4)
                return;
            if (arcane || alchemist)
                HasArcaneSpellbook = true;
            else
                HasDivineSpellbook = true;
        }
    }

    public sealed class UnitClassificationResult
    {
        public UnitClassificationResult(UnitTier tier, RoleArchetype archetype, CrBand crBand)
        {
            Tier = tier;
            Archetype = archetype;
            CrBand = crBand;
        }

        public UnitTier Tier { get; }
        public RoleArchetype Archetype { get; }
        public CrBand CrBand { get; }
    }

    /// <summary>
    /// Classifies enemy units into tier, tactical archetype, and CR band without promoting
    /// wholesale late-game Mythic demons to Boss/Elite on Mythic tag alone.
    /// </summary>
    public static class ClassificationPolicy
    {
        public static CrBand ResolveCrBand(int cr)
        {
            if (cr < 6)
                return CrBand.Low;
            if (cr <= 12)
                return CrBand.Mid;
            if (cr <= 19)
                return CrBand.High;
            return CrBand.MythicEndgame;
        }

        public static UnitClassificationResult Classify(UnitClassificationInput input)
        {
            if (input == null)
                throw new ArgumentNullException(nameof(input));

            var crBand = ResolveCrBand(input.Cr);
            var tier = ResolveTier(input);
            var archetype = ResolveArchetype(input, tier);

            return new UnitClassificationResult(tier, archetype, crBand);
        }

        private static UnitTier ResolveTier(UnitClassificationInput input)
        {
            if (input.IsBossOrUnique)
                return UnitTier.Boss;

            // Wholesale Mythic demons (IsMythicDemonCommon) stay Minion at base unless
            // dynamic encounter promotion elevates specific individuals in M2.
            if (input.IsMythicDemonCommon)
                return UnitTier.Minion;

            if (input.HasLeadershipOrCommanderTag && input.Cr >= 8)
                return UnitTier.Elite;

            return UnitTier.Minion;
        }

        private static RoleArchetype ResolveArchetype(UnitClassificationInput input, UnitTier tier)
        {
            if (tier == UnitTier.Boss && input.HasLeadershipOrCommanderTag)
                return RoleArchetype.CommanderBoss;

            if (input.HasDivineSpellbook)
                return RoleArchetype.DivineSupport;

            if (input.HasArcaneSpellbook)
                return RoleArchetype.ArcaneController;

            if (input.HasLeadershipOrCommanderTag)
                return RoleArchetype.CommanderBoss;

            if (input.PrimaryRanged)
                return RoleArchetype.RangedSniper;

            if (input.HasSneakOrHighMobility)
                return RoleArchetype.SkirmisherAssassin;

            return RoleArchetype.MeleeVanguard;
        }
    }
}
