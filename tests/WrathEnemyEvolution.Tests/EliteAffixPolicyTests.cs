using System.Collections.Generic;
using WrathEnemyEvolution.Core;
using Xunit;

namespace WrathEnemyEvolution.Tests
{
    public sealed class EliteAffixPolicyTests
    {
        [Fact]
        public void ThresholdPair_AndThirdReinforcementAvoidRepeatedAffixes()
        {
            var used = new List<UniversalAffixId> { UniversalAffixId.AdaptiveCarapace };
            var second = EliteAffixPolicy.ResolveAvailableAffix(UniversalAffixId.AdaptiveCarapace, 6, true, assigned: used);
            Assert.Equal(UniversalAffixId.SpellCounter, second);
            used.Add(second);
            Assert.DoesNotContain(EliteAffixPolicy.ResolveAvailableAffix(UniversalAffixId.SpellbreakerFocus, 6, false, assigned: used), used);
            Assert.DoesNotContain(EliteAffixPolicy.ResolveAvailableAffix(UniversalAffixId.AdaptiveCarapace, 2, true, assigned: used), used);
        }

        [Fact]
        public void DuplicateFallback_RespectsUnavailableGroundLinksAndSuppression()
        {
            foreach (var a in System.Enum.GetValues(typeof(UniversalAffixId)))
            foreach (var b in System.Enum.GetValues(typeof(UniversalAffixId)))
            {
                var used = new[] { (UniversalAffixId)a, (UniversalAffixId)b };
                var next = EliteAffixPolicy.ResolveAvailableAffix(used[0], 3, false, false, false, used);
                Assert.DoesNotContain(next, used);
                Assert.NotEqual(UniversalAffixId.AbyssalPainLink, next);
                Assert.NotEqual(UniversalAffixId.DeathEmbers, next);
                Assert.NotEqual(UniversalAffixId.SpellbreakerFocus, next);
            }
        }

        [Fact]
        public void EmberTimerReportsIgnitionThenRemainingHazardTime()
        {
            var timer = new EliteZoneTimer(100f, false);
            Assert.Equal(2.5f, timer.TimeLeft(100f));
            Assert.True(timer.ShouldHit(102.5f, false));
            Assert.Equal(6f, timer.TimeLeft(102.5f));
            Assert.True(timer.ShouldHit(104.5f, false));
            Assert.Equal(4f, timer.TimeLeft(104.5f));
            Assert.Equal(0f, timer.TimeLeft(109f));
        }

        [Fact]
        public void InterruptedTrample_DoesNotResumeWhenCasterRecovers()
        {
            var trample = new EliteZoneTimer(10f, true);
            Assert.False(trample.ShouldHit(11f, false));
            Assert.True(trample.Finished);
            Assert.False(trample.ShouldHit(12.5f, true));
        }

        [Theory]
        [InlineData(true, 1)]
        [InlineData(false, 3)]
        public void Telegraph_WarnsFirstAndNeverRetriesAfterExpiry(bool trample, int expected)
        {
            var timer = new EliteZoneTimer(10f, trample);
            Assert.False(timer.ShouldHit(12.49f, true));
            int hits = 0;
            for (float now = 12.5f; now <= 20f; now += 0.25f)
                if (timer.ShouldHit(now, trample))
                    hits++;
            Assert.Equal(expected, hits);
            Assert.True(timer.Finished);
        }

        [Theory]
        [InlineData(0, 15, true)]
        [InlineData(-4, 5, true)]
        [InlineData(-5, 5, false)]
        [InlineData(-20, 4, false)]
        [InlineData(2, 5, false)]
        public void Bloodlust_RequiresANewTakedown(int hpLeft, int damage, bool expected)
        {
            Assert.Equal(expected, EliteAffixPolicy.IsTakedown(hpLeft, damage));
        }

        [Fact]
        public void DeathEmbersVanguard_PairsWithBloodRageInEitherOrder()
        {
            foreach (var first in new[] { UniversalAffixId.BloodRage, UniversalAffixId.DeathEmbers })
            {
                var second = EliteAffixPolicy.AssignLoadout(RaceTraitId.AbyssalBloodlust, RoleArchetype.MeleeVanguard,
                    16, 3, 0, first, DifficultyPresetTier.MechanicsOnly);
                Assert.Equal(first == UniversalAffixId.BloodRage ? UniversalAffixId.DeathEmbers : UniversalAffixId.BloodRage,
                    second.Affix);
            }
        }

        [Theory]
        [InlineData(UniversalAffixId.AbyssalPainLink, false, true, UniversalAffixId.FortifiedBarrier)]
        [InlineData(UniversalAffixId.DeathEmbers, true, false, UniversalAffixId.BloodRage)]
        [InlineData(UniversalAffixId.AbyssalPainLink, true, true, UniversalAffixId.AbyssalPainLink)]
        public void UnavailableAffixes_AreReplacedBeforeInspection(UniversalAffixId chosen, bool partner,
            bool allowGround, UniversalAffixId expected)
        {
            Assert.Equal(expected, EliteAffixPolicy.ResolveAvailableAffix(chosen, 3, true, partner, allowGround));
        }

        [Fact]
        public void BloodRageBurst_IsIndependentOfTraitActivation()
        {
            bool rageTriggered = false;
            Assert.False(EliteAffixPolicy.TryBurstBloodRage(0f, ref rageTriggered));
            Assert.True(EliteAffixPolicy.TryBurstBloodRage(0.3f, ref rageTriggered));
            Assert.False(EliteAffixPolicy.TryBurstBloodRage(0.3f, ref rageTriggered));
        }

        [Fact]
        public void AdaptiveCarapace_CountsAllHitsWithinRollingWindow()
        {
            var meter = new ElementDamageMeter();
            Assert.False(meter.TryAdapt(1, 1, 500, 1f));
            Assert.False(meter.TryAdapt(1, 8, 500, 6f));
            Assert.True(meter.TryAdapt(1, 7, 500, 8f));
        }

        [Theory]
        [InlineData(1, true, UniversalAffixId.WarCry, UniversalAffixId.FortifiedBarrier)]
        [InlineData(2, true, UniversalAffixId.SpellbreakerFocus, UniversalAffixId.AdaptiveCarapace)]
        [InlineData(3, false, UniversalAffixId.SpellbreakerFocus, UniversalAffixId.SpellCounter)]
        [InlineData(3, true, UniversalAffixId.SpellbreakerFocus, UniversalAffixId.SpellbreakerFocus)]
        public void EncounterRestrictions_ApplyToCuratedAndRolledAffixes(int chapter, bool suppression,
            UniversalAffixId chosen, UniversalAffixId expected)
        {
            Assert.Equal(expected, EliteAffixPolicy.ResolveAvailableAffix(chosen, chapter, suppression));
        }

        [Fact]
        public void LethalDamage_CannotTriggerBarrierOrLowHpBurst()
        {
            Assert.False(EliteAffixPolicy.ShouldTriggerFortifiedBarrier(0f, false));
            Assert.False(EliteAffixPolicy.CanTriggerLowHpTraitBurst(-0.3f, false));
        }

        [Theory]
        [InlineData(3, 101, false)]
        [InlineData(4, 101, true)]
        [InlineData(3, 100, true)]
        public void AdaptiveCarapace_NeverRoundsThresholdDown(int damage, int maxHp, bool expected)
        {
            Assert.Equal(expected, EliteAffixPolicy.CanSwitchAdaptiveCarapace(damage, maxHp, 3f, 0f));
        }

        [Fact]
        public void AssignLoadout_AcceptsAllHashCodesAndAvoidsDuplicateAffixes()
        {
            var chosen = EliteAffixPolicy.AssignLoadout(RaceTraitId.FanaticSacrifice,
                RoleArchetype.MeleeVanguard, 12, 1, int.MinValue, UniversalAffixId.FortifiedBarrier,
                DifficultyPresetTier.MechanicsOnly);
            Assert.Equal(UniversalAffixId.BloodRage, chosen.Affix);
        }

        [Fact]
        public void Rage_OnlyFirstLowHpHitOverridesCooldownAndReachesMaximum()
        {
            Assert.Equal(2, EliteAffixPolicy.NextBloodRageRank(2, 8.5f, 8f, false));
            Assert.Equal(6, EliteAffixPolicy.NextBloodRageRank(2, 8.5f, 8f, true));
            Assert.Equal(1, EliteAffixPolicy.NextBloodRageRank(0, 20f, 8f, false));
            Assert.Equal(2, EliteAffixPolicy.NextBloodRageRank(1, 21f, 20f, false));
        }

        [Fact]
        public void AdaptiveCarapace_AccumulatesOnlyRecentHitsOfTheSameElement()
        {
            var meter = new ElementDamageMeter();
            Assert.False(meter.TryAdapt(2, 8, 500, 1f));
            Assert.False(meter.TryAdapt(3, 8, 500, 2f));
            Assert.True(meter.TryAdapt(2, 7, 500, 2f));
            Assert.False(meter.TryAdapt(3, 20, 500, 3f));
            Assert.False(meter.TryAdapt(3, 10, 500, 5f));
            Assert.False(meter.TryAdapt(3, 5, 500, 12f));
            Assert.True(meter.TryAdapt(3, 10, 500, 13f));
        }

        [Fact]
        public void AssignLoadout_EnforcesComplementaryCombosAndMentalResilienceTier()
        {
            var act3 = EliteAffixPolicy.AssignLoadout(
                RaceTraitId.FanaticSacrifice,
                RoleArchetype.MeleeVanguard,
                effectiveCr: 15,
                chapterEstimate: 3,
                deterministicSeed: 7,
                partnerAffix: UniversalAffixId.SpellbreakerFocus,
                tier: DifficultyPresetTier.HighPowerMultiMod);

            Assert.Equal(RaceTraitId.FanaticSacrifice, act3.RaceTrait);
            Assert.Equal(UniversalAffixId.AbyssalPainLink, act3.Affix);
            Assert.True(act3.GrantMentalResilience);

            var mechanicsOnly = EliteAffixPolicy.AssignLoadout(
                RaceTraitId.AbyssalBloodlust,
                RoleArchetype.MeleeVanguard,
                effectiveCr: 20,
                chapterEstimate: 5,
                deterministicSeed: 3,
                partnerAffix: null,
                tier: DifficultyPresetTier.MechanicsOnly);

            Assert.False(mechanicsOnly.GrantMentalResilience);
        }

        [Fact]
        public void Guardrails_EnforceFortifiedBloodRageAdaptiveSpellCounterAndDeathEmbersLimits()
        {
            // Fortified Barrier: only triggers once below 60% HP
            Assert.False(EliteAffixPolicy.ShouldTriggerFortifiedBarrier(hpRatio: 0.75f, alreadyTriggered: false));
            Assert.True(EliteAffixPolicy.ShouldTriggerFortifiedBarrier(hpRatio: 0.55f, alreadyTriggered: false));
            Assert.False(EliteAffixPolicy.ShouldTriggerFortifiedBarrier(hpRatio: 0.30f, alreadyTriggered: true));

            // Blood Rage: 0.9s ICD and max 6 stacks
            Assert.False(EliteAffixPolicy.CanAddBloodRageStack(currentStacks: 1, nowSeconds: 10.5f, lastStackSeconds: 10.0f));
            Assert.True(EliteAffixPolicy.CanAddBloodRageStack(currentStacks: 1, nowSeconds: 11.0f, lastStackSeconds: 10.0f));
            Assert.False(EliteAffixPolicy.CanAddBloodRageStack(currentStacks: 6, nowSeconds: 20.0f, lastStackSeconds: 10.0f));

            // Adaptive Carapace: >=3% max HP & 3s ICD
            Assert.False(EliteAffixPolicy.CanSwitchAdaptiveCarapace(damageDealt: 10, maxHp: 500, nowSeconds: 10f, lastSwitchSeconds: 0f)); // 2% < 3%
            Assert.False(EliteAffixPolicy.CanSwitchAdaptiveCarapace(damageDealt: 20, maxHp: 500, nowSeconds: 12f, lastSwitchSeconds: 10f)); // 2s < 3s
            Assert.True(EliteAffixPolicy.CanSwitchAdaptiveCarapace(damageDealt: 20, maxHp: 500, nowSeconds: 13.5f, lastSwitchSeconds: 10f));

            // Spell Counter: 6s ICD
            Assert.False(EliteAffixPolicy.CanTriggerSpellCounter(nowSeconds: 15f, lastTriggerSeconds: 10f));
            Assert.True(EliteAffixPolicy.CanTriggerSpellCounter(nowSeconds: 16.5f, lastTriggerSeconds: 10f));

            // Death Embers: max 1 active circle per combat
            Assert.True(EliteAffixPolicy.CanSpawnDeathEmbersCircle(activeCirclesInCombat: 0));
            Assert.False(EliteAffixPolicy.CanSpawnDeathEmbersCircle(activeCirclesInCombat: 1));
        }
    }
}
