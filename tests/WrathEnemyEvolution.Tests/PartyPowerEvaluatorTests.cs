using System.Collections.Generic;
using WrathEnemyEvolution.Core;
using Xunit;

namespace WrathEnemyEvolution.Tests
{
    public sealed class PartyPowerEvaluatorTests
    {
        [Fact]
        public void Evaluate_EmptySamples_ReturnsSafeMechanicsOnlyBaseline()
        {
            var report = PartyPowerEvaluator.Evaluate(new PartyMemberPowerSample[0]);

            Assert.Equal(0, report.ActivePartyCount);
            Assert.Equal(1f, report.LevelBaseline);
            Assert.Equal(DifficultyPresetTier.MechanicsOnly, report.SuggestedTier);
        }

        [Fact]
        public void ReportSeparatesUnbuffedPeaksFromCombatBuffs()
        {
            var report = PartyPowerEvaluator.Evaluate(new[]
            {
                new PartyMemberPowerSample { UnbuffedAc = 27, BuffedAc = 70, UnbuffedAb = 12 },
                new PartyMemberPowerSample { UnbuffedPrimaryStat = 25, UnbuffedCasterLevel = 15, BuffedAb = 56 }
            });
            Assert.Equal(27, report.PeakAc);
            Assert.Equal(12, report.PeakAb);
            Assert.Equal(25, report.PeakPrimaryStat);
            Assert.Equal(15, report.PeakCasterLevel);
            Assert.True(report.BuffedCombatCr > report.UnbuffedPowerCr);
        }

        [Fact]
        public void Evaluate_StandardSixPersonVanillaParty_SuggestsMechanicsOnly()
        {
            var party = new List<PartyMemberPowerSample>();
            for (int i = 0; i < 6; i++)
            {
                party.Add(new PartyMemberPowerSample
                {
                    Level = 10,
                    MythicRank = 3,
                    UnbuffedPrimaryStat = 20,
                    UnbuffedAc = 26,
                    UnbuffedAb = 14,
                    UnbuffedCasterLevel = 10,
                    ActiveBuffCount = 4,
                    BuffedAc = 30,
                    BuffedAb = 16
                });
            }

            var report = PartyPowerEvaluator.Evaluate(party);

            Assert.Equal(6, report.ActivePartyCount);
            Assert.Equal(11.5f, report.LevelBaseline, precision: 2);
            Assert.True(report.BuffedCombatCr >= report.UnbuffedPowerCr);
            Assert.Equal(DifficultyPresetTier.MechanicsOnly, report.SuggestedTier);
        }

        [Fact]
        public void Evaluate_EightPersonHighModBuffedParty_SuggestsHighPowerMultiMod()
        {
            var party = new List<PartyMemberPowerSample>();
            for (int i = 0; i < 8; i++)
            {
                party.Add(new PartyMemberPowerSample
                {
                    Level = 14,
                    MythicRank = 5,
                    UnbuffedPrimaryStat = 32,
                    UnbuffedAc = 42,
                    UnbuffedAb = 28,
                    UnbuffedCasterLevel = 21,
                    ActiveBuffCount = 24,
                    BuffedAc = 68,
                    BuffedAb = 44
                });
            }

            var report = PartyPowerEvaluator.Evaluate(party);

            Assert.Equal(8, report.ActivePartyCount);
            Assert.Equal(16.5f, report.LevelBaseline, precision: 2);
            Assert.True(report.HighPowerPremium >= 4.0f);
            Assert.True(report.BuffedCombatCr > report.UnbuffedPowerCr + 5f);
            Assert.Equal(DifficultyPresetTier.HighPowerMultiMod, report.SuggestedTier);
        }
    }
}
