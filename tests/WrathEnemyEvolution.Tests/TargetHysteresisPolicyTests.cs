using WrathEnemyEvolution.Core;
using Xunit;

namespace WrathEnemyEvolution.Tests
{
    public sealed class TargetHysteresisPolicyTests
    {
        [Fact]
        public void CombatStartIsAValidLockTime()
        {
            var locked = new LockedTargetState("mage", 0f, DistanceBand.Mid);
            Assert.Equal(1f / 1.35f, TargetHysteresisPolicy.CandidateWeight(locked, "other", 7, 6, 0, 4, false));
            Assert.Equal(1f, TargetHysteresisPolicy.CandidateWeight(locked, "other", 7, 6, 4, 4, false));
        }

        [Fact]
        public void ExpiredOrRewoundLocksCannotBoostOrPenalize()
        {
            var locked = new LockedTargetState("mage", 10f, DistanceBand.Far);
            Assert.Equal(1f, TargetHysteresisPolicy.CandidateWeight(locked, "other", 10, 1, 14, 4, false));
            Assert.Equal(1f, TargetHysteresisPolicy.CandidateWeight(locked, "other", 10, 11, 9, 4, false));
        }

        [Fact]
        public void OnlyPenalizeCompetitorsDuringSameBandLock()
        {
            var locked = new LockedTargetState("mage", 10f, DistanceBand.Mid);
            Assert.Equal(1f, TargetHysteresisPolicy.CandidateWeight(locked, "mage", 7, 7, 11, 4, false));
            Assert.Equal(1f / 1.35f, TargetHysteresisPolicy.CandidateWeight(locked, "other", 7, 6, 11, 4, false));
            Assert.Equal(1f, TargetHysteresisPolicy.CandidateWeight(locked, "other", 7, 6, 14, 4, false));
            Assert.Equal(1.3f, TargetHysteresisPolicy.CandidateWeight(locked, "other", 10, 1, 12, 4, false));
        }

        [Fact]
        public void ChangingDistanceBandDoesNotRequireSameBandHysteresis()
        {
            var locked = new LockedTargetState("mage", 10f, DistanceBand.Mid);
            var closer = TargetHysteresisPolicy.EvaluateSwitch(locked, "fighter", 105, 100, 7f, 1f, 11f);
            Assert.True(closer.ShouldSwitch);
        }

        [Fact]
        public void EvaluateSwitch_SameBandBelowHysteresis_HoldsCurrentLock()
        {
            var locked = new LockedTargetState("tank", lockedAtSeconds: 10f, DistanceBand.Melee);

            var decision = TargetHysteresisPolicy.EvaluateSwitch(
                locked,
                candidateId: "offtank",
                candidateScore: 125f,
                currentTargetScore: 100f,
                currentTargetDistance: 2.0f,
                candidateDistance: 2.2f,
                nowSeconds: 11.5f);

            Assert.False(decision.ShouldSwitch);
            Assert.Equal(SwitchDecisionReason.HoldCurrentLock, decision.Reason);
        }

        [Fact]
        public void EvaluateSwitch_SameBandAboveHysteresis_Switches()
        {
            var locked = new LockedTargetState("tank", lockedAtSeconds: 10f, DistanceBand.Melee);

            var decision = TargetHysteresisPolicy.EvaluateSwitch(
                locked,
                candidateId: "caster",
                candidateScore: 140f,
                currentTargetScore: 100f,
                currentTargetDistance: 2.0f,
                candidateDistance: 2.4f,
                nowSeconds: 11.5f);

            Assert.True(decision.ShouldSwitch);
            Assert.Equal(SwitchDecisionReason.ScoreHysteresisExceeded, decision.Reason);
        }

        [Fact]
        public void EvaluateSwitch_AntiKiteBreakout_BreaksLockWhenLockedTargetBeyond8mAndNonFodderInMelee()
        {
            var locked = new LockedTargetState("kiter", lockedAtSeconds: 10f, DistanceBand.Far);

            var decision = TargetHysteresisPolicy.EvaluateSwitch(
                locked,
                candidateId: "fighter",
                candidateScore: 90f,
                currentTargetScore: 100f,
                currentTargetDistance: 10.5f,
                candidateDistance: 2.0f,
                nowSeconds: 10.8f,
                candidateIsSummonFodder: false);

            Assert.True(decision.ShouldSwitch);
            Assert.Equal(SwitchDecisionReason.AntiKiteBreakout, decision.Reason);
        }

        [Fact]
        public void EvaluateSwitch_AntiKiteBreakout_IgnoresSummonFodderInMelee()
        {
            var locked = new LockedTargetState("kiter", lockedAtSeconds: 10f, DistanceBand.Far);

            var decision = TargetHysteresisPolicy.EvaluateSwitch(
                locked,
                candidateId: "skeleton_summon",
                candidateScore: 60f,
                currentTargetScore: 100f,
                currentTargetDistance: 10.5f,
                candidateDistance: 2.0f,
                nowSeconds: 10.8f,
                candidateIsSummonFodder: true);

            Assert.False(decision.ShouldSwitch);
        }

        [Fact]
        public void EvaluateSwitch_LockExpired_SwitchesIfCandidateBeatsCurrent()
        {
            var locked = new LockedTargetState("tank", lockedAtSeconds: 10f, DistanceBand.Melee);

            var decision = TargetHysteresisPolicy.EvaluateSwitch(
                locked,
                candidateId: "rogue",
                candidateScore: 105f,
                currentTargetScore: 100f,
                currentTargetDistance: 2.0f,
                candidateDistance: 2.0f,
                nowSeconds: 14.5f,
                lockDurationSeconds: 4.0f);

            Assert.True(decision.ShouldSwitch);
            Assert.Equal(SwitchDecisionReason.LockExpired, decision.Reason);
        }

        [Fact]
        public void CanAssignBacklineDiver_EnforcesQuota_AndPreservesAlreadyAssigned()
        {
            Assert.True(TargetHysteresisPolicy.CanAssignBacklineDiver(currentDiversOnTarget: 0, maxDiversAllowed: 1, alreadyAssigned: false));
            Assert.False(TargetHysteresisPolicy.CanAssignBacklineDiver(currentDiversOnTarget: 1, maxDiversAllowed: 1, alreadyAssigned: false));
            Assert.True(TargetHysteresisPolicy.CanAssignBacklineDiver(currentDiversOnTarget: 1, maxDiversAllowed: 1, alreadyAssigned: true));
            Assert.True(TargetHysteresisPolicy.CanAssignBacklineDiver(currentDiversOnTarget: 1, maxDiversAllowed: 2, alreadyAssigned: false));
        }
    }
}
