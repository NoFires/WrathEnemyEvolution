using System;
using System.Collections.Generic;
using System.Linq;
using WrathEnemyEvolution.Core;
using Xunit;

namespace WrathEnemyEvolution.Tests
{
    public sealed class TurnBasedCounterplayPolicyTests
    {
        private static bool ContainsCjk(string text) =>
            !string.IsNullOrEmpty(text) && text.Any(c => c >= '\u4E00' && c <= '\u9FFF');

        private static bool ContainsAsciiLetter(string text) =>
            !string.IsNullOrEmpty(text) && text.Any(c => (c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z'));

        // =====================================================================
        // 1. Constants, Enum Ordinals & Readonly Struct Contracts
        // =====================================================================

        [Fact]
        public void ConstantsAndEnumOrdinals_MatchSpecSection82()
        {
            Assert.Equal(12.0f, TurnBasedCounterplayPolicy.PrepBuffSafetyDurationSeconds);

            Assert.Equal(0, (int)TurnBasedModeTransition.None);
            Assert.Equal(1, (int)TurnBasedModeTransition.EnteredTurnBased);
            Assert.Equal(2, (int)TurnBasedModeTransition.ExitedTurnBased);

            Assert.Equal(0, (int)TurnBasedPrepKind.None);
            Assert.Equal(1, (int)TurnBasedPrepKind.BossTelegraph);
            Assert.Equal(2, (int)TurnBasedPrepKind.BossShadowHunt);
            Assert.Equal(3, (int)TurnBasedPrepKind.EliteApexTrample);
            Assert.Equal(4, (int)TurnBasedPrepKind.EliteDeathEmbers);

            Assert.Equal(0, (int)TurnBasedResolutionAction.Wait);
            Assert.Equal(1, (int)TurnBasedResolutionAction.Resolve);
            Assert.Equal(2, (int)TurnBasedResolutionAction.InterruptWithPayoff);
            Assert.Equal(3, (int)TurnBasedResolutionAction.CancelSilently);
        }

        [Fact]
        public void ReadonlyStructs_PreserveConstructorFields()
        {
            var ticket = new TurnBasedPrepTicket(
                TurnBasedPrepKind.BossTelegraph,
                "boss-42",
                armedRound: 3,
                waveNumber: 2,
                totalWaves: 3,
                armedDuringOwnerTurn: true);

            Assert.Equal(TurnBasedPrepKind.BossTelegraph, ticket.Kind);
            Assert.Equal("boss-42", ticket.OwnerUnitId);
            Assert.Equal(3, ticket.ArmedRound);
            Assert.Equal(2, ticket.WaveNumber);
            Assert.Equal(3, ticket.TotalWaves);
            Assert.True(ticket.ArmedDuringOwnerTurn);

            var decision = new TurnBasedResolutionDecision(
                TurnBasedResolutionAction.InterruptWithPayoff,
                awardPayoff: true,
                cancelFollowUpWaves: true,
                reasonCode: "cc_interrupt");

            Assert.Equal(TurnBasedResolutionAction.InterruptWithPayoff, decision.Action);
            Assert.True(decision.AwardPayoff);
            Assert.True(decision.CancelFollowUpWaves);
            Assert.Equal("cc_interrupt", decision.ReasonCode);
        }

        // =====================================================================
        // 2. Mode Transition Reconciliation & Zone Clearing
        // =====================================================================

        [Theory]
        [InlineData(null, true, TurnBasedModeTransition.None)]
        [InlineData(null, false, TurnBasedModeTransition.None)]
        [InlineData(true, true, TurnBasedModeTransition.None)]
        [InlineData(false, false, TurnBasedModeTransition.None)]
        [InlineData(false, true, TurnBasedModeTransition.EnteredTurnBased)]
        [InlineData(true, false, TurnBasedModeTransition.ExitedTurnBased)]
        public void ReconcileModeSwitch_MatchesAllPossibleTransitions(
            bool? previousTurnBased,
            bool currentTurnBased,
            TurnBasedModeTransition expected)
        {
            Assert.Equal(
                expected,
                TurnBasedCounterplayPolicy.ReconcileModeSwitch(previousTurnBased, currentTurnBased));
        }

        [Theory]
        [InlineData(TurnBasedModeTransition.None, false, false)]
        [InlineData(TurnBasedModeTransition.None, true, false)]
        [InlineData(TurnBasedModeTransition.EnteredTurnBased, false, true)]
        [InlineData(TurnBasedModeTransition.EnteredTurnBased, true, false)]
        [InlineData(TurnBasedModeTransition.ExitedTurnBased, true, true)]
        [InlineData(TurnBasedModeTransition.ExitedTurnBased, false, false)]
        [InlineData((TurnBasedModeTransition)(-1), false, false)]
        [InlineData((TurnBasedModeTransition)(-1), true, false)]
        [InlineData((TurnBasedModeTransition)99, false, false)]
        [InlineData((TurnBasedModeTransition)99, true, false)]
        public void ShouldClearActiveZoneOnTransition_ClearsOnlyOppositeModeZones(
            TurnBasedModeTransition transition,
            bool zoneIsTurnBased,
            bool expectedClear)
        {
            Assert.Equal(
                expectedClear,
                TurnBasedCounterplayPolicy.ShouldClearActiveZoneOnTransition(transition, zoneIsTurnBased));
        }

        [Fact]
        public void ModeSwitchFlipFlopSequence_IsDeterministicAndIgnoresRedundantCallbacks()
        {
            // Simulates real WOTR callbacks including initial startup and redundant
            // UpdateMandatoryTurnBasedModeState invocations in the middle of a round.
            var sequence = new[] { false, false, true, true, true, false, false, true, false, true };
            var expectedTransitions = new[]
            {
                TurnBasedModeTransition.None,             // null -> false
                TurnBasedModeTransition.None,             // false -> false (redundant)
                TurnBasedModeTransition.EnteredTurnBased, // false -> true
                TurnBasedModeTransition.None,             // true -> true (redundant: MUST NOT wipe TB zone!)
                TurnBasedModeTransition.None,             // true -> true (redundant)
                TurnBasedModeTransition.ExitedTurnBased,  // true -> false
                TurnBasedModeTransition.None,             // false -> false (redundant)
                TurnBasedModeTransition.EnteredTurnBased, // false -> true
                TurnBasedModeTransition.ExitedTurnBased,  // true -> false
                TurnBasedModeTransition.EnteredTurnBased  // false -> true
            };

            bool? previous = null;
            bool hasRtwpZone = true;
            bool hasTbZone = false;

            for (int i = 0; i < sequence.Length; i++)
            {
                bool current = sequence[i];
                TurnBasedModeTransition transition = TurnBasedCounterplayPolicy.ReconcileModeSwitch(previous, current);
                Assert.Equal(expectedTransitions[i], transition);

                if (hasRtwpZone && TurnBasedCounterplayPolicy.ShouldClearActiveZoneOnTransition(transition, zoneIsTurnBased: false))
                    hasRtwpZone = false;
                if (hasTbZone && TurnBasedCounterplayPolicy.ShouldClearActiveZoneOnTransition(transition, zoneIsTurnBased: true))
                    hasTbZone = false;

                // After entering TB on index 2, arm a TB zone and verify redundant true->true callbacks preserve it.
                if (i == 2)
                {
                    Assert.False(hasRtwpZone);
                    hasTbZone = true;
                }
                else if (i == 3 || i == 4)
                {
                    Assert.True(hasTbZone);
                }
                else if (i == 5)
                {
                    Assert.False(hasTbZone);
                    hasRtwpZone = true;
                }
                else if (i == 6)
                {
                    Assert.True(hasRtwpZone);
                }
                else if (i == 7)
                {
                    Assert.False(hasRtwpZone);
                    hasTbZone = true;
                }
                else if (i == 8)
                {
                    Assert.False(hasTbZone);
                }

                previous = current;
            }
        }

        // =====================================================================
        // 3. Flow & Elite Ground Affix Gating (Full 2x2 Truth Tables)
        // =====================================================================

        [Theory]
        [InlineData(false, false, false)]
        [InlineData(false, true, false)]
        [InlineData(true, false, false)]
        [InlineData(true, true, true)]
        public void ShouldUseTurnBasedFlow_FullTruthTable(
            bool isTurnBasedCombat,
            bool enableTurnBasedCounterplay,
            bool expected)
        {
            Assert.Equal(
                expected,
                TurnBasedCounterplayPolicy.ShouldUseTurnBasedFlow(isTurnBasedCombat, enableTurnBasedCounterplay));
        }

        [Theory]
        [InlineData(false, false, true)]
        [InlineData(false, true, true)]
        [InlineData(true, false, false)]
        [InlineData(true, true, true)]
        public void AllowEliteGroundAffix_FullTruthTable(
            bool isTurnBasedCombat,
            bool enableTurnBasedCounterplay,
            bool expected)
        {
            Assert.Equal(
                expected,
                TurnBasedCounterplayPolicy.AllowEliteGroundAffix(isTurnBasedCombat, enableTurnBasedCounterplay));
        }

        // =====================================================================
        // 4. Ticket Creation & Boundary Clamping
        // =====================================================================

        [Fact]
        public void CreateTicket_DefaultsAndPreservation()
        {
            var ticket = TurnBasedCounterplayPolicy.CreateTicket(
                TurnBasedPrepKind.BossTelegraph,
                "unit-water-elemental",
                currentRound: 2);

            Assert.Equal(TurnBasedPrepKind.BossTelegraph, ticket.Kind);
            Assert.Equal("unit-water-elemental", ticket.OwnerUnitId);
            Assert.Equal(2, ticket.ArmedRound);
            Assert.Equal(1, ticket.WaveNumber);
            Assert.Equal(1, ticket.TotalWaves);
            Assert.False(ticket.ArmedDuringOwnerTurn);

            var flagged = TurnBasedCounterplayPolicy.CreateTicket(
                TurnBasedPrepKind.BossShadowHunt,
                "unit-playful-darkness",
                currentRound: 0,
                waveNumber: 2,
                totalWaves: 3,
                armedDuringOwnerTurn: true);

            Assert.Equal(TurnBasedPrepKind.BossShadowHunt, flagged.Kind);
            Assert.Equal("unit-playful-darkness", flagged.OwnerUnitId);
            Assert.Equal(0, flagged.ArmedRound);
            Assert.Equal(2, flagged.WaveNumber);
            Assert.Equal(3, flagged.TotalWaves);
            Assert.True(flagged.ArmedDuringOwnerTurn);
        }

        [Theory]
        [InlineData(null, -1, 0, 0, "", 0, 1, 1)]
        [InlineData(null, int.MinValue, int.MinValue, int.MinValue, "", 0, 1, 1)]
        [InlineData("boss", -5, 5, -3, "boss", 0, 1, 1)]
        [InlineData("boss", 0, 0, 3, "boss", 0, 1, 3)]
        [InlineData("boss", 1, -2, 4, "boss", 1, 1, 4)]
        [InlineData("boss", 4, 7, 3, "boss", 4, 3, 3)]
        [InlineData("boss", int.MaxValue, int.MaxValue, 5, "boss", int.MaxValue, 5, 5)]
        [InlineData("boss", 2, 1, 0, "boss", 2, 1, 1)]
        [InlineData("", 3, 2, 2, "", 3, 2, 2)]
        public void CreateTicket_ClampsRoundsWavesAndNullOwnerId(
            string ownerUnitId,
            int currentRound,
            int waveNumber,
            int totalWaves,
            string expectedOwnerId,
            int expectedRound,
            int expectedWave,
            int expectedTotal)
        {
            var ticket = TurnBasedCounterplayPolicy.CreateTicket(
                TurnBasedPrepKind.BossTelegraph,
                ownerUnitId,
                currentRound,
                waveNumber,
                totalWaves,
                armedDuringOwnerTurn: true);

            Assert.Equal(expectedOwnerId, ticket.OwnerUnitId);
            Assert.Equal(expectedRound, ticket.ArmedRound);
            Assert.Equal(expectedWave, ticket.WaveNumber);
            Assert.Equal(expectedTotal, ticket.TotalWaves);
            Assert.True(ticket.ArmedDuringOwnerTurn);
        }

        [Fact]
        public void CreateTicket_PropertyBasedClampingInvariants()
        {
            var rng = new Random(20261213);
            var kinds = new[]
            {
                TurnBasedPrepKind.None,
                TurnBasedPrepKind.BossTelegraph,
                TurnBasedPrepKind.BossShadowHunt,
                TurnBasedPrepKind.EliteApexTrample,
                TurnBasedPrepKind.EliteDeathEmbers
            };

            for (int i = 0; i < 200; i++)
            {
                var kind = kinds[rng.Next(kinds.Length)];
                string ownerId = rng.Next(4) == 0 ? null : $"unit-{rng.Next(1000)}";
                int round = rng.Next(-50, 50);
                int wave = rng.Next(-10, 20);
                int total = rng.Next(-10, 15);
                bool duringTurn = rng.Next(2) == 1;

                var ticket = TurnBasedCounterplayPolicy.CreateTicket(kind, ownerId, round, wave, total, duringTurn);

                Assert.Equal(kind, ticket.Kind);
                Assert.NotNull(ticket.OwnerUnitId);
                Assert.True(ticket.ArmedRound >= 0);
                Assert.True(ticket.TotalWaves >= 1);
                Assert.InRange(ticket.WaveNumber, 1, ticket.TotalWaves);
                Assert.Equal(duringTurn, ticket.ArmedDuringOwnerTurn);
            }
        }

        // =====================================================================
        // 5. Boss Telegraph 1-Round Lifecycle
        // =====================================================================

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void BossTelegraph_MidRoundTick_WaitsWhileFightingAndCanAct(bool ownerInsideTelegraph)
        {
            var ticket = TurnBasedCounterplayPolicy.CreateTicket(TurnBasedPrepKind.BossTelegraph, "boss-1", 1, 1, 3);

            var decision = TurnBasedCounterplayPolicy.EvaluateMidRoundTick(
                ticket,
                enabled: true,
                ownerFighting: true,
                ownerCanAct: true,
                ownerInsideTelegraph: ownerInsideTelegraph);

            Assert.Equal(TurnBasedResolutionAction.Wait, decision.Action);
            Assert.False(decision.AwardPayoff);
            Assert.False(decision.CancelFollowUpWaves);
            Assert.Equal("wait_owner_turn", decision.ReasonCode);
        }

        [Fact]
        public void BossTelegraph_MidRoundTick_HardCcInterruptsWithPayoffAndCancelsWaves()
        {
            var ticket = TurnBasedCounterplayPolicy.CreateTicket(TurnBasedPrepKind.BossTelegraph, "boss-1", 1, 1, 3);

            var decision = TurnBasedCounterplayPolicy.EvaluateMidRoundTick(
                ticket,
                enabled: true,
                ownerFighting: true,
                ownerCanAct: false);

            Assert.Equal(TurnBasedResolutionAction.InterruptWithPayoff, decision.Action);
            Assert.True(decision.AwardPayoff);
            Assert.True(decision.CancelFollowUpWaves);
            Assert.Equal("cc_interrupt", decision.ReasonCode);
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void BossTelegraph_MidRoundTick_NotFightingCancelsSilentlyWithoutPayoff_F2Safety(bool ownerCanAct)
        {
            var ticket = TurnBasedCounterplayPolicy.CreateTicket(TurnBasedPrepKind.BossTelegraph, "boss-1", 2, 2, 3);

            var decision = TurnBasedCounterplayPolicy.EvaluateMidRoundTick(
                ticket,
                enabled: true,
                ownerFighting: false,
                ownerCanAct: ownerCanAct);

            Assert.Equal(TurnBasedResolutionAction.CancelSilently, decision.Action);
            Assert.False(decision.AwardPayoff);
            Assert.True(decision.CancelFollowUpWaves);
            Assert.Equal("owner_not_fighting", decision.ReasonCode);
        }

        [Theory]
        [InlineData(true, true)]
        [InlineData(true, false)]
        [InlineData(false, true)]
        [InlineData(false, false)]
        public void BossTelegraph_MidRoundTick_DisabledCancelsSilentlyAndCancelsWaves(
            bool ownerFighting,
            bool ownerCanAct)
        {
            var ticket = TurnBasedCounterplayPolicy.CreateTicket(TurnBasedPrepKind.BossTelegraph, "boss-1", 2, 1, 3);

            var decision = TurnBasedCounterplayPolicy.EvaluateMidRoundTick(
                ticket,
                enabled: false,
                ownerFighting: ownerFighting,
                ownerCanAct: ownerCanAct);

            Assert.Equal(TurnBasedResolutionAction.CancelSilently, decision.Action);
            Assert.False(decision.AwardPayoff);
            Assert.True(decision.CancelFollowUpWaves);
            Assert.Equal("disabled", decision.ReasonCode);
        }

        [Theory]
        [InlineData("ally-1")]
        [InlineData("BOSS-1")] // Ordinal case-sensitive check
        [InlineData("boss-1 ")]
        [InlineData("")]
        [InlineData(null)]
        public void BossTelegraph_OwnerTurnStart_OtherUnitTurnAlwaysWaits(string actingUnitId)
        {
            var ticket = TurnBasedCounterplayPolicy.CreateTicket(TurnBasedPrepKind.BossTelegraph, "boss-1", 1, 1, 3);

            var decision = TurnBasedCounterplayPolicy.EvaluateOwnerTurnStart(
                ticket,
                actingUnitId,
                enabled: true,
                ownerFighting: true,
                ownerCanAct: false);

            Assert.Equal(TurnBasedResolutionAction.Wait, decision.Action);
            Assert.False(decision.AwardPayoff);
            Assert.False(decision.CancelFollowUpWaves);
            Assert.Equal("other_unit_turn", decision.ReasonCode);
        }

        [Theory]
        [InlineData("")]
        [InlineData("   ")]
        [InlineData(null)]
        public void BossTelegraph_OwnerTurnStart_BlankOwnerIdNeverMatchesEvenSameActingId(string blankOwnerId)
        {
            var ticket = TurnBasedCounterplayPolicy.CreateTicket(TurnBasedPrepKind.BossTelegraph, blankOwnerId, 1);

            var decision = TurnBasedCounterplayPolicy.EvaluateOwnerTurnStart(
                ticket,
                actingUnitId: ticket.OwnerUnitId,
                enabled: true,
                ownerFighting: true,
                ownerCanAct: true);

            Assert.Equal(TurnBasedResolutionAction.Wait, decision.Action);
            Assert.False(decision.AwardPayoff);
            Assert.False(decision.CancelFollowUpWaves);
            Assert.Equal("other_unit_turn", decision.ReasonCode);
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void BossTelegraph_OwnerTurnStart_ResolvesWhenFightingAndCanAct(bool ownerInsideTelegraph)
        {
            var ticket = TurnBasedCounterplayPolicy.CreateTicket(TurnBasedPrepKind.BossTelegraph, "boss-1", 1, 1, 3);

            var decision = TurnBasedCounterplayPolicy.EvaluateOwnerTurnStart(
                ticket,
                actingUnitId: "boss-1",
                enabled: true,
                ownerFighting: true,
                ownerCanAct: true,
                ownerInsideTelegraph: ownerInsideTelegraph);

            Assert.Equal(TurnBasedResolutionAction.Resolve, decision.Action);
            Assert.False(decision.AwardPayoff);
            Assert.False(decision.CancelFollowUpWaves);
            Assert.Equal("owner_turn_resolve", decision.ReasonCode);
        }

        [Fact]
        public void BossTelegraph_OwnerTurnStart_InterruptsWhenCcAtTurnStart()
        {
            var ticket = TurnBasedCounterplayPolicy.CreateTicket(TurnBasedPrepKind.BossTelegraph, "boss-1", 1, 2, 3);

            var decision = TurnBasedCounterplayPolicy.EvaluateOwnerTurnStart(
                ticket,
                actingUnitId: "boss-1",
                enabled: true,
                ownerFighting: true,
                ownerCanAct: false);

            Assert.Equal(TurnBasedResolutionAction.InterruptWithPayoff, decision.Action);
            Assert.True(decision.AwardPayoff);
            Assert.True(decision.CancelFollowUpWaves);
            Assert.Equal("cc_interrupt", decision.ReasonCode);
        }

        [Theory]
        [InlineData(false, true, true, "disabled")]
        [InlineData(false, false, false, "disabled")]
        [InlineData(true, false, true, "owner_not_fighting")]
        [InlineData(true, false, false, "owner_not_fighting")]
        public void BossTelegraph_OwnerTurnStart_DisabledOrNotFightingCancelsSilently(
            bool enabled,
            bool ownerFighting,
            bool ownerCanAct,
            string expectedReason)
        {
            var ticket = TurnBasedCounterplayPolicy.CreateTicket(TurnBasedPrepKind.BossTelegraph, "boss-1", 1, 2, 3);

            var decision = TurnBasedCounterplayPolicy.EvaluateOwnerTurnStart(
                ticket,
                actingUnitId: "boss-1",
                enabled: enabled,
                ownerFighting: ownerFighting,
                ownerCanAct: ownerCanAct);

            Assert.Equal(TurnBasedResolutionAction.CancelSilently, decision.Action);
            Assert.False(decision.AwardPayoff);
            Assert.True(decision.CancelFollowUpWaves);
            Assert.Equal(expectedReason, decision.ReasonCode);
        }

        [Fact]
        public void BossTelegraph_MultiWaveChainingSimulation_InterruptOnWave2CancelsWave3()
        {
            const string bossId = "khorramzadeh";
            const int totalWaves = 3;

            // Wave 1 armed in round 1
            var wave1 = TurnBasedCounterplayPolicy.CreateTicket(
                TurnBasedPrepKind.BossTelegraph, bossId, currentRound: 1, waveNumber: 1, totalWaves: totalWaves);

            // Player turn starts -> Wait
            Assert.Equal(
                TurnBasedResolutionAction.Wait,
                TurnBasedCounterplayPolicy.EvaluateOwnerTurnStart(wave1, "player-1", true, true, true).Action);

            // Mid-round tick while boss healthy -> Wait
            Assert.Equal(
                TurnBasedResolutionAction.Wait,
                TurnBasedCounterplayPolicy.EvaluateMidRoundTick(wave1, true, true, true).Action);

            // Boss's next turn -> Wave 1 resolves, follow-up waves NOT canceled
            var wave1Resolve = TurnBasedCounterplayPolicy.EvaluateOwnerTurnStart(wave1, bossId, true, true, true);
            Assert.Equal(TurnBasedResolutionAction.Resolve, wave1Resolve.Action);
            Assert.False(wave1Resolve.CancelFollowUpWaves);

            // Chain Wave 2/3
            Assert.True(wave1.WaveNumber < wave1.TotalWaves);
            var wave2 = TurnBasedCounterplayPolicy.CreateTicket(
                TurnBasedPrepKind.BossTelegraph, bossId, currentRound: 2, waveNumber: 2, totalWaves: totalWaves, armedDuringOwnerTurn: true);
            Assert.Equal(2, wave2.WaveNumber);
            Assert.Equal(3, wave2.TotalWaves);

            // Player lands hard CC during Wave 2 prep -> immediate payoff AND cancel Wave 3!
            var wave2Interrupt = TurnBasedCounterplayPolicy.EvaluateMidRoundTick(wave2, true, ownerFighting: true, ownerCanAct: false);
            Assert.Equal(TurnBasedResolutionAction.InterruptWithPayoff, wave2Interrupt.Action);
            Assert.True(wave2Interrupt.AwardPayoff);
            Assert.True(wave2Interrupt.CancelFollowUpWaves);
        }

        // =====================================================================
        // 6. Playful Darkness Shadow Hunt 1-Round Lifecycle
        // =====================================================================

        [Theory]
        [InlineData(true, true)]
        [InlineData(false, true)]
        [InlineData(true, false)]
        [InlineData(false, false)]
        public void BossShadowHunt_MidRoundTick_DefersToOwnerTurnEvenWhenBossIncapacitated(
            bool ownerCanAct,
            bool ownerInsideTelegraph)
        {
            var ticket = TurnBasedCounterplayPolicy.CreateTicket(TurnBasedPrepKind.BossShadowHunt, "playful-darkness", 1);

            var decision = TurnBasedCounterplayPolicy.EvaluateMidRoundTick(
                ticket,
                enabled: true,
                ownerFighting: true,
                ownerCanAct: ownerCanAct,
                ownerInsideTelegraph: ownerInsideTelegraph);

            Assert.Equal(TurnBasedResolutionAction.Wait, decision.Action);
            Assert.False(decision.AwardPayoff);
            Assert.False(decision.CancelFollowUpWaves);
            Assert.Equal("wait_owner_turn", decision.ReasonCode);
        }

        [Theory]
        [InlineData(true, false, "owner_not_fighting")]
        [InlineData(false, true, "disabled")]
        [InlineData(false, false, "disabled")]
        public void BossShadowHunt_MidRoundTick_CancelsSilentlyWhenNotFightingOrDisabled(
            bool enabled,
            bool ownerFighting,
            string expectedReason)
        {
            var ticket = TurnBasedCounterplayPolicy.CreateTicket(TurnBasedPrepKind.BossShadowHunt, "playful-darkness", 1);

            var decision = TurnBasedCounterplayPolicy.EvaluateMidRoundTick(
                ticket,
                enabled: enabled,
                ownerFighting: ownerFighting,
                ownerCanAct: false);

            Assert.Equal(TurnBasedResolutionAction.CancelSilently, decision.Action);
            Assert.False(decision.AwardPayoff);
            Assert.False(decision.CancelFollowUpWaves);
            Assert.Equal(expectedReason, decision.ReasonCode);
        }

        [Fact]
        public void BossShadowHunt_OwnerTurnStart_OtherUnitWaitsAndOwnerTurnResolves()
        {
            var ticket = TurnBasedCounterplayPolicy.CreateTicket(TurnBasedPrepKind.BossShadowHunt, "playful-darkness", 1);

            // Other unit turn -> Wait
            var otherTurn = TurnBasedCounterplayPolicy.EvaluateOwnerTurnStart(
                ticket, "marked-backliner", enabled: true, ownerFighting: true, ownerCanAct: true);
            Assert.Equal(TurnBasedResolutionAction.Wait, otherTurn.Action);
            Assert.Equal("other_unit_turn", otherTurn.ReasonCode);

            // Playful Darkness's turn (both able to act AND incapacitated) -> Resolve so runtime evaluates ClassifyHuntFoilReason
            foreach (bool canAct in new[] { true, false })
            {
                var ownTurn = TurnBasedCounterplayPolicy.EvaluateOwnerTurnStart(
                    ticket, "playful-darkness", enabled: true, ownerFighting: true, ownerCanAct: canAct);
                Assert.Equal(TurnBasedResolutionAction.Resolve, ownTurn.Action);
                Assert.False(ownTurn.AwardPayoff);
                Assert.False(ownTurn.CancelFollowUpWaves);
                Assert.Equal("evaluate_shadow_hunt", ownTurn.ReasonCode);
            }
        }

        [Theory]
        [InlineData(false, true, "disabled")]
        [InlineData(true, false, "owner_not_fighting")]
        public void BossShadowHunt_OwnerTurnStart_DisabledOrNotFightingCancelsSilently(
            bool enabled,
            bool ownerFighting,
            string expectedReason)
        {
            var ticket = TurnBasedCounterplayPolicy.CreateTicket(TurnBasedPrepKind.BossShadowHunt, "playful-darkness", 1);

            var decision = TurnBasedCounterplayPolicy.EvaluateOwnerTurnStart(
                ticket, "playful-darkness", enabled: enabled, ownerFighting: ownerFighting, ownerCanAct: true);

            Assert.Equal(TurnBasedResolutionAction.CancelSilently, decision.Action);
            Assert.False(decision.AwardPayoff);
            Assert.False(decision.CancelFollowUpWaves);
            Assert.Equal(expectedReason, decision.ReasonCode);
        }

        // =====================================================================
        // 7. Elite ApexTrample 1-Round Lifecycle
        // =====================================================================

        [Fact]
        public void EliteApexTrample_MidRoundTick_WaitsWhenFightingCanActAndInside()
        {
            var ticket = TurnBasedCounterplayPolicy.CreateTicket(TurnBasedPrepKind.EliteApexTrample, "elite-1", 2);

            var decision = TurnBasedCounterplayPolicy.EvaluateMidRoundTick(
                ticket,
                enabled: true,
                ownerFighting: true,
                ownerCanAct: true,
                ownerInsideTelegraph: true);

            Assert.Equal(TurnBasedResolutionAction.Wait, decision.Action);
            Assert.False(decision.AwardPayoff);
            Assert.False(decision.CancelFollowUpWaves);
            Assert.Equal("wait_owner_turn", decision.ReasonCode);
        }

        [Fact]
        public void EliteApexTrample_MidRoundTick_CcAndPushOutInterruptWithDistinctReasons()
        {
            var ticket = TurnBasedCounterplayPolicy.CreateTicket(TurnBasedPrepKind.EliteApexTrample, "elite-1", 2);

            var ccInterrupt = TurnBasedCounterplayPolicy.EvaluateMidRoundTick(
                ticket,
                enabled: true,
                ownerFighting: true,
                ownerCanAct: false,
                ownerInsideTelegraph: true);

            var pushInterrupt = TurnBasedCounterplayPolicy.EvaluateMidRoundTick(
                ticket,
                enabled: true,
                ownerFighting: true,
                ownerCanAct: true,
                ownerInsideTelegraph: false);

            var bothInterrupt = TurnBasedCounterplayPolicy.EvaluateMidRoundTick(
                ticket,
                enabled: true,
                ownerFighting: true,
                ownerCanAct: false,
                ownerInsideTelegraph: false);

            Assert.Equal(TurnBasedResolutionAction.InterruptWithPayoff, ccInterrupt.Action);
            Assert.True(ccInterrupt.AwardPayoff);
            Assert.False(ccInterrupt.CancelFollowUpWaves);
            Assert.Equal("cc_interrupt", ccInterrupt.ReasonCode);

            Assert.Equal(TurnBasedResolutionAction.InterruptWithPayoff, pushInterrupt.Action);
            Assert.True(pushInterrupt.AwardPayoff);
            Assert.False(pushInterrupt.CancelFollowUpWaves);
            Assert.Equal("pushed_out", pushInterrupt.ReasonCode);

            Assert.NotEqual(ccInterrupt.ReasonCode, pushInterrupt.ReasonCode);

            Assert.Equal(TurnBasedResolutionAction.InterruptWithPayoff, bothInterrupt.Action);
            Assert.True(bothInterrupt.AwardPayoff);
            Assert.False(bothInterrupt.CancelFollowUpWaves);
            Assert.Equal("cc_interrupt", bothInterrupt.ReasonCode);
        }

        [Theory]
        [InlineData(true, false, true, true, "owner_not_fighting")]
        [InlineData(true, false, false, false, "owner_not_fighting")]
        [InlineData(false, true, false, false, "disabled")]
        [InlineData(false, false, false, false, "disabled")]
        public void EliteApexTrample_MidRoundTick_DeadOrDisabledCancelsSilentlyWithoutPayoff(
            bool enabled,
            bool ownerFighting,
            bool ownerCanAct,
            bool ownerInsideTelegraph,
            string expectedReason)
        {
            var ticket = TurnBasedCounterplayPolicy.CreateTicket(TurnBasedPrepKind.EliteApexTrample, "elite-1", 2);

            var decision = TurnBasedCounterplayPolicy.EvaluateMidRoundTick(
                ticket,
                enabled: enabled,
                ownerFighting: ownerFighting,
                ownerCanAct: ownerCanAct,
                ownerInsideTelegraph: ownerInsideTelegraph);

            Assert.Equal(TurnBasedResolutionAction.CancelSilently, decision.Action);
            Assert.False(decision.AwardPayoff);
            Assert.False(decision.CancelFollowUpWaves);
            Assert.Equal(expectedReason, decision.ReasonCode);
        }

        [Fact]
        public void EliteApexTrample_OwnerTurnStart_FullDecisionMatrix()
        {
            var ticket = TurnBasedCounterplayPolicy.CreateTicket(TurnBasedPrepKind.EliteApexTrample, "elite-1", 2);

            // Another unit's turn -> Wait
            var otherTurn = TurnBasedCounterplayPolicy.EvaluateOwnerTurnStart(
                ticket, "player-1", enabled: true, ownerFighting: true, ownerCanAct: false, ownerInsideTelegraph: false);
            Assert.Equal(TurnBasedResolutionAction.Wait, otherTurn.Action);
            Assert.Equal("other_unit_turn", otherTurn.ReasonCode);

            // Owner's turn, healthy & inside -> Resolve
            var resolve = TurnBasedCounterplayPolicy.EvaluateOwnerTurnStart(
                ticket, "elite-1", enabled: true, ownerFighting: true, ownerCanAct: true, ownerInsideTelegraph: true);
            Assert.Equal(TurnBasedResolutionAction.Resolve, resolve.Action);
            Assert.False(resolve.AwardPayoff);
            Assert.False(resolve.CancelFollowUpWaves);
            Assert.Equal("owner_turn_resolve", resolve.ReasonCode);

            // Owner's turn, CC'd -> InterruptWithPayoff ("cc_interrupt")
            var cc = TurnBasedCounterplayPolicy.EvaluateOwnerTurnStart(
                ticket, "elite-1", enabled: true, ownerFighting: true, ownerCanAct: false, ownerInsideTelegraph: true);
            Assert.Equal(TurnBasedResolutionAction.InterruptWithPayoff, cc.Action);
            Assert.True(cc.AwardPayoff);
            Assert.False(cc.CancelFollowUpWaves);
            Assert.Equal("cc_interrupt", cc.ReasonCode);

            // Owner's turn, pushed out -> InterruptWithPayoff ("pushed_out")
            var pushed = TurnBasedCounterplayPolicy.EvaluateOwnerTurnStart(
                ticket, "elite-1", enabled: true, ownerFighting: true, ownerCanAct: true, ownerInsideTelegraph: false);
            Assert.Equal(TurnBasedResolutionAction.InterruptWithPayoff, pushed.Action);
            Assert.True(pushed.AwardPayoff);
            Assert.False(pushed.CancelFollowUpWaves);
            Assert.Equal("pushed_out", pushed.ReasonCode);

            // Owner's turn, dead/not fighting -> CancelSilently
            var dead = TurnBasedCounterplayPolicy.EvaluateOwnerTurnStart(
                ticket, "elite-1", enabled: true, ownerFighting: false, ownerCanAct: false, ownerInsideTelegraph: false);
            Assert.Equal(TurnBasedResolutionAction.CancelSilently, dead.Action);
            Assert.False(dead.AwardPayoff);
            Assert.False(dead.CancelFollowUpWaves);
            Assert.Equal("owner_not_fighting", dead.ReasonCode);

            // Owner's turn, disabled -> CancelSilently
            var disabled = TurnBasedCounterplayPolicy.EvaluateOwnerTurnStart(
                ticket, "elite-1", enabled: false, ownerFighting: true, ownerCanAct: true, ownerInsideTelegraph: true);
            Assert.Equal(TurnBasedResolutionAction.CancelSilently, disabled.Action);
            Assert.False(disabled.AwardPayoff);
            Assert.False(disabled.CancelFollowUpWaves);
            Assert.Equal("disabled", disabled.ReasonCode);
        }

        // =====================================================================
        // 8. Elite DeathEmbers 1-Round Lifecycle (Round-Driven)
        // =====================================================================

        [Theory]
        [InlineData(false, false, false)]
        [InlineData(false, false, true)]
        [InlineData(false, true, false)]
        [InlineData(false, true, true)]
        [InlineData(true, false, false)]
        [InlineData(true, false, true)]
        [InlineData(true, true, false)]
        [InlineData(true, true, true)]
        public void EliteDeathEmbers_MidRoundTick_AlwaysWaitsWhenEnabledEvenWhenOwnerDead(
            bool ownerFighting,
            bool ownerCanAct,
            bool ownerInsideTelegraph)
        {
            var ticket = TurnBasedCounterplayPolicy.CreateTicket(TurnBasedPrepKind.EliteDeathEmbers, "dying-elite", 2);

            var decision = TurnBasedCounterplayPolicy.EvaluateMidRoundTick(
                ticket,
                enabled: true,
                ownerFighting: ownerFighting,
                ownerCanAct: ownerCanAct,
                ownerInsideTelegraph: ownerInsideTelegraph);

            Assert.Equal(TurnBasedResolutionAction.Wait, decision.Action);
            Assert.False(decision.AwardPayoff);
            Assert.False(decision.CancelFollowUpWaves);
            Assert.Equal("wait_next_round", decision.ReasonCode);
        }

        [Fact]
        public void EliteDeathEmbers_MidRoundTick_DisabledCancelsSilently()
        {
            var ticket = TurnBasedCounterplayPolicy.CreateTicket(TurnBasedPrepKind.EliteDeathEmbers, "dying-elite", 2);

            var decision = TurnBasedCounterplayPolicy.EvaluateMidRoundTick(
                ticket,
                enabled: false,
                ownerFighting: false,
                ownerCanAct: false);

            Assert.Equal(TurnBasedResolutionAction.CancelSilently, decision.Action);
            Assert.False(decision.AwardPayoff);
            Assert.False(decision.CancelFollowUpWaves);
            Assert.Equal("disabled", decision.ReasonCode);
        }

        [Theory]
        [InlineData("dying-elite", true, true)]
        [InlineData("dying-elite", false, false)]
        [InlineData("other-unit", true, false)]
        public void EliteDeathEmbers_OwnerTurnStart_AlwaysWaitsNotTurnDriven(
            string actingUnitId,
            bool enabled,
            bool ownerFighting)
        {
            var ticket = TurnBasedCounterplayPolicy.CreateTicket(TurnBasedPrepKind.EliteDeathEmbers, "dying-elite", 2);

            var decision = TurnBasedCounterplayPolicy.EvaluateOwnerTurnStart(
                ticket,
                actingUnitId,
                enabled: enabled,
                ownerFighting: ownerFighting,
                ownerCanAct: false);

            Assert.Equal(TurnBasedResolutionAction.Wait, decision.Action);
            Assert.False(decision.AwardPayoff);
            Assert.False(decision.CancelFollowUpWaves);
            Assert.Equal("not_turn_driven", decision.ReasonCode);
        }

        [Theory]
        [InlineData(0, 0, true, TurnBasedResolutionAction.Wait, "same_or_earlier_round")]
        [InlineData(0, -1, true, TurnBasedResolutionAction.Wait, "same_or_earlier_round")]
        [InlineData(0, 1, true, TurnBasedResolutionAction.Resolve, "round_start_ignition")] // Surprise Round 0 -> Round 1
        [InlineData(3, 2, true, TurnBasedResolutionAction.Wait, "same_or_earlier_round")]
        [InlineData(3, 3, true, TurnBasedResolutionAction.Wait, "same_or_earlier_round")]
        [InlineData(3, 4, true, TurnBasedResolutionAction.Resolve, "round_start_ignition")]
        [InlineData(3, 10, true, TurnBasedResolutionAction.Resolve, "round_start_ignition")]
        [InlineData(3, 4, false, TurnBasedResolutionAction.CancelSilently, "disabled")]
        [InlineData(3, 3, false, TurnBasedResolutionAction.CancelSilently, "disabled")]
        [InlineData(0, 1, false, TurnBasedResolutionAction.CancelSilently, "disabled")]
        public void EliteDeathEmbers_EvaluateRoundStart_FullBoundaryMatrix(
            int armedRound,
            int newRound,
            bool enabled,
            TurnBasedResolutionAction expectedAction,
            string expectedReason)
        {
            var ticket = TurnBasedCounterplayPolicy.CreateTicket(TurnBasedPrepKind.EliteDeathEmbers, "dying-elite", armedRound);

            var decision = TurnBasedCounterplayPolicy.EvaluateRoundStart(ticket, newRound, enabled);

            Assert.Equal(expectedAction, decision.Action);
            Assert.False(decision.AwardPayoff);
            Assert.False(decision.CancelFollowUpWaves);
            Assert.Equal(expectedReason, decision.ReasonCode);
        }

        [Theory]
        [InlineData(TurnBasedPrepKind.None, true)]
        [InlineData(TurnBasedPrepKind.None, false)]
        [InlineData(TurnBasedPrepKind.BossTelegraph, true)]
        [InlineData(TurnBasedPrepKind.BossTelegraph, false)]
        [InlineData(TurnBasedPrepKind.BossShadowHunt, true)]
        [InlineData(TurnBasedPrepKind.BossShadowHunt, false)]
        [InlineData(TurnBasedPrepKind.EliteApexTrample, true)]
        [InlineData(TurnBasedPrepKind.EliteApexTrample, false)]
        public void EvaluateRoundStart_NonDeathEmbersKinds_AlwaysWaitNotRoundDriven(
            TurnBasedPrepKind kind,
            bool enabled)
        {
            var ticket = TurnBasedCounterplayPolicy.CreateTicket(kind, "unit-1", currentRound: 1);

            var decision = TurnBasedCounterplayPolicy.EvaluateRoundStart(ticket, newRound: 5, enabled: enabled);

            Assert.Equal(TurnBasedResolutionAction.Wait, decision.Action);
            Assert.False(decision.AwardPayoff);
            Assert.False(decision.CancelFollowUpWaves);
            Assert.Equal("not_round_driven", decision.ReasonCode);
        }

        // =====================================================================
        // 9. Invalid / None / Unknown Tickets & Bilingual Prompts
        // =====================================================================

        [Fact]
        public void InvalidAndNoneTickets_CancelOnMidRoundAndWaitOnTurnOrRoundStart()
        {
            var tickets = new[]
            {
                default(TurnBasedPrepTicket),
                TurnBasedCounterplayPolicy.CreateTicket(TurnBasedPrepKind.None, "unit-1", 1)
            };

            foreach (var ticket in tickets)
            {
                var midEnabled = TurnBasedCounterplayPolicy.EvaluateMidRoundTick(ticket, enabled: true, ownerFighting: true, ownerCanAct: true);
                Assert.Equal(TurnBasedResolutionAction.CancelSilently, midEnabled.Action);
                Assert.False(midEnabled.AwardPayoff);
                Assert.False(midEnabled.CancelFollowUpWaves);
                Assert.Equal("invalid_ticket", midEnabled.ReasonCode);

                var midDisabled = TurnBasedCounterplayPolicy.EvaluateMidRoundTick(ticket, enabled: false, ownerFighting: false, ownerCanAct: false);
                Assert.Equal(TurnBasedResolutionAction.CancelSilently, midDisabled.Action);
                Assert.False(midDisabled.AwardPayoff);
                Assert.False(midDisabled.CancelFollowUpWaves);

                var turnStart = TurnBasedCounterplayPolicy.EvaluateOwnerTurnStart(ticket, "unit-1", enabled: true, ownerFighting: true, ownerCanAct: true);
                Assert.Equal(TurnBasedResolutionAction.Wait, turnStart.Action);
                Assert.False(turnStart.AwardPayoff);
                Assert.False(turnStart.CancelFollowUpWaves);
                Assert.Equal("not_turn_driven", turnStart.ReasonCode);

                var roundStart = TurnBasedCounterplayPolicy.EvaluateRoundStart(ticket, newRound: 99, enabled: true);
                Assert.Equal(TurnBasedResolutionAction.Wait, roundStart.Action);
                Assert.False(roundStart.AwardPayoff);
                Assert.False(roundStart.CancelFollowUpWaves);
                Assert.Equal("not_round_driven", roundStart.ReasonCode);
            }
        }

        [Theory]
        [InlineData((TurnBasedPrepKind)(-1))]
        [InlineData((TurnBasedPrepKind)99)]
        public void UnknownPrepKind_NeverThrowsAndNeverAwardsPayoff(TurnBasedPrepKind unknownKind)
        {
            var ticket = TurnBasedCounterplayPolicy.CreateTicket(unknownKind, "unit-1", 1);

            var mid = TurnBasedCounterplayPolicy.EvaluateMidRoundTick(ticket, enabled: true, ownerFighting: true, ownerCanAct: false);
            var turn = TurnBasedCounterplayPolicy.EvaluateOwnerTurnStart(ticket, "unit-1", enabled: true, ownerFighting: true, ownerCanAct: false);
            var round = TurnBasedCounterplayPolicy.EvaluateRoundStart(ticket, newRound: 2, enabled: true);

            Assert.False(mid.AwardPayoff);
            Assert.False(turn.AwardPayoff);
            Assert.False(round.AwardPayoff);
            Assert.Equal(TurnBasedResolutionAction.Wait, round.Action);
        }

        [Fact]
        public void GetPrepPrompt_AllActiveKindsReturnDistinctBilingualPromptsAndNoneReturnsEmpty()
        {
            var activeKinds = new[]
            {
                TurnBasedPrepKind.BossTelegraph,
                TurnBasedPrepKind.BossShadowHunt,
                TurnBasedPrepKind.EliteApexTrample,
                TurnBasedPrepKind.EliteDeathEmbers
            };

            var seenCn = new HashSet<string>(StringComparer.Ordinal);
            var seenEn = new HashSet<string>(StringComparer.Ordinal);

            foreach (var kind in activeKinds)
            {
                var (cn, en) = TurnBasedCounterplayPolicy.GetPrepPrompt(kind);
                Assert.False(string.IsNullOrWhiteSpace(cn), $"{kind} CN prompt must be non-empty.");
                Assert.False(string.IsNullOrWhiteSpace(en), $"{kind} EN prompt must be non-empty.");
                Assert.NotEqual(cn, en);
                Assert.True(ContainsCjk(cn), $"{kind} CN prompt should contain Chinese characters, got: '{cn}'");
                Assert.True(ContainsAsciiLetter(en), $"{kind} EN prompt should contain English letters, got: '{en}'");
                Assert.True(seenCn.Add(cn), $"Duplicate CN prompt for {kind}: '{cn}'");
                Assert.True(seenEn.Add(en), $"Duplicate EN prompt for {kind}: '{en}'");
            }

            var (noneCn, noneEn) = TurnBasedCounterplayPolicy.GetPrepPrompt(TurnBasedPrepKind.None);
            Assert.Equal(string.Empty, noneCn);
            Assert.Equal(string.Empty, noneEn);

            var (unknownCn, unknownEn) = TurnBasedCounterplayPolicy.GetPrepPrompt((TurnBasedPrepKind)99);
            Assert.Equal(string.Empty, unknownCn);
            Assert.Equal(string.Empty, unknownEn);
        }

        // =====================================================================
        // 10. Exhaustive Differential Oracle & Direct-Struct Edge Cases
        // =====================================================================

        [Fact]
        public void DirectStructConstructor_NullOwnerAndNegativeRound_HandledSafely()
        {
            var rawBoss = new TurnBasedPrepTicket(TurnBasedPrepKind.BossTelegraph, null, armedRound: -5, waveNumber: -1, totalWaves: 0);

            // Null actingUnitId must NOT match null OwnerUnitId!
            var turnNullMatch = TurnBasedCounterplayPolicy.EvaluateOwnerTurnStart(
                rawBoss, actingUnitId: null, enabled: true, ownerFighting: true, ownerCanAct: true);
            Assert.Equal(TurnBasedResolutionAction.Wait, turnNullMatch.Action);
            Assert.Equal("other_unit_turn", turnNullMatch.ReasonCode);

            var rawEmbers = new TurnBasedPrepTicket(TurnBasedPrepKind.EliteDeathEmbers, null, armedRound: -1);
            var ignite = TurnBasedCounterplayPolicy.EvaluateRoundStart(rawEmbers, newRound: 0, enabled: true);
            Assert.Equal(TurnBasedResolutionAction.Resolve, ignite.Action);
            Assert.Equal("round_start_ignition", ignite.ReasonCode);

            var maxRoundEmbers = TurnBasedCounterplayPolicy.CreateTicket(TurnBasedPrepKind.EliteDeathEmbers, "e", int.MaxValue);
            Assert.Equal(
                TurnBasedResolutionAction.Wait,
                TurnBasedCounterplayPolicy.EvaluateRoundStart(maxRoundEmbers, int.MaxValue, enabled: true).Action);

            var zeroRoundEmbers = TurnBasedCounterplayPolicy.CreateTicket(TurnBasedPrepKind.EliteDeathEmbers, "e", 0);
            Assert.Equal(
                TurnBasedResolutionAction.Wait,
                TurnBasedCounterplayPolicy.EvaluateRoundStart(zeroRoundEmbers, int.MinValue, enabled: true).Action);
            Assert.Equal(
                TurnBasedResolutionAction.Resolve,
                TurnBasedCounterplayPolicy.EvaluateRoundStart(zeroRoundEmbers, int.MaxValue, enabled: true).Action);
        }

        [Fact]
        public void ExhaustiveStateSpace_MidRoundTickMatchesSpecOracle()
        {
            var kinds = new[]
            {
                TurnBasedPrepKind.None,
                TurnBasedPrepKind.BossTelegraph,
                TurnBasedPrepKind.BossShadowHunt,
                TurnBasedPrepKind.EliteApexTrample,
                TurnBasedPrepKind.EliteDeathEmbers
            };

            foreach (var kind in kinds)
            {
                var ticket = TurnBasedCounterplayPolicy.CreateTicket(kind, "owner-1", 1, 1, 2);
                foreach (bool enabled in new[] { false, true })
                foreach (bool fighting in new[] { false, true })
                foreach (bool canAct in new[] { false, true })
                foreach (bool inside in new[] { false, true })
                {
                    var actual = TurnBasedCounterplayPolicy.EvaluateMidRoundTick(ticket, enabled, fighting, canAct, inside);
                    var expected = ExpectedMidRoundOracle(kind, enabled, fighting, canAct, inside);

                    Assert.Equal(expected.Action, actual.Action);
                    Assert.Equal(expected.AwardPayoff, actual.AwardPayoff);
                    Assert.Equal(expected.CancelFollowUpWaves, actual.CancelFollowUpWaves);
                    Assert.Equal(expected.ReasonCode, actual.ReasonCode);
                }
            }
        }

        [Fact]
        public void ExhaustiveStateSpace_OwnerTurnStartMatchesSpecOracle()
        {
            var kinds = new[]
            {
                TurnBasedPrepKind.None,
                TurnBasedPrepKind.BossTelegraph,
                TurnBasedPrepKind.BossShadowHunt,
                TurnBasedPrepKind.EliteApexTrample,
                TurnBasedPrepKind.EliteDeathEmbers
            };

            foreach (var kind in kinds)
            {
                var ticket = TurnBasedCounterplayPolicy.CreateTicket(kind, "owner-1", 1, 1, 2);
                foreach (string actingId in new[] { "owner-1", "other-1" })
                foreach (bool enabled in new[] { false, true })
                foreach (bool fighting in new[] { false, true })
                foreach (bool canAct in new[] { false, true })
                foreach (bool inside in new[] { false, true })
                {
                    var actual = TurnBasedCounterplayPolicy.EvaluateOwnerTurnStart(ticket, actingId, enabled, fighting, canAct, inside);
                    var expected = ExpectedOwnerTurnOracle(kind, actingId == "owner-1", enabled, fighting, canAct, inside);

                    Assert.Equal(expected.Action, actual.Action);
                    Assert.Equal(expected.AwardPayoff, actual.AwardPayoff);
                    Assert.Equal(expected.CancelFollowUpWaves, actual.CancelFollowUpWaves);
                    Assert.Equal(expected.ReasonCode, actual.ReasonCode);
                }
            }
        }

        private static TurnBasedResolutionDecision ExpectedMidRoundOracle(
            TurnBasedPrepKind kind, bool enabled, bool fighting, bool canAct, bool inside)
        {
            if (kind == TurnBasedPrepKind.None)
                return new TurnBasedResolutionDecision(TurnBasedResolutionAction.CancelSilently, false, false, "invalid_ticket");
            if (!enabled)
                return new TurnBasedResolutionDecision(TurnBasedResolutionAction.CancelSilently, false, kind == TurnBasedPrepKind.BossTelegraph, "disabled");

            switch (kind)
            {
                case TurnBasedPrepKind.EliteDeathEmbers:
                    return new TurnBasedResolutionDecision(TurnBasedResolutionAction.Wait, false, false, "wait_next_round");
                case TurnBasedPrepKind.BossShadowHunt:
                    return !fighting
                        ? new TurnBasedResolutionDecision(TurnBasedResolutionAction.CancelSilently, false, false, "owner_not_fighting")
                        : new TurnBasedResolutionDecision(TurnBasedResolutionAction.Wait, false, false, "wait_owner_turn");
                case TurnBasedPrepKind.BossTelegraph:
                    if (!fighting)
                        return new TurnBasedResolutionDecision(TurnBasedResolutionAction.CancelSilently, false, true, "owner_not_fighting");
                    if (!canAct)
                        return new TurnBasedResolutionDecision(TurnBasedResolutionAction.InterruptWithPayoff, true, true, "cc_interrupt");
                    return new TurnBasedResolutionDecision(TurnBasedResolutionAction.Wait, false, false, "wait_owner_turn");
                case TurnBasedPrepKind.EliteApexTrample:
                    if (!fighting)
                        return new TurnBasedResolutionDecision(TurnBasedResolutionAction.CancelSilently, false, false, "owner_not_fighting");
                    if (!canAct)
                        return new TurnBasedResolutionDecision(TurnBasedResolutionAction.InterruptWithPayoff, true, false, "cc_interrupt");
                    if (!inside)
                        return new TurnBasedResolutionDecision(TurnBasedResolutionAction.InterruptWithPayoff, true, false, "pushed_out");
                    return new TurnBasedResolutionDecision(TurnBasedResolutionAction.Wait, false, false, "wait_owner_turn");
                default:
                    return new TurnBasedResolutionDecision(TurnBasedResolutionAction.CancelSilently, false, false, "invalid_ticket");
            }
        }

        private static TurnBasedResolutionDecision ExpectedOwnerTurnOracle(
            TurnBasedPrepKind kind, bool isOwnerTurn, bool enabled, bool fighting, bool canAct, bool inside)
        {
            if (kind == TurnBasedPrepKind.None || kind == TurnBasedPrepKind.EliteDeathEmbers)
                return new TurnBasedResolutionDecision(TurnBasedResolutionAction.Wait, false, false, "not_turn_driven");
            if (!isOwnerTurn)
                return new TurnBasedResolutionDecision(TurnBasedResolutionAction.Wait, false, false, "other_unit_turn");
            if (!enabled || !fighting)
                return new TurnBasedResolutionDecision(
                    TurnBasedResolutionAction.CancelSilently,
                    false,
                    kind == TurnBasedPrepKind.BossTelegraph,
                    !enabled ? "disabled" : "owner_not_fighting");

            switch (kind)
            {
                case TurnBasedPrepKind.BossShadowHunt:
                    return new TurnBasedResolutionDecision(TurnBasedResolutionAction.Resolve, false, false, "evaluate_shadow_hunt");
                case TurnBasedPrepKind.BossTelegraph:
                    return !canAct
                        ? new TurnBasedResolutionDecision(TurnBasedResolutionAction.InterruptWithPayoff, true, true, "cc_interrupt")
                        : new TurnBasedResolutionDecision(TurnBasedResolutionAction.Resolve, false, false, "owner_turn_resolve");
                case TurnBasedPrepKind.EliteApexTrample:
                    if (!canAct)
                        return new TurnBasedResolutionDecision(TurnBasedResolutionAction.InterruptWithPayoff, true, false, "cc_interrupt");
                    if (!inside)
                        return new TurnBasedResolutionDecision(TurnBasedResolutionAction.InterruptWithPayoff, true, false, "pushed_out");
                    return new TurnBasedResolutionDecision(TurnBasedResolutionAction.Resolve, false, false, "owner_turn_resolve");
                default:
                    return new TurnBasedResolutionDecision(TurnBasedResolutionAction.Wait, false, false, "not_turn_driven");
            }
        }
    }
}
