using WrathEnemyEvolution.Core;
using Xunit;

namespace WrathEnemyEvolution.Tests
{
    public sealed class CampaignSafetyGatePolicyTests
    {
        [Theory]
        [InlineData(true, true, false, false, false, false, true)] // Before the party joins
        [InlineData(true, true, false, false, true, true, true)]   // A group member is still finishing an action
        [InlineData(true, true, false, false, true, false, false)] // A separate group sits out
        [InlineData(false, true, false, false, false, false, false)]
        [InlineData(true, false, false, false, true, true, false)]
        [InlineData(true, true, true, false, true, true, false)]
        [InlineData(true, true, false, true, true, true, false)]
        public void FourthMember_OnlyParticipatingAlliesUnlockFullPressure(
            bool present, bool conscious, bool passive, bool ignoredByCombat,
            bool partyInCombat, bool groupInCombat, bool expectedFull)
        {
            bool counted = CampaignSafetyGatePolicy.CountsAsParticipant(
                present, conscious, passive, ignoredByCombat, partyInCombat, groupInCombat);
            var gate = CampaignSafetyGatePolicy.Evaluate(12, counted ? 4 : 3);

            Assert.Equal(expectedFull, gate.AllowDynamicElites);
            Assert.Equal(expectedFull, gate.AllowHighTierMetamagic);
            Assert.Equal(expectedFull ? 2 : 1, gate.MaxBacklineDivers);
        }

        [Theory]
        [InlineData(1)]
        [InlineData(2)]
        public void Evaluate_PrologueLevels_RemainsDormantByDefault(int partyMaxLevel)
        {
            var decision = CampaignSafetyGatePolicy.Evaluate(partyMaxLevel, activePartyCount: 6, unlockLevelThreshold: 5, ignorePrologueGate: false);

            Assert.Equal(SafetyGatePhase.PrologueSilent, decision.Phase);
            Assert.False(decision.AllowT2ActionPacks);
            Assert.False(decision.AllowT3Targeting);
            Assert.False(decision.AllowDynamicElites);
            Assert.Equal(0, decision.MaxBacklineDivers);
            Assert.False(decision.AllowHighTierMetamagic);
        }

        [Fact]
        public void Evaluate_LevelTwoWithIgnorePrologueOverride_EntersEarlyGentle()
        {
            var decision = CampaignSafetyGatePolicy.Evaluate(partyMaxLevel: 2, activePartyCount: 4, unlockLevelThreshold: 5, ignorePrologueGate: true);

            Assert.Equal(SafetyGatePhase.EarlyGentle, decision.Phase);
            Assert.True(decision.AllowT3Targeting);
            Assert.False(decision.AllowT2ActionPacks);
            Assert.Equal(0, decision.MaxBacklineDivers);
        }

        [Theory]
        [InlineData(3)]
        [InlineData(4)]
        public void Evaluate_EarlyLevelsBeforeThreshold_UsesEarlyGentle(int level)
        {
            var decision = CampaignSafetyGatePolicy.Evaluate(level, activePartyCount: 6, unlockLevelThreshold: 5);

            Assert.Equal(SafetyGatePhase.EarlyGentle, decision.Phase);
            Assert.True(decision.AllowT3Targeting);
            Assert.False(decision.AllowT2ActionPacks);
            Assert.False(decision.AllowDynamicElites);
            Assert.Equal(0, decision.MaxBacklineDivers);
        }

        [Theory]
        [InlineData(5)]
        [InlineData(6)]
        public void Introduction_LimitsDivesAndHighMagic(int level)
        {
            var decision = CampaignSafetyGatePolicy.Evaluate(level, 6);
            Assert.True(decision.AllowT2ActionPacks);
            Assert.Equal(1, decision.MaxBacklineDivers);
            Assert.False(decision.AllowHighTierMetamagic);
        }

        [Fact]
        public void PrologueArea_StillProtectsOverlevelledPartyUnlessOverridden()
        {
            Assert.Equal(SafetyGatePhase.PrologueSilent, CampaignSafetyGatePolicy.Evaluate(12, 6, inPrologue: true).Phase);
            Assert.True(CampaignSafetyGatePolicy.Evaluate(1, 4, 1, true, inPrologue: true).AllowT2ActionPacks);
        }

        [Fact]
        public void SoloOptOut_RestoresFullAccessOnlyAfterUnlock()
        {
            Assert.False(CampaignSafetyGatePolicy.Evaluate(4, 1, protectSmallParty: false).AllowT2ActionPacks);
            var gate = CampaignSafetyGatePolicy.Evaluate(14, 1, protectSmallParty: false);
            Assert.True(gate.AllowDynamicElites);
            Assert.True(gate.AllowHighTierMetamagic);
            Assert.Equal(2, gate.MaxBacklineDivers);
        }

        [Fact]
        public void EmptyParty_NeverUnlocksCombat()
        {
            Assert.Equal(SafetyGatePhase.PrologueSilent, CampaignSafetyGatePolicy.Evaluate(20, 0).Phase);
        }

        [Fact]
        public void Evaluate_AtHighLevel_WithFullParty_UnlocksAll()
        {
            var decision = CampaignSafetyGatePolicy.Evaluate(partyMaxLevel: 12, activePartyCount: 6, unlockLevelThreshold: 5);

            Assert.Equal(SafetyGatePhase.ActiveFull, decision.Phase);
            Assert.True(decision.AllowT2ActionPacks);
            Assert.True(decision.AllowT3Targeting);
            Assert.True(decision.AllowDynamicElites);
            Assert.Equal(2, decision.MaxBacklineDivers);
            Assert.True(decision.AllowHighTierMetamagic);
        }

        [Fact]
        public void Evaluate_SmallPartyUnderFour_AdaptsDownEvenAtHighLevel()
        {
            var decision = CampaignSafetyGatePolicy.Evaluate(partyMaxLevel: 10, activePartyCount: 2, unlockLevelThreshold: 5);

            Assert.Equal(SafetyGatePhase.ActiveFull, decision.Phase);
            Assert.True(decision.AllowT2ActionPacks);
            Assert.True(decision.AllowT3Targeting);
            Assert.False(decision.AllowDynamicElites);
            Assert.Equal(1, decision.MaxBacklineDivers);
            Assert.False(decision.AllowHighTierMetamagic);
        }
    }
}
