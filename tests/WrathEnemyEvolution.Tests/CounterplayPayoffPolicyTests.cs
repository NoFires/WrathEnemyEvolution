using System;
using System.Collections.Generic;
using WrathEnemyEvolution.Core;
using Xunit;

namespace WrathEnemyEvolution.Tests
{
    public sealed class CounterplayPayoffPolicyTests
    {
        [Fact]
        public void PolicyConstants_AndRedlineABounds_MatchSpecification()
        {
            Assert.Equal(3.0f, CounterplayPayoffPolicy.PartyMomentumIcdSeconds);
            Assert.Equal(3.0f, CounterplayPayoffPolicy.PartySpellOpeningIcdSeconds);
            Assert.Equal(2, CounterplayPayoffPolicy.TacticalOpeningAttackBonus);
            Assert.Equal(2, CounterplayPayoffPolicy.TacticalOpeningWeaponDamageBonus);
            Assert.Equal(10, CounterplayPayoffPolicy.TacticalOpeningSpellDamageBonusPercent);
            Assert.Equal(2, CounterplayPayoffPolicy.SpellOpeningAttackBonus);
            Assert.Equal(15, CounterplayPayoffPolicy.SpellOpeningSpellDamageBonusPercent);
            Assert.Equal(-2, CounterplayPayoffPolicy.CounterplayExposedAcPenalty);
            Assert.Equal(15, CounterplayPayoffPolicy.CounterplayExposedIncomingDamageBonusPercent);

            // Redline A / non-additive bounded spell damage bonus
            Assert.Equal(0, CounterplayPayoffPolicy.ResolveSpellDamageBonusPercent(false, false));
            Assert.Equal(10, CounterplayPayoffPolicy.ResolveSpellDamageBonusPercent(true, false));
            Assert.Equal(15, CounterplayPayoffPolicy.ResolveSpellDamageBonusPercent(false, true));
            Assert.Equal(15, CounterplayPayoffPolicy.ResolveSpellDamageBonusPercent(true, true));

            // Incoming damage vulnerability ratio
            Assert.Equal(0f, CounterplayPayoffPolicy.ResolveIncomingDamageBonusRatio(false));
            Assert.Equal(0.15f, CounterplayPayoffPolicy.ResolveIncomingDamageBonusRatio(true));
        }

        [Fact]
        public void TriggerEnum_CoversExactTwelveKindsZeroThroughEleven()
        {
            var values = (CounterplayTriggerKind[])Enum.GetValues(typeof(CounterplayTriggerKind));
            Assert.Equal(12, values.Length);

            Assert.Equal(0, (int)CounterplayTriggerKind.PainLinkBroken);
            Assert.Equal(1, (int)CounterplayTriggerKind.ApexTrampleInterrupted);
            Assert.Equal(2, (int)CounterplayTriggerKind.RunicResonanceShattered);
            Assert.Equal(3, (int)CounterplayTriggerKind.OverloadCircuitTriggered);
            Assert.Equal(4, (int)CounterplayTriggerKind.SpellCounterBaited);
            Assert.Equal(5, (int)CounterplayTriggerKind.WarCryCommanderKilled);
            Assert.Equal(6, (int)CounterplayTriggerKind.FormationBroken);
            Assert.Equal(7, (int)CounterplayTriggerKind.WaterElementalSteamMelt);
            Assert.Equal(8, (int)CounterplayTriggerKind.HundredFaceCoreOverload);
            Assert.Equal(9, (int)CounterplayTriggerKind.XanthirSwarmDispersed);
            Assert.Equal(10, (int)CounterplayTriggerKind.PlayfulDarknessHuntFoiled);
            Assert.Equal(11, (int)CounterplayTriggerKind.BossTelegraphInterrupted);
        }

        [Theory]
        [InlineData(CounterplayTriggerKind.PainLinkBroken, false, 8f, true, 6f, true, 6f, false, 0f, false)]
        [InlineData(CounterplayTriggerKind.ApexTrampleInterrupted, true, 12f, true, 6f, true, 6f, false, 0f, false)]
        [InlineData(CounterplayTriggerKind.RunicResonanceShattered, true, 12f, true, 6f, true, 6f, false, 0f, false)]
        [InlineData(CounterplayTriggerKind.OverloadCircuitTriggered, false, 10f, true, 6f, true, 6f, false, 0f, false)]
        [InlineData(CounterplayTriggerKind.SpellCounterBaited, false, 6f, false, 0f, false, 0f, true, 6f, false)]
        [InlineData(CounterplayTriggerKind.WarCryCommanderKilled, true, 12f, false, 0f, true, 6f, false, 0f, false)]
        [InlineData(CounterplayTriggerKind.FormationBroken, true, 12f, false, 6f, true, 12f, false, 0f, true)]
        [InlineData(CounterplayTriggerKind.WaterElementalSteamMelt, false, 10f, true, 6f, true, 6f, false, 0f, false)]
        [InlineData(CounterplayTriggerKind.HundredFaceCoreOverload, false, 10f, true, 6f, true, 12f, false, 0f, false)]
        [InlineData(CounterplayTriggerKind.XanthirSwarmDispersed, false, 10f, true, 12f, true, 12f, false, 0f, false)]
        [InlineData(CounterplayTriggerKind.PlayfulDarknessHuntFoiled, false, 8f, true, 12f, true, 12f, false, 0f, false)]
        [InlineData(CounterplayTriggerKind.BossTelegraphInterrupted, false, 8f, true, 12f, true, 12f, false, 0f, false)]
        public void GetProfile_AndGetTriggerLabel_MatchSpecForAllTwelveTriggers(
            CounterplayTriggerKind trigger,
            bool oneShot,
            float perSourceIcd,
            bool appliesExposed,
            float exposedSec,
            bool appliesMomentum,
            float momentumSec,
            bool appliesSpellOpening,
            float spellOpeningSec,
            bool applyExposedToPartners)
        {
            var profile = CounterplayPayoffPolicy.GetProfile(trigger);
            Assert.Equal(trigger, profile.Trigger);
            Assert.Equal(oneShot, profile.OneShotPerSource);
            Assert.Equal(perSourceIcd, profile.PerSourceIcdSeconds);
            Assert.Equal(appliesExposed, profile.AppliesEnemyExposed);
            Assert.Equal(exposedSec, profile.EnemyExposedSeconds);
            Assert.Equal(appliesMomentum, profile.AppliesPartyMomentum);
            Assert.Equal(momentumSec, profile.PartyMomentumSeconds);
            Assert.Equal(appliesSpellOpening, profile.AppliesSpellOpening);
            Assert.Equal(spellOpeningSec, profile.SpellOpeningSeconds);
            Assert.Equal(applyExposedToPartners, profile.ApplyExposedToPartners);

            var label = CounterplayPayoffPolicy.GetTriggerLabel(trigger);
            Assert.False(string.IsNullOrWhiteSpace(label.Cn));
            Assert.False(string.IsNullOrWhiteSpace(label.En));
        }

        [Fact]
        public void GetTriggerLabel_ProducesTwelveDistinctBilingualLabels()
        {
            var cnSet = new HashSet<string>(StringComparer.Ordinal);
            var enSet = new HashSet<string>(StringComparer.Ordinal);

            foreach (CounterplayTriggerKind kind in Enum.GetValues(typeof(CounterplayTriggerKind)))
            {
                var label = CounterplayPayoffPolicy.GetTriggerLabel(kind);
                Assert.False(string.IsNullOrWhiteSpace(label.Cn));
                Assert.False(string.IsNullOrWhiteSpace(label.En));
                Assert.NotEqual(label.Cn, label.En);
                Assert.True(cnSet.Add(label.Cn), $"Duplicate CN label for {kind}: {label.Cn}");
                Assert.True(enSet.Add(label.En), $"Duplicate EN label for {kind}: {label.En}");
            }
        }

        [Fact]
        public void Tracker_AsymmetricBossDurations_AndSameFrameMultiHitSpam_AreEnforced()
        {
            var tracker = new CounterplayPayoffTracker();

            // HundredFaceCoreOverload has asymmetric durations: Exposed 6s, Momentum 12s
            var hf = tracker.Evaluate(CounterplayTriggerKind.HundredFaceCoreOverload, "boss-百面", 15f);
            Assert.True(hf.Accepted);
            Assert.True(hf.ApplyEnemyExposed);
            Assert.Equal(6f, hf.EnemyExposedSeconds);
            Assert.True(hf.ApplyPartyMomentum);
            Assert.Equal(12f, hf.PartyMomentumSeconds);
            Assert.False(hf.ApplySpellOpening);
            Assert.Equal(0f, hf.SpellOpeningSeconds);

            // Rapid multi-hit burst (5 identical-frame hits) only accepts first hit
            var hit1 = tracker.Evaluate(CounterplayTriggerKind.OverloadCircuitTriggered, "construct-α", 20f);
            Assert.True(hit1.Accepted);
            for (int i = 0; i < 4; i++)
            {
                AssertRejected(tracker.Evaluate(CounterplayTriggerKind.OverloadCircuitTriggered, "construct-α", 20f));
            }
            Assert.Equal(2, tracker.TotalTriggered);

            // Boss 12s/12s triggers verify exact durations
            var xanthir = tracker.Evaluate(CounterplayTriggerKind.XanthirSwarmDispersed, "xanthir", 30f);
            Assert.True(xanthir.Accepted);
            Assert.Equal(12f, xanthir.EnemyExposedSeconds);
            Assert.Equal(12f, xanthir.PartyMomentumSeconds);

            var pd = tracker.Evaluate(CounterplayTriggerKind.PlayfulDarknessHuntFoiled, "pd", 40f);
            Assert.True(pd.Accepted);
            Assert.Equal(12f, pd.EnemyExposedSeconds);
            Assert.Equal(12f, pd.PartyMomentumSeconds);

            var telegraph = tracker.Evaluate(CounterplayTriggerKind.BossTelegraphInterrupted, "baphomet", 50f);
            Assert.True(telegraph.Accepted);
            Assert.Equal(12f, telegraph.EnemyExposedSeconds);
            Assert.Equal(12f, telegraph.PartyMomentumSeconds);
        }

        [Fact]
        public void Tracker_InitialState_AndReset_RestoreCleanDefaults()
        {
            var tracker = new CounterplayPayoffTracker();
            Assert.Equal(0, tracker.TotalTriggered);
            Assert.Null(tracker.LastTrigger);
            Assert.Equal(float.NegativeInfinity, tracker.LastTriggerSeconds);

            var d1 = tracker.Evaluate(CounterplayTriggerKind.ApexTrampleInterrupted, "elite-1", 50f);
            Assert.True(d1.Accepted);
            Assert.Equal(1, tracker.TotalTriggered);
            Assert.Equal(CounterplayTriggerKind.ApexTrampleInterrupted, tracker.LastTrigger);
            Assert.Equal(50f, tracker.LastTriggerSeconds);

            tracker.Reset();
            Assert.Equal(0, tracker.TotalTriggered);
            Assert.Null(tracker.LastTrigger);
            Assert.Equal(float.NegativeInfinity, tracker.LastTriggerSeconds);

            // One-shot and global ICD are completely cleared after Reset, even at t == 0f
            var d2 = tracker.Evaluate(CounterplayTriggerKind.ApexTrampleInterrupted, "elite-1", 0f);
            Assert.True(d2.Accepted);
            Assert.True(d2.ApplyEnemyExposed);
            Assert.True(d2.ApplyPartyMomentum);
            Assert.Equal(1, tracker.TotalTriggered);
            Assert.Equal(0f, tracker.LastTriggerSeconds);
        }

        [Fact]
        public void Tracker_DisabledToggle_RejectsWithoutMutatingStateOrConsumingIcds()
        {
            var tracker = new CounterplayPayoffTracker();

            var disabled = tracker.Evaluate(
                CounterplayTriggerKind.ApexTrampleInterrupted,
                "elite-1",
                10f,
                enabled: false);

            AssertRejected(disabled);
            Assert.Equal(0, tracker.TotalTriggered);
            Assert.Null(tracker.LastTrigger);
            Assert.Equal(float.NegativeInfinity, tracker.LastTriggerSeconds);

            // Immediately enabling at the same timestamp must succeed with full channels
            var enabled = tracker.Evaluate(
                CounterplayTriggerKind.ApexTrampleInterrupted,
                "elite-1",
                10f,
                enabled: true);

            Assert.True(enabled.Accepted);
            Assert.True(enabled.ApplyEnemyExposed);
            Assert.Equal(6f, enabled.EnemyExposedSeconds);
            Assert.True(enabled.ApplyPartyMomentum);
            Assert.Equal(6f, enabled.PartyMomentumSeconds);
            Assert.Equal(1, tracker.TotalTriggered);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData(" ")]
        [InlineData("\t\r\n")]
        public void Tracker_InvalidSourceId_RejectsWithoutStateMutation(string badSourceId)
        {
            var tracker = new CounterplayPayoffTracker();

            var decision = tracker.Evaluate(CounterplayTriggerKind.PainLinkBroken, badSourceId, 5f);
            AssertRejected(decision);
            Assert.Equal(0, tracker.TotalTriggered);
            Assert.Null(tracker.LastTrigger);
            Assert.Equal(float.NegativeInfinity, tracker.LastTriggerSeconds);

            // Global momentum ICD must remain untouched
            var valid = tracker.Evaluate(CounterplayTriggerKind.PainLinkBroken, "elite-valid", 5f);
            Assert.True(valid.Accepted);
            Assert.True(valid.ApplyPartyMomentum);
        }

        [Theory]
        [InlineData(float.NaN)]
        [InlineData(float.PositiveInfinity)]
        [InlineData(float.NegativeInfinity)]
        [InlineData(-0.001f)]
        [InlineData(-100f)]
        [InlineData(float.MinValue)]
        public void Tracker_InvalidTimestamp_RejectsWithoutConsumingOneShotOrIcd(float badTime)
        {
            var tracker = new CounterplayPayoffTracker();

            var decision = tracker.Evaluate(CounterplayTriggerKind.RunicResonanceShattered, "rune-1", badTime);
            AssertRejected(decision);
            Assert.Equal(0, tracker.TotalTriggered);
            Assert.Null(tracker.LastTrigger);
            Assert.Equal(float.NegativeInfinity, tracker.LastTriggerSeconds);

            // Subsequent valid call on the same one-shot source at t == 0f must succeed
            var valid = tracker.Evaluate(CounterplayTriggerKind.RunicResonanceShattered, "rune-1", 0f);
            Assert.True(valid.Accepted);
            Assert.True(valid.ApplyEnemyExposed);
            Assert.True(valid.ApplyPartyMomentum);
            Assert.Equal(1, tracker.TotalTriggered);
        }

        [Theory]
        [InlineData((CounterplayTriggerKind)(-1))]
        [InlineData((CounterplayTriggerKind)12)]
        [InlineData((CounterplayTriggerKind)999)]
        [InlineData((CounterplayTriggerKind)int.MaxValue)]
        public void Tracker_UndefinedTriggerEnum_RejectsSafelyWithoutMutation(CounterplayTriggerKind badTrigger)
        {
            var tracker = new CounterplayPayoffTracker();

            var decision = tracker.Evaluate(badTrigger, "elite-1", 10f);
            AssertRejected(decision);
            Assert.Equal(0, tracker.TotalTriggered);
            Assert.Null(tracker.LastTrigger);
            Assert.Equal(float.NegativeInfinity, tracker.LastTriggerSeconds);
        }

        [Theory]
        [InlineData(CounterplayTriggerKind.SpellCounterBaited, 6f)]
        [InlineData(CounterplayTriggerKind.PainLinkBroken, 8f)]
        [InlineData(CounterplayTriggerKind.PlayfulDarknessHuntFoiled, 8f)]
        [InlineData(CounterplayTriggerKind.BossTelegraphInterrupted, 8f)]
        [InlineData(CounterplayTriggerKind.OverloadCircuitTriggered, 10f)]
        [InlineData(CounterplayTriggerKind.WaterElementalSteamMelt, 10f)]
        [InlineData(CounterplayTriggerKind.HundredFaceCoreOverload, 10f)]
        [InlineData(CounterplayTriggerKind.XanthirSwarmDispersed, 10f)]
        public void Tracker_PerSourceIcdBoundaries_ZeroAccepted_MinusOneMsRejected_ExactAccepted(
            CounterplayTriggerKind trigger,
            float expectedIcd)
        {
            var tracker = new CounterplayPayoffTracker();

            // t == 0f must be accepted on first call
            var atZero = tracker.Evaluate(trigger, "src-1", 0f);
            Assert.True(atZero.Accepted);
            Assert.Equal(trigger, atZero.Trigger);
            Assert.Equal(1, tracker.TotalTriggered);

            // Just before ICD boundary -> rejected, must not extend ICD
            var beforeBoundary = tracker.Evaluate(trigger, "src-1", expectedIcd - 0.001f);
            AssertRejected(beforeBoundary);
            Assert.Equal(1, tracker.TotalTriggered);
            Assert.Equal(0f, tracker.LastTriggerSeconds);

            // Exact ICD boundary -> accepted
            var atBoundary = tracker.Evaluate(trigger, "src-1", expectedIcd);
            Assert.True(atBoundary.Accepted);
            Assert.Equal(2, tracker.TotalTriggered);
            Assert.Equal(expectedIcd, tracker.LastTriggerSeconds);

            // Second cycle from non-zero base time
            var secondBefore = tracker.Evaluate(trigger, "src-1", (expectedIcd * 2f) - 0.001f);
            AssertRejected(secondBefore);
            Assert.Equal(2, tracker.TotalTriggered);

            var secondExact = tracker.Evaluate(trigger, "src-1", expectedIcd * 2f);
            Assert.True(secondExact.Accepted);
            Assert.Equal(3, tracker.TotalTriggered);
        }

        [Fact]
        public void Tracker_ClockRegression_RejectedSafelyWithoutCorruptingLastTimestampUntilReset()
        {
            var tracker = new CounterplayPayoffTracker();

            var initial = tracker.Evaluate(CounterplayTriggerKind.PainLinkBroken, "elite-a", 20f);
            Assert.True(initial.Accepted);
            Assert.Equal(20f, tracker.LastTriggerSeconds);

            // Regressing clock on same source must be rejected
            AssertRejected(tracker.Evaluate(CounterplayTriggerKind.PainLinkBroken, "elite-a", 19.999f));
            AssertRejected(tracker.Evaluate(CounterplayTriggerKind.PainLinkBroken, "elite-a", 10f));
            AssertRejected(tracker.Evaluate(CounterplayTriggerKind.PainLinkBroken, "elite-a", 0f));

            // Rejected regressions must NOT have overwritten last timestamp (still needs 20 + 8 = 28f)
            Assert.Equal(1, tracker.TotalTriggered);
            Assert.Equal(20f, tracker.LastTriggerSeconds);
            AssertRejected(tracker.Evaluate(CounterplayTriggerKind.PainLinkBroken, "elite-a", 27.999f));

            var afterIcd = tracker.Evaluate(CounterplayTriggerKind.PainLinkBroken, "elite-a", 28f);
            Assert.True(afterIcd.Accepted);
            Assert.Equal(2, tracker.TotalTriggered);

            // After Reset, lower timestamp (e.g. new combat clock) works cleanly
            tracker.Reset();
            var fresh = tracker.Evaluate(CounterplayTriggerKind.PainLinkBroken, "elite-a", 1f);
            Assert.True(fresh.Accepted);
            Assert.Equal(1, tracker.TotalTriggered);
            Assert.Equal(1f, tracker.LastTriggerSeconds);
        }

        [Theory]
        [InlineData(CounterplayTriggerKind.ApexTrampleInterrupted)]
        [InlineData(CounterplayTriggerKind.RunicResonanceShattered)]
        [InlineData(CounterplayTriggerKind.WarCryCommanderKilled)]
        [InlineData(CounterplayTriggerKind.FormationBroken)]
        public void Tracker_OneShotTriggers_FireOncePerSourceTrigger_IndependentAcrossSourcesTriggersAndReset(
            CounterplayTriggerKind oneShotTrigger)
        {
            var tracker = new CounterplayPayoffTracker();

            var first = tracker.Evaluate(oneShotTrigger, "source-A", 10f, sourceAlive: true, hasLivingPartners: true);
            Assert.True(first.Accepted);
            Assert.Equal(1, tracker.TotalTriggered);

            // Same (source, trigger) never fires again, even after 1000+ seconds
            AssertRejected(tracker.Evaluate(oneShotTrigger, "source-A", 10f, sourceAlive: true, hasLivingPartners: true));
            AssertRejected(tracker.Evaluate(oneShotTrigger, "source-A", 25f, sourceAlive: true, hasLivingPartners: true));
            AssertRejected(tracker.Evaluate(oneShotTrigger, "source-A", 1010f, sourceAlive: true, hasLivingPartners: true));
            Assert.Equal(1, tracker.TotalTriggered);

            // Different source with same trigger still succeeds
            var otherSource = tracker.Evaluate(oneShotTrigger, "source-B", 20f, sourceAlive: true, hasLivingPartners: true);
            Assert.True(otherSource.Accepted);
            Assert.Equal(2, tracker.TotalTriggered);

            // Different trigger on original source-A still succeeds
            var otherTrigger = oneShotTrigger == CounterplayTriggerKind.RunicResonanceShattered
                ? CounterplayTriggerKind.ApexTrampleInterrupted
                : CounterplayTriggerKind.RunicResonanceShattered;
            var diffTrigger = tracker.Evaluate(otherTrigger, "source-A", 30f, sourceAlive: true, hasLivingPartners: true);
            Assert.True(diffTrigger.Accepted);
            Assert.Equal(3, tracker.TotalTriggered);

            // Reset restores one-shot availability
            tracker.Reset();
            var afterReset = tracker.Evaluate(oneShotTrigger, "source-A", 5f, sourceAlive: true, hasLivingPartners: true);
            Assert.True(afterReset.Accepted);
            Assert.Equal(1, tracker.TotalTriggered);
        }

        [Fact]
        public void Tracker_PartyMomentumGlobalIcd_DecouplesEnemyExposedAndRespectsExactThreeSecondBoundary()
        {
            var tracker = new CounterplayPayoffTracker();

            // Enemy A triggers PainLinkBroken at t = 10 -> Exposed (6s) + Momentum (6s)
            var a = tracker.Evaluate(CounterplayTriggerKind.PainLinkBroken, "enemy-A", 10f);
            Assert.True(a.Accepted);
            Assert.True(a.ApplyEnemyExposed);
            Assert.Equal(6f, a.EnemyExposedSeconds);
            Assert.True(a.ApplyPartyMomentum);
            Assert.Equal(6f, a.PartyMomentumSeconds);
            Assert.False(a.ApplySpellOpening);
            Assert.Equal(0f, a.SpellOpeningSeconds);

            // Enemy B triggers OverloadCircuitTriggered at t = 11 (<3s later) -> Exposed applies, Momentum suppressed
            var b = tracker.Evaluate(CounterplayTriggerKind.OverloadCircuitTriggered, "enemy-B", 11f);
            Assert.True(b.Accepted);
            Assert.Equal(CounterplayTriggerKind.OverloadCircuitTriggered, b.Trigger);
            Assert.True(b.ApplyEnemyExposed);
            Assert.Equal(6f, b.EnemyExposedSeconds);
            Assert.False(b.ApplyExposedToPartners);
            Assert.False(b.ApplyPartyMomentum);
            Assert.Equal(0f, b.PartyMomentumSeconds);
            Assert.False(b.ApplySpellOpening);
            Assert.Equal(0f, b.SpellOpeningSeconds);

            // Enemy C at t = 12.999f (<3s since t = 10f) -> still Exposed only, and must NOT push back Momentum ICD
            var c = tracker.Evaluate(CounterplayTriggerKind.OverloadCircuitTriggered, "enemy-C", 12.999f);
            Assert.True(c.Accepted);
            Assert.True(c.ApplyEnemyExposed);
            Assert.False(c.ApplyPartyMomentum);
            Assert.Equal(0f, c.PartyMomentumSeconds);

            // Enemy D at exact t = 13.0f (10 + 3.0f) -> Momentum ready again!
            var d = tracker.Evaluate(CounterplayTriggerKind.OverloadCircuitTriggered, "enemy-D", 13.0f);
            Assert.True(d.Accepted);
            Assert.True(d.ApplyEnemyExposed);
            Assert.Equal(6f, d.EnemyExposedSeconds);
            Assert.True(d.ApplyPartyMomentum);
            Assert.Equal(6f, d.PartyMomentumSeconds);
            Assert.Equal(4, tracker.TotalTriggered);
        }

        [Fact]
        public void Tracker_PartyMomentumAndSpellOpeningIcds_AreIndependent()
        {
            var tracker = new CounterplayPayoffTracker();

            var momentum = tracker.Evaluate(CounterplayTriggerKind.PainLinkBroken, "enemy-A", 10f);
            Assert.True(momentum.Accepted);
            Assert.True(momentum.ApplyPartyMomentum);

            // Spell opening is independent of momentum ICD and fires at t = 10.5f
            var spell = tracker.Evaluate(CounterplayTriggerKind.SpellCounterBaited, "caster-A", 10.5f);
            Assert.True(spell.Accepted);
            Assert.False(spell.ApplyEnemyExposed);
            Assert.Equal(0f, spell.EnemyExposedSeconds);
            Assert.False(spell.ApplyPartyMomentum);
            Assert.Equal(0f, spell.PartyMomentumSeconds);
            Assert.True(spell.ApplySpellOpening);
            Assert.Equal(6f, spell.SpellOpeningSeconds);

            // Momentum becomes ready at t = 13.0f while SpellOpening is still on ICD until 13.5f
            var warCry = tracker.Evaluate(CounterplayTriggerKind.WarCryCommanderKilled, "cmd-1", 13.0f, sourceAlive: false);
            Assert.True(warCry.Accepted);
            Assert.True(warCry.ApplyPartyMomentum);
            Assert.Equal(6f, warCry.PartyMomentumSeconds);

            // SpellOpening still blocked at t = 13.499f, then ready at exact t = 13.5f
            AssertRejected(tracker.Evaluate(CounterplayTriggerKind.SpellCounterBaited, "caster-B", 13.499f));
            var spell2 = tracker.Evaluate(CounterplayTriggerKind.SpellCounterBaited, "caster-B", 13.5f);
            Assert.True(spell2.Accepted);
            Assert.True(spell2.ApplySpellOpening);
            Assert.Equal(6f, spell2.SpellOpeningSeconds);
        }

        [Fact]
        public void Tracker_NonConsumptionInvariant_AllChannelsBlocked_DoesNotConsumeOneShotOrPerSourceIcd()
        {
            var tracker = new CounterplayPayoffTracker();

            // Prime global momentum at t = 10f and global spell opening at t = 10f
            Assert.True(tracker.Evaluate(CounterplayTriggerKind.PainLinkBroken, "primer-m", 10f).Accepted);
            Assert.True(tracker.Evaluate(CounterplayTriggerKind.SpellCounterBaited, "primer-s", 10f).Accepted);
            Assert.Equal(2, tracker.TotalTriggered);

            // 1) WarCryCommanderKilled (one-shot, momentum-only) blocked at t = 11f -> MUST NOT consume one-shot
            var warCryBlocked = tracker.Evaluate(CounterplayTriggerKind.WarCryCommanderKilled, "cmd-A", 11f, sourceAlive: false);
            AssertRejected(warCryBlocked);
            Assert.Equal(2, tracker.TotalTriggered);

            // 2) FormationBroken (one-shot, no living partners -> momentum-only) blocked at t = 11.5f -> MUST NOT consume one-shot
            var formationBlocked = tracker.Evaluate(
                CounterplayTriggerKind.FormationBroken,
                "anchor-A",
                11.5f,
                sourceAlive: false,
                hasLivingPartners: false);
            AssertRejected(formationBlocked);
            Assert.Equal(2, tracker.TotalTriggered);

            // 3) SpellCounterBaited (non-one-shot, 6s per-source ICD, spell-opening-only) blocked at t = 12f -> MUST NOT consume 6s per-source ICD
            var spellBlocked = tracker.Evaluate(CounterplayTriggerKind.SpellCounterBaited, "caster-B", 12f);
            AssertRejected(spellBlocked);
            Assert.Equal(2, tracker.TotalTriggered);

            // 4) PainLinkBroken on dead source while momentum is on ICD -> MUST NOT consume 8s per-source ICD
            var deadLinkBlocked = tracker.Evaluate(CounterplayTriggerKind.PainLinkBroken, "dead-link", 12.5f, sourceAlive: false);
            AssertRejected(deadLinkBlocked);
            Assert.Equal(2, tracker.TotalTriggered);

            // Retry WarCryCommanderKilled at exact t = 13.0f (momentum ready) -> MUST succeed!
            var warCryRetry = tracker.Evaluate(CounterplayTriggerKind.WarCryCommanderKilled, "cmd-A", 13.0f, sourceAlive: false);
            Assert.True(warCryRetry.Accepted);
            Assert.True(warCryRetry.ApplyPartyMomentum);
            Assert.Equal(6f, warCryRetry.PartyMomentumSeconds);
            Assert.False(warCryRetry.ApplyEnemyExposed);
            Assert.Equal(0f, warCryRetry.EnemyExposedSeconds);

            // Retry SpellCounterBaited on caster-B at exact t = 13.0f (only 1s after blocked attempt, well under 6s per-source ICD) -> MUST succeed!
            var spellRetry = tracker.Evaluate(CounterplayTriggerKind.SpellCounterBaited, "caster-B", 13.0f);
            Assert.True(spellRetry.Accepted);
            Assert.True(spellRetry.ApplySpellOpening);
            Assert.Equal(6f, spellRetry.SpellOpeningSeconds);

            // Retry FormationBroken on anchor-A at t = 16.0f (after WarCry's momentum ICD expires) -> MUST succeed!
            var formationRetry = tracker.Evaluate(
                CounterplayTriggerKind.FormationBroken,
                "anchor-A",
                16.0f,
                sourceAlive: false,
                hasLivingPartners: false);
            Assert.True(formationRetry.Accepted);
            Assert.False(formationRetry.ApplyEnemyExposed);
            Assert.False(formationRetry.ApplyExposedToPartners);
            Assert.Equal(0f, formationRetry.EnemyExposedSeconds);
            Assert.True(formationRetry.ApplyPartyMomentum);
            Assert.Equal(12f, formationRetry.PartyMomentumSeconds);

            // Retry dead-link alive at t = 13.5f (only 1s after blocked call, well under 8s per-source ICD) -> MUST succeed with Exposed!
            var aliveLinkRetry = tracker.Evaluate(CounterplayTriggerKind.PainLinkBroken, "dead-link", 16.5f, sourceAlive: true);
            Assert.True(aliveLinkRetry.Accepted);
            Assert.True(aliveLinkRetry.ApplyEnemyExposed);
            Assert.Equal(6f, aliveLinkRetry.EnemyExposedSeconds);
            Assert.False(aliveLinkRetry.ApplyPartyMomentum);
            Assert.Equal(0f, aliveLinkRetry.PartyMomentumSeconds);
        }

        [Fact]
        public void Tracker_FormationBroken_DeadAnchorAndPartnerVariants_ApplyExactChannelsAndDurations()
        {
            // Variant 1: Dead anchor with living partners, momentum ready
            var tracker1 = new CounterplayPayoffTracker();
            var d1 = tracker1.Evaluate(
                CounterplayTriggerKind.FormationBroken,
                "anchor-1",
                10f,
                sourceAlive: false,
                hasLivingPartners: true);

            Assert.True(d1.Accepted);
            Assert.Equal(CounterplayTriggerKind.FormationBroken, d1.Trigger);
            Assert.False(d1.ApplyEnemyExposed);
            Assert.True(d1.ApplyExposedToPartners);
            Assert.Equal(6f, d1.EnemyExposedSeconds);
            Assert.True(d1.ApplyPartyMomentum);
            Assert.Equal(12f, d1.PartyMomentumSeconds);
            Assert.False(d1.ApplySpellOpening);
            Assert.Equal(0f, d1.SpellOpeningSeconds);

            // Variant 2: Dead anchor with living partners while momentum is on ICD -> Partner Exposed alone still accepts
            var tracker2 = new CounterplayPayoffTracker();
            Assert.True(tracker2.Evaluate(CounterplayTriggerKind.PainLinkBroken, "other", 10f).Accepted);
            var d2 = tracker2.Evaluate(
                CounterplayTriggerKind.FormationBroken,
                "anchor-2",
                11f,
                sourceAlive: false,
                hasLivingPartners: true);

            Assert.True(d2.Accepted);
            Assert.False(d2.ApplyEnemyExposed);
            Assert.True(d2.ApplyExposedToPartners);
            Assert.Equal(6f, d2.EnemyExposedSeconds);
            Assert.False(d2.ApplyPartyMomentum);
            Assert.Equal(0f, d2.PartyMomentumSeconds);

            // Variant 3: Dead anchor with NO living partners, momentum ready -> EnemyExposedSeconds MUST be 0f
            var tracker3 = new CounterplayPayoffTracker();
            var d3 = tracker3.Evaluate(
                CounterplayTriggerKind.FormationBroken,
                "anchor-3",
                10f,
                sourceAlive: false,
                hasLivingPartners: false);

            Assert.True(d3.Accepted);
            Assert.False(d3.ApplyEnemyExposed);
            Assert.False(d3.ApplyExposedToPartners);
            Assert.Equal(0f, d3.EnemyExposedSeconds);
            Assert.True(d3.ApplyPartyMomentum);
            Assert.Equal(12f, d3.PartyMomentumSeconds);

            // Variant 4: Even if sourceAlive == true, FormationBroken profile has AppliesEnemyExposed == false
            var tracker4 = new CounterplayPayoffTracker();
            var d4 = tracker4.Evaluate(
                CounterplayTriggerKind.FormationBroken,
                "anchor-4",
                10f,
                sourceAlive: true,
                hasLivingPartners: true);

            Assert.True(d4.Accepted);
            Assert.False(d4.ApplyEnemyExposed);
            Assert.True(d4.ApplyExposedToPartners);
            Assert.Equal(6f, d4.EnemyExposedSeconds);
        }

        [Fact]
        public void Tracker_SameSourceDifferentTriggers_TrackPerSourceIcdIndependently()
        {
            var tracker = new CounterplayPayoffTracker();

            var t1 = tracker.Evaluate(CounterplayTriggerKind.PainLinkBroken, "hybrid-boss", 10f);
            Assert.True(t1.Accepted);
            Assert.True(t1.ApplyEnemyExposed);
            Assert.True(t1.ApplyPartyMomentum);

            // Same sourceId, different trigger 0.5s later -> per-source ICD is keyed by (sourceId, trigger)
            var t2 = tracker.Evaluate(CounterplayTriggerKind.OverloadCircuitTriggered, "hybrid-boss", 10.5f);
            Assert.True(t2.Accepted);
            Assert.Equal(CounterplayTriggerKind.OverloadCircuitTriggered, t2.Trigger);
            Assert.True(t2.ApplyEnemyExposed);
            Assert.Equal(6f, t2.EnemyExposedSeconds);
            Assert.False(t2.ApplyPartyMomentum);
            Assert.Equal(0f, t2.PartyMomentumSeconds);

            // Original trigger on same source is still blocked by its own 8s ICD
            AssertRejected(tracker.Evaluate(CounterplayTriggerKind.PainLinkBroken, "hybrid-boss", 17.999f));
            var t3 = tracker.Evaluate(CounterplayTriggerKind.PainLinkBroken, "hybrid-boss", 18.0f);
            Assert.True(t3.Accepted);
            Assert.True(t3.ApplyPartyMomentum);
        }

        [Fact]
        public void Tracker_RandomizedStress_500Calls_MatchesReferenceOracleAndInvariants()
        {
            var rng = new Random(20261213);
            var tracker = new CounterplayPayoffTracker();
            var oracle = new ReferencePayoffOracle();

            string[] sources = { "u1", "u2", "u3", "u4", "boss-1", "", "   ", null };
            var oneShotsFiredSinceReset = new HashSet<(string, CounterplayTriggerKind)>();
            float simTime = 0f;
            int prevTotal = 0;

            for (int step = 0; step < 500; step++)
            {
                if (step > 0 && rng.NextDouble() < 0.04)
                {
                    tracker.Reset();
                    oracle.Reset();
                    oneShotsFiredSinceReset.Clear();
                    simTime = 0f;
                    prevTotal = 0;
                    Assert.Equal(0, tracker.TotalTriggered);
                    Assert.Null(tracker.LastTrigger);
                    Assert.Equal(float.NegativeInfinity, tracker.LastTriggerSeconds);
                    continue;
                }

                // Pick trigger (92% valid 0..11, 8% invalid)
                CounterplayTriggerKind trigger = rng.NextDouble() < 0.92
                    ? (CounterplayTriggerKind)rng.Next(0, 12)
                    : (rng.Next(0, 2) == 0 ? (CounterplayTriggerKind)(-1) : (CounterplayTriggerKind)999);

                string sourceId = sources[rng.Next(sources.Length)];

                // Pick timestamp: mostly monotonic, occasionally zero, regression, negative, NaN, +/-Inf
                float now;
                double timeRoll = rng.NextDouble();
                if (timeRoll < 0.03) now = float.NaN;
                else if (timeRoll < 0.05) now = float.PositiveInfinity;
                else if (timeRoll < 0.07) now = float.NegativeInfinity;
                else if (timeRoll < 0.10) now = -(float)(rng.Next(1, 50)) * 0.25f;
                else if (timeRoll < 0.16) now = Math.Max(0f, simTime - (float)rng.Next(1, 15) * 0.5f); // regression
                else if (timeRoll < 0.20) now = 0f;
                else
                {
                    simTime += (float)rng.Next(0, 16) * 0.5f;
                    now = simTime;
                }

                bool enabled = rng.NextDouble() < 0.90;
                bool sourceAlive = rng.NextDouble() < 0.75;
                bool hasLivingPartners = rng.NextDouble() < 0.50;

                var actual = tracker.Evaluate(trigger, sourceId, now, enabled, sourceAlive, hasLivingPartners);
                var expected = oracle.Evaluate(trigger, sourceId, now, enabled, sourceAlive, hasLivingPartners);

                // Non-negative durations & zero duration when flag is false
                Assert.True(actual.EnemyExposedSeconds >= 0f);
                Assert.True(actual.PartyMomentumSeconds >= 0f);
                Assert.True(actual.SpellOpeningSeconds >= 0f);
                if (!actual.ApplyEnemyExposed && !actual.ApplyExposedToPartners)
                    Assert.Equal(0f, actual.EnemyExposedSeconds);
                if (!actual.ApplyPartyMomentum)
                    Assert.Equal(0f, actual.PartyMomentumSeconds);
                if (!actual.ApplySpellOpening)
                    Assert.Equal(0f, actual.SpellOpeningSeconds);

                // Monotonicity of TotalTriggered
                Assert.True(tracker.TotalTriggered >= prevTotal);
                Assert.Equal(actual.Accepted ? prevTotal + 1 : prevTotal, tracker.TotalTriggered);
                prevTotal = tracker.TotalTriggered;

                // Exact differential match against SPEC reference oracle
                Assert.Equal(expected.Accepted, actual.Accepted);
                Assert.Equal(expected.ApplyEnemyExposed, actual.ApplyEnemyExposed);
                Assert.Equal(expected.EnemyExposedSeconds, actual.EnemyExposedSeconds);
                Assert.Equal(expected.ApplyExposedToPartners, actual.ApplyExposedToPartners);
                Assert.Equal(expected.ApplyPartyMomentum, actual.ApplyPartyMomentum);
                Assert.Equal(expected.PartyMomentumSeconds, actual.PartyMomentumSeconds);
                Assert.Equal(expected.ApplySpellOpening, actual.ApplySpellOpening);
                Assert.Equal(expected.SpellOpeningSeconds, actual.SpellOpeningSeconds);

                if (actual.Accepted)
                {
                    Assert.Equal(trigger, actual.Trigger);
                    var prof = CounterplayPayoffPolicy.GetProfile(trigger);
                    if (prof.OneShotPerSource)
                    {
                        Assert.True(
                            oneShotsFiredSinceReset.Add((sourceId, trigger)),
                            $"One-shot trigger {trigger} fired twice for {sourceId} without Reset!");
                    }
                }

                Assert.Equal(oracle.TotalTriggered, tracker.TotalTriggered);
                Assert.Equal(oracle.LastTrigger, tracker.LastTrigger);
                Assert.Equal(oracle.LastTriggerSeconds, tracker.LastTriggerSeconds);
            }
        }

        private static void AssertRejected(CounterplayPayoffDecision decision)
        {
            Assert.False(decision.Accepted);
            Assert.False(decision.ApplyEnemyExposed);
            Assert.Equal(0f, decision.EnemyExposedSeconds);
            Assert.False(decision.ApplyExposedToPartners);
            Assert.False(decision.ApplyPartyMomentum);
            Assert.Equal(0f, decision.PartyMomentumSeconds);
            Assert.False(decision.ApplySpellOpening);
            Assert.Equal(0f, decision.SpellOpeningSeconds);
        }

        private sealed class ReferencePayoffOracle
        {
            private readonly Dictionary<(string, CounterplayTriggerKind), float> _lastBySource =
                new Dictionary<(string, CounterplayTriggerKind), float>();
            private readonly HashSet<(string, CounterplayTriggerKind)> _oneShots =
                new HashSet<(string, CounterplayTriggerKind)>();
            private float _lastMomentum = float.NegativeInfinity;
            private float _lastSpell = float.NegativeInfinity;

            public int TotalTriggered { get; private set; }
            public CounterplayTriggerKind? LastTrigger { get; private set; }
            public float LastTriggerSeconds { get; private set; } = float.NegativeInfinity;

            public void Reset()
            {
                _lastBySource.Clear();
                _oneShots.Clear();
                _lastMomentum = float.NegativeInfinity;
                _lastSpell = float.NegativeInfinity;
                TotalTriggered = 0;
                LastTrigger = null;
                LastTriggerSeconds = float.NegativeInfinity;
            }

            public (bool Accepted, bool ApplyEnemyExposed, float EnemyExposedSeconds, bool ApplyExposedToPartners,
                bool ApplyPartyMomentum, float PartyMomentumSeconds, bool ApplySpellOpening, float SpellOpeningSeconds)
                Evaluate(CounterplayTriggerKind trigger, string sourceId, float nowSeconds,
                    bool enabled, bool sourceAlive, bool hasLivingPartners)
            {
                if (!enabled || string.IsNullOrWhiteSpace(sourceId) ||
                    float.IsNaN(nowSeconds) || float.IsInfinity(nowSeconds) || nowSeconds < 0f)
                    return default;

                if (!Enum.IsDefined(typeof(CounterplayTriggerKind), trigger))
                    return default;

                var profile = CounterplayPayoffPolicy.GetProfile(trigger);
                var key = (sourceId, trigger);

                if (profile.OneShotPerSource && _oneShots.Contains(key))
                    return default;

                if (_lastBySource.TryGetValue(key, out float lastSec) &&
                    (nowSeconds < lastSec || nowSeconds - lastSec < profile.PerSourceIcdSeconds))
                    return default;

                bool applyExposed = profile.AppliesEnemyExposed && sourceAlive;
                bool applyPartnerExposed = profile.ApplyExposedToPartners && hasLivingPartners;
                bool applyMomentum = profile.AppliesPartyMomentum &&
                    (nowSeconds - _lastMomentum >= CounterplayPayoffPolicy.PartyMomentumIcdSeconds);
                bool applySpell = profile.AppliesSpellOpening &&
                    (nowSeconds - _lastSpell >= CounterplayPayoffPolicy.PartySpellOpeningIcdSeconds);

                if (!applyExposed && !applyPartnerExposed && !applyMomentum && !applySpell)
                    return default;

                _lastBySource[key] = nowSeconds;
                if (profile.OneShotPerSource)
                    _oneShots.Add(key);
                if (applyMomentum)
                    _lastMomentum = nowSeconds;
                if (applySpell)
                    _lastSpell = nowSeconds;

                TotalTriggered++;
                LastTrigger = trigger;
                LastTriggerSeconds = nowSeconds;

                return (
                    true,
                    applyExposed,
                    (applyExposed || applyPartnerExposed) ? profile.EnemyExposedSeconds : 0f,
                    applyPartnerExposed,
                    applyMomentum,
                    applyMomentum ? profile.PartyMomentumSeconds : 0f,
                    applySpell,
                    applySpell ? profile.SpellOpeningSeconds : 0f);
            }
        }
    }
}
