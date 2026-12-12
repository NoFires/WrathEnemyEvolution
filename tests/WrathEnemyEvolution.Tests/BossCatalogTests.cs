using System;
using System.Linq;
using WrathEnemyEvolution.Core;
using Xunit;

namespace WrathEnemyEvolution.Tests
{
    public sealed class BossCatalogTests
    {
        [Theory]
        [InlineData(11.9f, false, 1f)]
        [InlineData(12f, false, 0.35f)]
        [InlineData(13f, true, 1f)]
        [InlineData(17.9f, false, 0.35f)]
        [InlineData(18f, false, 1f)]
        public void HuntNeverBoostsPrunedScoresOrActsDuringWarning(float now, bool marked, float expected)
        {
            Assert.Equal(expected, BossPhaseMachine.HuntWeight(now, 12f, marked));
        }

        [Theory]
        [InlineData(BossId.PlayfulDarkness, "MidnightFane")]
        [InlineData(BossId.HundredFaces, "KohhDungeon")]
        [InlineData(BossId.Blightmaw, "DrezenCitadel_Level2")]
        [InlineData(BossId.MinaghoDrezen, "DrezenCitadel_Level2")]
        [InlineData(BossId.StauntonVane, "DrezenCitadel_Level2")]
        [InlineData(BossId.Melazmera, "ColyphyrDungeon")]
        [InlineData(BossId.Areshkagal, "AreshkagalDungeon")]
        [InlineData(BossId.PatheticQuasit, "AlushinyrraMediumCity")]
        [InlineData(BossId.Mephistopheles, "BastionOfJustice")]
        [InlineData(BossId.Mephistopheles, "AzataIsland")]
        [InlineData(BossId.Khorramzadeh, "ThresholdOutdoor")]
        public void CampaignBossesCannotLeakIntoDlcOrFlashbacks(BossId id, string expectedArea)
        {
            Assert.True(BossCatalog.MatchesArea(id, expectedArea));
            Assert.False(BossCatalog.MatchesArea(id, "Aeon_MidnightFaneInThePast"));
            Assert.False(BossCatalog.MatchesArea(id, null));
        }

        [Theory]
        [InlineData(BossId.PlayfulDarkness, "DLC3_DarknessLair")]
        [InlineData(BossId.HundredFaces, "DrezenCapital")]
        [InlineData(BossId.Hepzamirah, "TheIvoryLabyrinth")]
        [InlineData(BossId.Areshkagal, "GlobalPuzzle_AreshkaArena")]
        [InlineData(BossId.Mephistopheles, "DrezenCapital")]
        [InlineData(BossId.Mephistopheles, "ThresholdOutdoor")]
        [InlineData(BossId.Areelu, "ThresholdOutdoor")]
        [InlineData(BossId.Deskari, "ThresholdIndoor_SecondFloor")]
        [InlineData(BossId.Baphomet, "ThresholdIndoor_SecondFloor")]
        [InlineData(BossId.Khorramzadeh, "ThresholdIndoor")]
        public void SharedBlueprintReferencesAreNotAutomaticallyBossEncounters(BossId id, string area)
        {
            Assert.False(BossCatalog.MatchesArea(id, area));
        }

        [Fact]
        public void CoreOverloadCanDisarmTheEntireChargingWindow()
        {
            var core = BossCatalog.Encounters[BossId.HundredFaces];
            Assert.True(core.Phases[0].TelegraphRadiusMeters > 0f);
            Assert.InRange(core.Phases[0].TelegraphDelaySeconds, 2.5f, 6f);
            var state = new BossRuntimeState();
            Assert.False(BossPhaseMachine.IsCounterplayActive(core, state, 10f));
            Assert.True(BossPhaseMachine.TryTriggerCounterplay(core, state, BossCounterplayKind.CoreOverloadOnElectricity, 12f));
            Assert.True(BossPhaseMachine.IsCounterplayActive(core, state, 19f));
            Assert.False(BossPhaseMachine.IsCounterplayActive(core, state, 12f + core.CounterplayIcdSeconds));
        }

        [Fact]
        public void FinalTideUsesThreeDistinctDodgeWindowsButKhorramzadehKeepsLightning()
        {
            var tide = BossCatalog.Encounters[BossId.Areelu].Phases[1];
            var storm = BossCatalog.Encounters[BossId.Khorramzadeh].Phases[0];
            var queue = new BossTelegraphQueue();
            queue.Enqueue(tide, 10f);
            Assert.NotEqual(storm.EffectKind, tide.EffectKind);
            for (int i = 0; i < 3; i++)
            {
                Assert.Same(tide, queue.Ready(10f + i * 8f));
                Assert.Equal(i, queue.PulseIndex);
                queue.Advance(10f + i * 8f);
            }
            Assert.Null(queue.Ready(100f));
            queue.Enqueue(storm, 110f);
            Assert.Equal(0, queue.PulseIndex);
        }

        [Theory]
        [InlineData(2.9f, true, false, true)]
        [InlineData(3f, true, false, true)]
        [InlineData(3.1f, true, false, false)]
        [InlineData(2f, false, false, false)]
        [InlineData(1f, true, true, false)]
        public void ShadowHuntCanBeBlockedByAnAdjacentVisibleAlly(float distance, bool visible, bool summon, bool expected)
        {
            Assert.Equal(expected, BossPhaseMachine.CanGuardHunt(distance, visible, summon));
        }

        [Fact]
        public void DrezenDamageAlertsOnlyTheOtherBossAndDeathDoesNotRepeatIt()
        {
            var staunton = BossCatalog.Encounters[BossId.StauntonVane];
            var minagho = BossCatalog.Encounters[BossId.MinaghoDrezen];
            var stauntonState = new BossRuntimeState();
            var minaghoState = new BossRuntimeState();

            Assert.False(staunton.AllowDifficultyStatScaling);
            Assert.False(minagho.AllowDifficultyStatScaling);
            Assert.Null(BossPhaseMachine.EvaluateHpTransition(staunton, stauntonState, 0.45f));
            Assert.Null(BossPhaseMachine.EvaluatePartnerTrigger(minagho, minaghoState, 0.51f));
            Assert.Same(minagho.Phases[0], BossPhaseMachine.EvaluatePartnerTrigger(minagho, minaghoState, 0.45f));
            Assert.Null(BossPhaseMachine.EvaluatePartnerTrigger(minagho, minaghoState, 0f));
            Assert.Empty(stauntonState.TriggeredPhaseIds);
            Assert.Same(staunton.Phases[0], BossPhaseMachine.EvaluatePartnerTrigger(staunton, stauntonState, 0f));
        }

        [Fact]
        public void OnlyXanthirsTwoElementCounterGetsAFullRoundToReact()
        {
            var swarm = BossCatalog.Encounters[BossId.Xanthir].Phases[0];
            Assert.Equal(6f, swarm.TelegraphDelaySeconds);
            Assert.Equal(2.5f, BossCatalog.Encounters[BossId.Jeslyn].Phases[0].TelegraphDelaySeconds);
            Assert.Equal(2.5f, BossCatalog.Encounters[BossId.Deskari].Phases[0].TelegraphDelaySeconds);
        }

        [Fact]
        public void SimultaneousThresholdsGiveABreathAfterTheFirstBlast()
        {
            var phases = BossCatalog.Encounters[BossId.Areelu].Phases;
            var queue = new BossTelegraphQueue();
            queue.Enqueue(phases[0], 10f);
            queue.Enqueue(phases[1], 10f);
            queue.Advance(10f);
            Assert.Null(queue.Ready(12.99f));
            Assert.Same(phases[1], queue.Ready(13f));
        }

        [Fact]
        public void NewThresholdDuringAPulseCannotSkipRecoveryButCancellationResetsIt()
        {
            var phases = BossCatalog.Encounters[BossId.Baphomet].Phases;
            var queue = new BossTelegraphQueue();
            queue.Enqueue(phases[0], 10f);
            queue.Advance(10f);
            queue.Enqueue(phases[1], 11f);
            Assert.Null(queue.Ready(12.6f));
            queue.Clear();
            queue.Enqueue(phases[0], 12.7f);
            Assert.Same(phases[0], queue.Ready(12.7f));
        }

        [Theory]
        [InlineData(BossId.Khorramzadeh, 0, 3)]
        [InlineData(BossId.PatheticQuasit, 0, 2)]
        [InlineData(BossId.Areelu, 1, 3)]
        public void BarragesPreferFreshTargetsAndForgetThemWhenFinished(BossId id, int index, int total)
        {
            var phase = BossCatalog.Encounters[id].Phases[index];
            var queue = new BossTelegraphQueue();
            queue.Enqueue(phase, 0f);
            Assert.Equal(total, BossTelegraphQueue.PulseCount(phase.EffectKind));
            queue.Advance(0f, "distant");
            Assert.True(queue.TargetScore("near", 1f) > queue.TargetScore("distant", 18f));
            Assert.True(queue.TargetScore("distant", 18f) > float.NegativeInfinity);
            queue.Advance(8f, "near");
            if (total == 3)
            {
                Assert.True(queue.TargetScore("third", 2f) > queue.TargetScore("distant", 18f));
                queue.Advance(16f, "third");
            }
            Assert.Equal(18f, queue.TargetScore("distant", 18f));
            queue.Enqueue(phase, 30f);
            queue.Advance(30f, "near");
            queue.Clear();
            Assert.Equal(1f, queue.TargetScore("near", 1f));
        }

        [Fact]
        public void HardControlInterruptsTheEntireBarrageButKeepsTheNextIndependentPhase()
        {
            var storm = BossCatalog.Encounters[BossId.Khorramzadeh].Phases[0];
            var next = BossCatalog.Encounters[BossId.Areelu].Phases[0];
            var queue = new BossTelegraphQueue();
            queue.Enqueue(storm, 0f);
            queue.Enqueue(next, 0f);
            queue.Advance(0f, "ally");
            queue.FinishPulse(storm, 1f, interrupted: true);
            Assert.Equal(0, queue.PulseIndex);
            Assert.Equal(6f, queue.TargetScore("ally", 6f));
            Assert.Null(queue.Ready(1.49f));
            Assert.Same(next, queue.Ready(1.5f));
        }

        [Fact]
        public void ADelayedImpactStillLeavesHalfASecondBeforeTheNextWarning()
        {
            var phases = BossCatalog.Encounters[BossId.Areelu].Phases;
            var queue = new BossTelegraphQueue();
            queue.Enqueue(phases[0], 0f);
            queue.Enqueue(phases[1], 0f);
            queue.Advance(0f);
            queue.FinishPulse(phases[0], 3.2f, interrupted: false);
            Assert.Null(queue.Ready(3.69f));
            Assert.Same(phases[1], queue.Ready(3.7f));
            queue.Advance(3.7f, "ally");
            queue.FinishPulse(phases[1], 6.3f, interrupted: false);
            Assert.Null(queue.Ready(11.6f));
            Assert.Same(phases[1], queue.Ready(11.7f));
        }

        [Fact]
        public void ShadowHuntPrefersAnInjuredBacklinerButDoesNotIgnoreDistance()
        {
            Assert.True(BossPhaseMachine.HuntScore(12f, 0.3f) > BossPhaseMachine.HuntScore(14f, 1f));
            Assert.True(BossPhaseMachine.HuntScore(14f, 1f) > BossPhaseMachine.HuntScore(2f, 0.1f));
            Assert.Equal(BossPhaseMachine.HuntScore(8f, 1f), BossPhaseMachine.HuntScore(8f, 1.3f));
        }

        [Fact]
        public void XanthirSwarmRequiresTwoDifferentElementsDuringTheWarning()
        {
            var state = new BossRuntimeState { BossId = BossId.Xanthir };
            Assert.False(BossPhaseMachine.TryScatterSwarm(state, 0));
            Assert.False(BossPhaseMachine.TryScatterSwarm(state, 0));
            Assert.True(BossPhaseMachine.TryScatterSwarm(state, 1));
            var deskari = new BossRuntimeState { BossId = BossId.Deskari };
            Assert.False(BossPhaseMachine.TryScatterSwarm(deskari, 0));
            Assert.False(BossPhaseMachine.TryScatterSwarm(deskari, 1));
        }

        [Fact]
        public void RapidThresholdHitsKeepBothTelegraphsAndAllStormPulses()
        {
            var def = BossCatalog.Encounters[BossId.Areelu];
            var state = new BossRuntimeState();
            var queue = new BossTelegraphQueue();
            queue.Enqueue(BossPhaseMachine.EvaluateHpTransition(def, state, 0.60f), 10f);
            queue.Enqueue(BossPhaseMachine.EvaluateHpTransition(def, state, 0.25f), 10f);

            Assert.Same(def.Phases[0], queue.Ready(10f));
            Assert.Same(def.Phases[0], queue.Ready(14f));
            queue.Advance(14f);
            Assert.Same(def.Phases[1], queue.Ready(17f));
            queue.Advance(17f);
            Assert.Null(queue.Ready(24.9f));
            Assert.Same(def.Phases[1], queue.Ready(25f));
            queue.Advance(25f);
            Assert.Same(def.Phases[1], queue.Ready(33f));
            queue.Advance(33f);
            Assert.Null(queue.Ready(100f));
        }

        [Fact]
        public void CancelDropsBothScheduledAndWaitingPulses()
        {
            var queue = new BossTelegraphQueue();
            var phase = BossCatalog.Encounters[BossId.PatheticQuasit].Phases[0];
            queue.Enqueue(phase, 1f);
            queue.Advance(1f);
            queue.Enqueue(phase, 2f);
            queue.Clear();
            Assert.Null(queue.Ready(20f));
        }

        [Fact]
        public void EveryBossHasReachableLocalizedPhasesAndCannotRefireAfterHealing()
        {
            var catalog = BossCatalog.Encounters;
            Assert.Equal(19, catalog.Count);
            foreach (BossId id in Enum.GetValues(typeof(BossId)))
            {
                if (id == BossId.None)
                    continue;

                var def = catalog[id];
                Assert.Equal(id, def.BossId);
                Assert.NotEmpty(def.Phases);
                var state = new BossRuntimeState { BossId = id };
                float previous = 100f;
                foreach (var phase in def.Phases)
                {
                    Assert.InRange(phase.ThresholdPercent, 1f, previous - 1f);
                    Assert.NotEqual(BossActionEffectKind.None, phase.EffectKind);
                    Assert.False(string.IsNullOrWhiteSpace(phase.BarkCn));
                    Assert.False(string.IsNullOrWhiteSpace(phase.BarkEn));
                    Assert.Null(BossPhaseMachine.EvaluateHpTransition(def, state, (phase.ThresholdPercent + 1) / 100f));
                    Assert.Same(phase, def.PartnerBossId == BossId.None
                        ? BossPhaseMachine.EvaluateHpTransition(def, state, phase.ThresholdPercent / 100f)
                        : BossPhaseMachine.EvaluatePartnerTrigger(def, state, phase.ThresholdPercent / 100f));
                    Assert.Null(BossPhaseMachine.EvaluateHpTransition(def, state, 1f));
                    Assert.Null(BossPhaseMachine.EvaluateHpTransition(def, state, phase.ThresholdPercent / 100f));
                    previous = phase.ThresholdPercent;
                }
                Assert.True(BossPhaseMachine.IsFinalPhase(def, state));
            }
        }

        [Fact]
        public void StoryBossesAreOptInWithNoScalingOrKillInterception()
        {
            var sensitive = BossCatalog.Encounters.Values.Where(def => def.StorySensitive).ToArray();
            Assert.Equal(5, sensitive.Length);
            foreach (var def in sensitive)
            {
                Assert.False(BossPhaseMachine.IsEncounterEnabled(def, SafetyGatePhase.ActiveFull, true, false));
                Assert.True(BossPhaseMachine.IsEncounterEnabled(def, SafetyGatePhase.ActiveFull, false, true));
                Assert.False(def.AllowDifficultyStatScaling);
                Assert.False(BossPhaseMachine.EvaluateDeathBreaker(def, new BossRuntimeState(),
                    BossDeathProtectionMode.PhaseDeathBreaker, 0, 500, 500).Intercepted);
            }
        }

        [Fact]
        public void OnlyGuardEncountersCanCallLimitedReinforcements()
        {
            foreach (var boss in BossCatalog.Encounters.Values)
            {
                int limit = BossPhaseMachine.GuardCount(boss.BossId, true, false);
                Assert.InRange(limit, 0, 2);
                Assert.Equal(0, BossPhaseMachine.GuardCount(boss.BossId, false, false));
                Assert.Equal(0, BossPhaseMachine.GuardCount(boss.BossId, true, true));
                if (boss.StorySensitive || boss.AllowInPrologueWithToggle)
                    Assert.Equal(0, limit);
            }
            Assert.Equal(2, BossPhaseMachine.GuardCount(BossId.Blightmaw, true, false));
            Assert.Equal(2, BossPhaseMachine.GuardCount(BossId.Mephistopheles, true, false));
        }

        [Fact]
        public void WaterTrialIsTheOnlyPrologueException()
        {
            foreach (var def in BossCatalog.Encounters.Values)
            {
                Assert.False(BossPhaseMachine.IsEncounterEnabled(def, SafetyGatePhase.PrologueSilent, false, true));
                Assert.Equal(def.BossId == BossId.WaterElemental,
                    BossPhaseMachine.IsEncounterEnabled(def, SafetyGatePhase.PrologueSilent, true, true));
            }
            Assert.False(BossCatalog.Encounters[BossId.WaterElemental].AllowDifficultyStatScaling);
        }

        [Theory]
        [InlineData(BossId.MarketNabasu, "KenabresBurning")]
        [InlineData(BossId.Deskari, "Iz")]
        [InlineData(BossId.Areelu, "ThresholdIndoor")]
        [InlineData(BossId.Baphomet, "ColyphyrDungeon")]
        [InlineData(BossId.WaterElemental, "Prologue_Labyrinth")]
        public void ReusedActorsAreRestrictedToTheirEncounter(BossId id, string area)
        {
            Assert.True(BossCatalog.MatchesArea(id, area));
            Assert.False(BossCatalog.MatchesArea(id, null));
            Assert.False(BossCatalog.MatchesArea(id, "Unrelated"));
        }

        [Theory]
        [InlineData(1, 0, 1, true)]
        [InlineData(2, 0, 1, false)]
        [InlineData(0, 0, -1, false)]
        [InlineData(0, 3, 1, false)]
        [InlineData(0, 0, 12.1f, false)]
        [InlineData(float.NaN, 0, 1, false)]
        public void FixedConeDoesNotHitBehindOrAcrossFloors(float x, float y, float z, bool expected)
        {
            Assert.Equal(expected, BossPhaseMachine.InsideTelegraph(x, y, z, 12f, 0f, 1f));
        }

        [Fact]
        public void InvalidRadiusOrPointCannotHitInCircle()
        {
            Assert.False(BossPhaseMachine.InsideTelegraph(float.NaN, 0, 1, 4f, null, null));
            Assert.False(BossPhaseMachine.InsideTelegraph(1, 0, 1, float.NaN, null, null));
        }
    }
}
