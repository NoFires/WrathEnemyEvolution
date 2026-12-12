using System;
using WrathEnemyEvolution.Core;
using Xunit;

namespace WrathEnemyEvolution.Tests
{
    public sealed class ClassificationPolicyTests
    {
        [Fact]
        public void Classify_NullInput_ThrowsArgumentNullException()
        {
            Assert.Throws<ArgumentNullException>(() => ClassificationPolicy.Classify(null));
        }

        [Fact]
        public void Classify_WholesaleMythicDemon_StaysMinionTier_InMythicEndgameBand()
        {
            var input = new UnitClassificationInput
            {
                Cr = 22,
                MaxHp = 520,
                IsBossOrUnique = false,
                IsMythicDemonCommon = true,
                HasLeadershipOrCommanderTag = false
            };

            var result = ClassificationPolicy.Classify(input);

            Assert.Equal(UnitTier.Minion, result.Tier);
            Assert.Equal(CrBand.MythicEndgame, result.CrBand);
            Assert.Equal(RoleArchetype.MeleeVanguard, result.Archetype);
        }

        [Fact]
        public void Classify_UniqueBossWithLeadership_BecomesBossCommander()
        {
            var input = new UnitClassificationInput
            {
                Cr = 25,
                MaxHp = 2400,
                IsBossOrUnique = true,
                HasLeadershipOrCommanderTag = true,
                HasArcaneSpellbook = true,
                IsMythicDemonCommon = true
            };

            var result = ClassificationPolicy.Classify(input);

            Assert.Equal(UnitTier.Boss, result.Tier);
            Assert.Equal(RoleArchetype.CommanderBoss, result.Archetype);
            Assert.Equal(CrBand.MythicEndgame, result.CrBand);
        }

        [Theory]
        [InlineData(false, false, false, false, false, RoleArchetype.MeleeVanguard)]
        [InlineData(false, false, false, true, false, RoleArchetype.SkirmisherAssassin)]
        [InlineData(false, false, true, false, false, RoleArchetype.RangedSniper)]
        [InlineData(true, false, false, false, false, RoleArchetype.ArcaneController)]
        [InlineData(false, true, false, false, false, RoleArchetype.DivineSupport)]
        [InlineData(false, false, false, false, true, RoleArchetype.CommanderBoss)]
        public void Classify_AssignsExpectedArchetype(
            bool arcane,
            bool divine,
            bool ranged,
            bool sneak,
            bool commander,
            RoleArchetype expected)
        {
            var input = new UnitClassificationInput
            {
                Cr = 10,
                HasArcaneSpellbook = arcane,
                HasDivineSpellbook = divine,
                PrimaryRanged = ranged,
                HasSneakOrHighMobility = sneak,
                HasLeadershipOrCommanderTag = commander
            };

            var result = ClassificationPolicy.Classify(input);

            Assert.Equal(expected, result.Archetype);
            Assert.Equal(CrBand.Mid, result.CrBand);
        }

        [Theory]
        [InlineData(4, false, false, true, RoleArchetype.RangedSniper)]
        [InlineData(4, false, false, false, RoleArchetype.MeleeVanguard)]
        [InlineData(4, true, false, false, RoleArchetype.MeleeVanguard)]
        [InlineData(6, false, true, true, RoleArchetype.ArcaneController)]
        [InlineData(6, false, false, true, RoleArchetype.DivineSupport)]
        [InlineData(9, true, false, false, RoleArchetype.ArcaneController)]
        public void MartialAndAlchemicalBooksRetainTheirBattlefieldRole(int maxLevel, bool arcane,
            bool alchemist, bool ranged, RoleArchetype expected)
        {
            var input = new UnitClassificationInput { Cr = 12, PrimaryRanged = ranged };
            input.ObserveSpellbook(maxLevel, arcane, alchemist);
            Assert.Equal(expected, ClassificationPolicy.Classify(input).Archetype);
        }

        [Theory]
        [InlineData(1, CrBand.Low)]
        [InlineData(5, CrBand.Low)]
        [InlineData(6, CrBand.Mid)]
        [InlineData(12, CrBand.Mid)]
        [InlineData(13, CrBand.High)]
        [InlineData(19, CrBand.High)]
        [InlineData(20, CrBand.MythicEndgame)]
        [InlineData(30, CrBand.MythicEndgame)]
        public void ResolveCrBand_BucketsBoundariesCorrectly(int cr, CrBand expected)
        {
            Assert.Equal(expected, ClassificationPolicy.ResolveCrBand(cr));
        }
    }
}
