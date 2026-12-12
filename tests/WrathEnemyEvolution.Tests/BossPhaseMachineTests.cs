using System;
using WrathEnemyEvolution.Core;
using Xunit;

namespace WrathEnemyEvolution.Tests
{
    public sealed class BossPhaseMachineTests
    {
        [Fact]
        public void InspectingThresholdsNeverAdvancesOrBreaksTheNextPhase()
        {
            var def = BossCatalog.Encounters[BossId.Areshkagal];
            var state = new BossRuntimeState { BossId = def.BossId };
            Assert.Same(def.Phases[0], BossPhaseMachine.NextPhase(def, state));
            Assert.Empty(state.TriggeredPhaseIds);
            BossPhaseMachine.EvaluateDeathBreaker(def, state, BossDeathProtectionMode.PhaseDeathBreaker, 1f, 100, 100);
            Assert.Same(def.Phases[1], BossPhaseMachine.NextPhase(def, state));
            Assert.Single(state.TriggeredPhaseIds);
            BossPhaseMachine.EvaluateHpTransition(def, state, 0.29f);
            Assert.Null(BossPhaseMachine.NextPhase(def, state));
            Assert.Equal(1, state.DeathBreakerCount);
        }

        [Fact]
        public void HuntCountdownCanBeInspectedWithoutConsumingTheMark()
        {
            var queue = new BossTelegraphQueue();
            var hunt = BossCatalog.Encounters[BossId.PlayfulDarkness].Phases[0];
            queue.Enqueue(hunt, 1f);
            Assert.Equal(1.5f, queue.SecondsUntilCast(1.5f));
            Assert.Equal(0f, queue.SecondsUntilCast(3.2f));
            Assert.Same(hunt, queue.Ready(3.2f));
            queue.Advance(3.2f);
            Assert.Equal(0f, queue.SecondsUntilCast(3.2f));
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void BlackwaterBonusReturnsAfterOverloadRegardlessOfHitOrder(bool overloadBeforeThreshold)
        {
            var def = BossCatalog.Encounters[BossId.HundredFaces];
            var state = new BossRuntimeState { BossId = def.BossId };
            Assert.Null(BossPhaseMachine.AvailableBonus(def, state, 0f, false));
            if (overloadBeforeThreshold)
                BossPhaseMachine.TryTriggerCounterplay(def, state, def.CounterplayKind, 1f);
            Assert.NotNull(BossPhaseMachine.EvaluateHpTransition(def, state, 0.50f));
            if (!overloadBeforeThreshold)
                BossPhaseMachine.TryTriggerCounterplay(def, state, def.CounterplayKind, 1f);
            Assert.Null(BossPhaseMachine.AvailableBonus(def, state, 10.99f, false));
            Assert.Null(BossPhaseMachine.AvailableBonus(def, state, 11f, true));
            Assert.Equal(Tactic.ArcaneChainLightning, BossPhaseMachine.AvailableBonus(def, state, 11f, false));
            Assert.Null(BossPhaseMachine.EvaluateHpTransition(def, state, 0.50f));
            Assert.Single(state.TriggeredPhaseIds);
        }

        [Fact]
        public void RejoiningRecoversOnlyThePreviouslyTriggeredBonusAndNeverRefiresShields()
        {
            var def = BossCatalog.Encounters[BossId.Areshkagal];
            var state = new BossRuntimeState { BossId = def.BossId };
            Assert.NotNull(BossPhaseMachine.EvaluateHpTransition(def, state, 0.50f));
            Assert.Null(BossPhaseMachine.AvailableBonus(def, state, 10f, false));
            Assert.NotNull(BossPhaseMachine.EvaluateHpTransition(def, state, 0.29f));
            Assert.Equal(Tactic.ArcaneHoldMonsterMass, BossPhaseMachine.AvailableBonus(def, state, 20f, false));
            Assert.Null(BossPhaseMachine.AvailableBonus(def, state, 21f, true));
            Assert.Equal(Tactic.ArcaneHoldMonsterMass, BossPhaseMachine.AvailableBonus(def, state, 30f, false));
            Assert.Null(BossPhaseMachine.EvaluateHpTransition(def, state, 0.25f));
            Assert.Null(BossPhaseMachine.AvailableBonus(def, new BossRuntimeState(), 31f, false));
        }

        [Fact]
        public void CombatTimeZeroPermitsInitialCounterAndDeathBreakerButEnforcesCooldown()
        {
            var multi = CreateMultiPhaseBoss();
            var state = new BossRuntimeState();
            const BossDeathProtectionMode mode = BossDeathProtectionMode.PhaseDeathBreaker;
            Assert.NotNull(BossPhaseMachine.EvaluateDeathBreaker(multi, state, mode, 0f, 100, 100).ForcedPhase);
            Assert.True(BossPhaseMachine.EvaluateDeathBreaker(multi, state, mode, 5.99f, 65, 100).BlockedByIcdOnly);
            Assert.NotNull(BossPhaseMachine.EvaluateDeathBreaker(multi, state, mode, 6f, 50, 100).ForcedPhase);

            var water = BossCatalog.Encounters[BossId.WaterElemental];
            var trial = new BossRuntimeState();
            Assert.True(BossPhaseMachine.TryTriggerCounterplay(water, trial, water.CounterplayKind, 0f));
            Assert.False(BossPhaseMachine.TryTriggerCounterplay(water, trial, water.CounterplayKind, 11.99f));
            Assert.True(BossPhaseMachine.TryTriggerCounterplay(water, trial, water.CounterplayKind, 12f));

            var queue = new BossTelegraphQueue();
            var hunt = BossCatalog.Encounters[BossId.PlayfulDarkness].Phases[0];
            queue.Enqueue(hunt, 0f);
            Assert.Null(queue.Ready(1.99f));
            Assert.Same(hunt, queue.Ready(2f));
        }

        [Fact]
        public void DeathBreaker_BacklashCannotCrossNextPhaseThreshold()
        {
            var def = CreateMultiPhaseBoss();
            var state = new BossRuntimeState();
            BossPhaseMachine.EvaluateDeathBreaker(def, state, BossDeathProtectionMode.PhaseDeathBreaker, 100f, 1000, 1000);

            var blocked = BossPhaseMachine.EvaluateDeathBreaker(
                def, state, BossDeathProtectionMode.PhaseDeathBreaker, 102f, 320, 1000);
            Assert.True(blocked.BlockedByIcdOnly);
            Assert.Equal(19, blocked.BacklashDamage);
            Assert.Null(BossPhaseMachine.EvaluateHpTransition(def, state, blocked.TargetHpAfterBreak / 1000f));
            Assert.False(BossPhaseMachine.IsFinalPhase(def, state));
        }

        [Theory]
        [InlineData(0, 1000, 0)]
        [InlineData(100, 0, 0)]
        [InlineData(100, 1000, 99)]
        public void DeathBreaker_RejectsDeadTargetsAndInvalidConfiguration(int hp, int maxHp, int mode)
        {
            var state = new BossRuntimeState();
            var result = BossPhaseMachine.EvaluateDeathBreaker(
                CreateMultiPhaseBoss(), state, (BossDeathProtectionMode)mode, 10f, hp, maxHp);
            Assert.False(result.Intercepted);
            Assert.Empty(state.TriggeredPhaseIds);
        }

        private static BossEncounterDefinition CreateMultiPhaseBoss()
        {
            return new BossEncounterDefinition
            {
                BossId = BossId.Blightmaw,
                DisplayNameCn = "MultiPhaseTest",
                DisplayNameEn = "MultiPhaseTest",
                Phases = new[]
                {
                    new BossPhaseDefinition
                    {
                        PhaseId = "p2_shield",
                        ThresholdPercent = 65f,
                        CleansesSoftCc = true,
                        ShieldDurationSeconds = 6f,
                        EffectKind = BossActionEffectKind.DevourMawTelegraph
                    },
                    new BossPhaseDefinition
                    {
                        PhaseId = "p3_frenzy",
                        ThresholdPercent = 30f,
                        CleansesSoftCc = true,
                        ShieldDurationSeconds = 6f,
                        EffectKind = BossActionEffectKind.DevourMawTelegraph
                    }
                }
            };
        }

        [Fact]
        public void EvaluateHpTransition_OrdersCorrectlyAndIsStrictlyNonReentrant()
        {
            var def = CreateMultiPhaseBoss();
            var state = new BossRuntimeState { UnitId = "boss1", BossId = BossId.Blightmaw };

            Assert.Null(BossPhaseMachine.EvaluateHpTransition(def, state, 0.80f));
            Assert.False(BossPhaseMachine.IsFinalPhase(def, state));

            var first = BossPhaseMachine.EvaluateHpTransition(def, state, 0.65f);
            Assert.NotNull(first);
            Assert.Equal("p2_shield", first.PhaseId);

            // Re-evaluating at same HP must NOT retrigger p2_shield
            Assert.Null(BossPhaseMachine.EvaluateHpTransition(def, state, 0.55f));
            Assert.False(BossPhaseMachine.IsFinalPhase(def, state));

            var second = BossPhaseMachine.EvaluateHpTransition(def, state, 0.25f);
            Assert.NotNull(second);
            Assert.Equal("p3_frenzy", second.PhaseId);
            Assert.True(BossPhaseMachine.IsFinalPhase(def, state));

            Assert.Null(BossPhaseMachine.EvaluateHpTransition(def, state, 0.10f));
        }

        [Fact]
        public void EvaluatePartnerTrigger_ActivatesDualBossPhaseOnceOnly()
        {
            var staunton = new BossEncounterDefinition
            {
                BossId = BossId.StauntonVane,
                PartnerBossId = BossId.MinaghoDrezen,
                Phases = new[]
                {
                    new BossPhaseDefinition
                    {
                        PhaseId = "staunton_fallen_oath",
                        ThresholdPercent = 50f,
                        EffectKind = BossActionEffectKind.FallenOathSurge
                    }
                }
            };
            var state = new BossRuntimeState { UnitId = "staunton", BossId = BossId.StauntonVane };

            var phase = BossPhaseMachine.EvaluatePartnerTrigger(staunton, state);
            Assert.NotNull(phase);
            Assert.Equal("staunton_fallen_oath", phase.PhaseId);
            Assert.Null(BossPhaseMachine.EvaluatePartnerTrigger(staunton, state));
            Assert.Null(BossPhaseMachine.EvaluateHpTransition(staunton, state, 0.40f));
        }

        [Fact]
        public void EvaluateDeathBreaker_BreaksPhaseWithExposedRewards_ZeroSavePenalty_IcdAndFinalKill()
        {
            var def = CreateMultiPhaseBoss();
            var state = new BossRuntimeState { UnitId = "boss1", BossId = BossId.Blightmaw };

            // First Weird/Phantasmal Killer at full HP breaks Phase 1 -> Phase 2 (65%)
            var firstBreak = BossPhaseMachine.EvaluateDeathBreaker(
                def, state, BossDeathProtectionMode.PhaseDeathBreaker, currentSeconds: 100f, currentHp: 1000, maxHp: 1000);

            Assert.True(firstBreak.Intercepted);
            Assert.False(firstBreak.BlockedByIcdOnly);
            Assert.Equal("p2_shield", firstBreak.ForcedPhase.PhaseId);
            Assert.Equal(650, firstBreak.TargetHpAfterBreak);
            Assert.True(firstBreak.StripShieldAndDr);
            Assert.Equal(-4, firstBreak.AcPenalty);
            Assert.Equal(12f, firstBreak.AcPenaltyDurationSeconds);
            Assert.True(firstBreak.InterruptCast);
            Assert.Equal(0, firstBreak.SavePenalty); // NEVER lowers saves (P0-1 / Redline C)
            Assert.Equal(4, firstBreak.NextProgressiveSaveBonus);
            Assert.Equal(4, BossPhaseMachine.GetProgressiveDeathCcSaveBonus(state));

            // Second instant-death cast within 6s (1 round) hits ICD and cannot chain-skip into P3
            var icdBlock = BossPhaseMachine.EvaluateDeathBreaker(
                def, state, BossDeathProtectionMode.PhaseDeathBreaker, currentSeconds: 102f, currentHp: 650, maxHp: 1000);

            Assert.True(icdBlock.Intercepted);
            Assert.True(icdBlock.BlockedByIcdOnly);
            Assert.Null(icdBlock.ForcedPhase);
            Assert.Equal(0, icdBlock.SavePenalty);
            Assert.Equal(4, icdBlock.NextProgressiveSaveBonus);
            Assert.True(icdBlock.TargetHpAfterBreak >= 1);

            // After 6s ICD elapses, second break pushes into final phase (30%) and adds +4 progressive save (+8 total)
            var secondBreak = BossPhaseMachine.EvaluateDeathBreaker(
                def, state, BossDeathProtectionMode.PhaseDeathBreaker, currentSeconds: 106.5f, currentHp: 500, maxHp: 1000);

            Assert.True(secondBreak.Intercepted);
            Assert.False(secondBreak.BlockedByIcdOnly);
            Assert.Equal("p3_frenzy", secondBreak.ForcedPhase.PhaseId);
            Assert.Equal(300, secondBreak.TargetHpAfterBreak);
            Assert.Equal(8, secondBreak.NextProgressiveSaveBonus);
            Assert.True(BossPhaseMachine.IsFinalPhase(def, state));

            // Final phase exhausted -> instant death executes 1-shot kill normally!
            var finalCast = BossPhaseMachine.EvaluateDeathBreaker(
                def, state, BossDeathProtectionMode.PhaseDeathBreaker, currentSeconds: 115f, currentHp: 300, maxHp: 1000);
            Assert.False(finalCast.Intercepted);
        }

        [Fact]
        public void EvaluateDeathBreaker_PureVanillaModeAllowsImmediateOneShot()
        {
            var def = CreateMultiPhaseBoss();
            var state = new BossRuntimeState { UnitId = "boss1", BossId = BossId.Blightmaw };

            var res = BossPhaseMachine.EvaluateDeathBreaker(
                def, state, BossDeathProtectionMode.PureVanillaInstantDeath, currentSeconds: 50f, currentHp: 1000, maxHp: 1000);

            Assert.False(res.Intercepted);
            Assert.Empty(state.TriggeredPhaseIds);
        }

        [Fact]
        public void TryTriggerCounterplay_ValidatesMatchingTypeAndIcd()
        {
            var waterDef = new BossEncounterDefinition
            {
                BossId = BossId.WaterElemental,
                CounterplayKind = BossCounterplayKind.SteamArmorMeltOnFire,
                CounterplayIcdSeconds = 12f
            };
            var state = new BossRuntimeState { UnitId = "water1", BossId = BossId.WaterElemental };

            Assert.False(BossPhaseMachine.TryTriggerCounterplay(waterDef, state, BossCounterplayKind.CoreOverloadOnElectricity, 10f));
            Assert.True(BossPhaseMachine.TryTriggerCounterplay(waterDef, state, BossCounterplayKind.SteamArmorMeltOnFire, 10f));
            Assert.False(BossPhaseMachine.TryTriggerCounterplay(waterDef, state, BossCounterplayKind.SteamArmorMeltOnFire, 18f));
            Assert.True(BossPhaseMachine.TryTriggerCounterplay(waterDef, state, BossCounterplayKind.SteamArmorMeltOnFire, 22.5f));
        }

        [Fact]
        public void ComputeBossDamageOnMiss_RespectsCrFloorCapAndRedlineBDefenses()
        {
            Assert.Equal(0, BossPhaseMachine.ComputeBossDamageOnMiss(cr: 15, isBoss: false, enabled: true, negatedByConcealmentOrMirrorImage: false));
            Assert.Equal(0, BossPhaseMachine.ComputeBossDamageOnMiss(cr: 10, isBoss: true, enabled: true, negatedByConcealmentOrMirrorImage: false));
            Assert.Equal(0, BossPhaseMachine.ComputeBossDamageOnMiss(cr: 25, isBoss: true, enabled: false, negatedByConcealmentOrMirrorImage: false));
            Assert.Equal(0, BossPhaseMachine.ComputeBossDamageOnMiss(cr: 25, isBoss: true, enabled: true, negatedByConcealmentOrMirrorImage: true));

            Assert.Equal(3, BossPhaseMachine.ComputeBossDamageOnMiss(cr: 15, isBoss: true, enabled: true, negatedByConcealmentOrMirrorImage: false));
            Assert.Equal(5, BossPhaseMachine.ComputeBossDamageOnMiss(cr: 25, isBoss: true, enabled: true, negatedByConcealmentOrMirrorImage: false));
        }
    }
}
