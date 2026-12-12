using WrathEnemyEvolution.Core;
using Xunit;

namespace WrathEnemyEvolution.Tests
{
    public sealed class RiskAndLearningPolicyTests
    {
        [Fact]
        public void AWeakHitOrImmunityBypassCannotRewriteSharedElementalKnowledge()
        {
            Assert.Null(RiskAndLearningPolicy.EnergyImmunity(false, false, 0));
            Assert.Null(RiskAndLearningPolicy.EnergyImmunity(true, false, 5));
            Assert.True(RiskAndLearningPolicy.EnergyImmunity(false, true, 0));
            Assert.False(RiskAndLearningPolicy.EnergyImmunity(false, false, 5));
        }

        [Fact]
        public void ObservedDefenseAndCurrentSpellDcBeatClassGuesswork()
        {
            float strong = RiskAndLearningPolicy.SaveScore(22, 20);
            float weak = RiskAndLearningPolicy.SaveScore(22, 4);
            Assert.True(strong < RiskAndLearningPolicy.StrongSaveEstimate);
            Assert.True(weak > RiskAndLearningPolicy.WeakSaveEstimate);
            Assert.True(weak > RiskAndLearningPolicy.SaveScore(16, 4));
            Assert.Equal(RiskAndLearningPolicy.SaveScore(20, 8), RiskAndLearningPolicy.SaveScore(22, 10));
        }

        [Fact]
        public void ObservedSaveScoreRespectsNaturalOneAndTwenty()
        {
            Assert.Equal(RiskAndLearningPolicy.SaveScore(20, 18), RiskAndLearningPolicy.SaveScore(20, 100));
            Assert.Equal(RiskAndLearningPolicy.SaveScore(20, 0), RiskAndLearningPolicy.SaveScore(20, -20));
            Assert.InRange(RiskAndLearningPolicy.SaveScore(20, 18), 0.01f, 0.5f);
            Assert.InRange(RiskAndLearningPolicy.SaveScore(20, 0), 0.95f, 1f);
        }

        [Fact]
        public void SuccessfulSpellsDisproveAnOldResistanceStreak()
        {
            var seen = new CombatObservations();
            for (int i = 0; i < 12; i++)
                seen.RecordSpellResistance(true);
            Assert.True(seen.ResistanceWeight(1f) < 0.4f);
            for (int i = 0; i < 3; i++)
                seen.RecordSpellResistance(false);
            Assert.True(seen.ResistanceWeight(1f) > 0.7f);
            Assert.Equal(1f, seen.ResistanceWeight(0f));
        }

        [Fact]
        public void AreaSpellsAvoidFriendlyFireAndEmptyTargets()
        {
            Assert.Equal(0f, RiskAndLearningPolicy.AreaScore(4, 2, true));
            Assert.Equal(0f, RiskAndLearningPolicy.AreaScore(0, 2, false));
            Assert.True(RiskAndLearningPolicy.AreaScore(1, 2, false) < RiskAndLearningPolicy.AreaScore(2, 2, false));
            Assert.Equal(1f, RiskAndLearningPolicy.AreaScore(15, 2, false));
        }

        [Fact]
        public void LearningRollIsStableBetweenCandidateEvaluations()
        {
            const string actor = "cultist";
            const string target = "wizard";
            Assert.False(RiskAndLearningPolicy.HasLearned(actor, target, 0f));
            Assert.True(RiskAndLearningPolicy.HasLearned(actor, target, 1f));
            bool first = RiskAndLearningPolicy.HasLearned(actor, target, 0.5f);
            for (int i = 0; i < 100; i++)
                Assert.Equal(first, RiskAndLearningPolicy.HasLearned(actor, target, 0.5f));
        }

        [Fact]
        public void LearnedDefensesAreIndependentAndCanBeDisproved()
        {
            var seen = new CombatObservations();
            seen.RecordSpellResistance(true);
            seen.RecordSpellResistance(true);
            Assert.False(seen.PhysicalBlocked);
            Assert.False(seen.HasAttackSample);
            Assert.True(seen.ResistanceWeight(0.8f) < seen.ResistanceWeight(0.2f));
            seen.RecordAttack(6, 45);
            Assert.True(seen.HasAttackSample);
            Assert.Equal(0.05f, seen.ExpectedHitChance, 3);
            seen.RecordPhysicalHit(false);
            seen.RecordPhysicalHit(false);
            Assert.True(seen.PhysicalBlocked);
            seen.RecordPhysicalHit(true);
            Assert.False(seen.PhysicalBlocked);
            seen.RecordAttack(40, 10);
            Assert.Equal(0.5f, seen.ExpectedHitChance, 3);
        }

        [Fact]
        public void ThreatDecaysAndCannotGrowWithoutBound()
        {
            var seen = new CombatObservations();
            seen.RecordThreat(50, 100, 4);
            seen.RecordThreat(50, 100, 4);
            Assert.Equal(0.45f, seen.RecentThreat(4), 3);
            Assert.Equal(0.225f, seen.RecentThreat(10), 3);
            Assert.Equal(0f, seen.RecentThreat(20));
        }

        [Fact]
        public void ApproachPenalizesBothTravelAndActualOpportunities()
        {
            float direct = RiskAndLearningPolicy.ApproachWeight(0, 0);
            float distant = RiskAndLearningPolicy.ApproachWeight(12, 0);
            float exposed = RiskAndLearningPolicy.ApproachWeight(12, 2);
            Assert.True(direct > distant && distant > exposed && exposed > 0f);
        }

        [Fact]
        public void ComputeLearnChance_IncreasesWithIntelligenceAndObservations()
        {
            float lowInt1Obs = RiskAndLearningPolicy.ComputeLearnChance(intelligence: 4, observedCount: 1);
            float highInt1Obs = RiskAndLearningPolicy.ComputeLearnChance(intelligence: 20, observedCount: 1);
            float highInt4Obs = RiskAndLearningPolicy.ComputeLearnChance(intelligence: 20, observedCount: 4);

            Assert.True(lowInt1Obs < highInt1Obs);
            Assert.True(highInt1Obs < highInt4Obs);
            Assert.InRange(lowInt1Obs, 0.05f, 0.98f);
            Assert.InRange(highInt4Obs, 0.05f, 0.98f);
        }

        [Theory]
        [InlineData(-20, 30, 0.05f)] // Natural 20 always hits (minimum 5%)
        [InlineData(50, 20, 0.95f)]  // Natural 1 always misses (maximum 95%)
        [InlineData(10, 20, 0.55f)]  // Needs 10+ on d20 => 11/20
        public void ComputeHitProbability_FollowsPf1eD20Bounds(int ab, int ac, float expected)
        {
            float actual = RiskAndLearningPolicy.ComputeHitProbability(ab, ac);
            Assert.Equal(expected, actual, precision: 2);
        }

        [Fact]
        public void EvaluateTargetMultiplier_PenalizesImmuneAndSummonFodder()
        {
            var realThreat = new TargetCombatEvidence
            {
                HpRatio = 0.30f,
                ObservedWeakSaveMatch = true,
                LowAcSquishyCaster = true
            };
            var immuneTarget = new TargetCombatEvidence { KnownImmune = true };
            var summonWall = new TargetCombatEvidence { HpRatio = 1.0f };

            float threatMult = RiskAndLearningPolicy.EvaluateTargetMultiplier(realThreat, isSummonFodder: false);
            float immuneMult = RiskAndLearningPolicy.EvaluateTargetMultiplier(immuneTarget, isSummonFodder: false);
            float summonMult = RiskAndLearningPolicy.EvaluateTargetMultiplier(summonWall, isSummonFodder: true);

            Assert.True(threatMult > 1.5f);
            Assert.True(immuneMult < 0.2f);
            Assert.True(summonMult < 0.2f);
        }
    }
}
