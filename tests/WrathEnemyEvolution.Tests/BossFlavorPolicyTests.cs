using System;
using System.Collections.Generic;
using System.Linq;
using WrathEnemyEvolution.Core;
using Xunit;

namespace WrathEnemyEvolution.Tests
{
    public sealed class BossFlavorPolicyTests
    {
        private static bool ContainsCjk(string text) =>
            !string.IsNullOrEmpty(text) && text.Any(c => c >= '\u4E00' && c <= '\u9FFF');

        private static bool ContainsAsciiLetter(string text) =>
            !string.IsNullOrEmpty(text) && text.Any(c => (c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z'));

        private static bool ContainsIgnoreCase(string haystack, string needle) =>
            !string.IsNullOrEmpty(haystack)
            && !string.IsNullOrEmpty(needle)
            && haystack.IndexOf(needle, StringComparison.OrdinalIgnoreCase) >= 0;

        private static void AssertLocalizedPair(string cn, string en, string label)
        {
            Assert.False(string.IsNullOrWhiteSpace(cn), $"{label} CN must be non-empty.");
            Assert.False(string.IsNullOrWhiteSpace(en), $"{label} EN must be non-empty.");
            Assert.NotEqual(cn, en);
            Assert.True(ContainsCjk(cn), $"{label} CN should contain Chinese characters, got: '{cn}'");
            Assert.True(ContainsAsciiLetter(en), $"{label} EN should contain English letters, got: '{en}'");
        }

        // =====================================================================
        // 1. Policy Constants, Enum Values & Redline A Compliance
        // =====================================================================

        [Fact]
        public void PolicyConstantsAndEnumOrdinals_MatchSpecSection72()
        {
            Assert.Equal(-3, BossFlavorPolicy.QuasitBoastAcPenalty);
            Assert.Equal(6.0f, BossFlavorPolicy.QuasitBoastExposedSeconds);
            Assert.Equal(6.0f, BossFlavorPolicy.QuasitShrinkDurationSeconds);
            Assert.Equal(3.0f, BossFlavorPolicy.QuasitShrinkStaggerSeconds);

            Assert.Equal(-4, BossFlavorPolicy.ShadowMantleDisruptedAcPenalty);
            Assert.Equal(12.0f, BossFlavorPolicy.ShadowMantleDisruptedSeconds);

            Assert.Equal(-4, BossFlavorPolicy.XanthirSwarmDispersedAcPenalty);
            Assert.Equal(12.0f, BossFlavorPolicy.XanthirSwarmDispersedSeconds);

            Assert.Equal(-4, BossFlavorPolicy.WaterElementalSteamMeltAcPenalty);
            Assert.Equal(-6, BossFlavorPolicy.HundredFaceOverloadAcPenalty);

            Assert.Equal(2, BossFlavorPolicy.FallenOathAttackBonus);
            Assert.Equal(4, BossFlavorPolicy.FallenOathDamageBonus);
            Assert.Equal(15, BossFlavorPolicy.FallenOathSpeedBonus);
            Assert.Equal(-2, BossFlavorPolicy.FallenOathRecklessAcPenalty);

            Assert.Equal(3, BossFlavorPolicy.AbyssalDespairNaturalArmorBonus);
            Assert.Equal(15, BossFlavorPolicy.AbyssalDespairSpeedBonus);

            Assert.Equal(0, (int)QuasitMischiefPrank.GigglingShrink);
            Assert.Equal(1, (int)QuasitMischiefPrank.FoolsSpark);
            Assert.Equal(2, (int)QuasitMischiefPrank.BoastfulTaunt);

            Assert.Equal(0, (int)ShadowHuntFoilReason.None);
            Assert.Equal(1, (int)ShadowHuntFoilReason.AllyGuardWithin3m);
            Assert.Equal(2, (int)ShadowHuntFoilReason.LineOfSightBroken);
            Assert.Equal(3, (int)ShadowHuntFoilReason.BossIncapacitated);
        }

        [Fact]
        public void RedlineA_ZeroSavePenaltyAndZeroSaveBonusAcrossAllFlavorOutputs()
        {
            var reasons = new[]
            {
                ShadowHuntFoilReason.None,
                ShadowHuntFoilReason.AllyGuardWithin3m,
                ShadowHuntFoilReason.LineOfSightBroken,
                ShadowHuntFoilReason.BossIncapacitated,
                (ShadowHuntFoilReason)(-1),
                (ShadowHuntFoilReason)99
            };
            foreach (var reason in reasons)
            {
                foreach (bool fighting in new[] { false, true })
                {
                    foreach (bool markAlive in new[] { false, true })
                    {
                        var shadow = BossFlavorPolicy.EvaluateShadowHuntFoil(reason, fighting, markAlive);
                        Assert.Equal(0, shadow.SavePenalty);
                    }
                }
            }

            foreach (bool interrupted in new[] { false, true })
            {
                foreach (float window in new[] { -5f, 0f, 10f, 12f, float.NaN, float.PositiveInfinity })
                {
                    Assert.Equal(0, BossFlavorPolicy.BuildWaterElementalSteamFeedback(interrupted, window).SavePenalty);
                    foreach (int guards in new[] { -2, 0, 1, 3 })
                    {
                        Assert.Equal(0, BossFlavorPolicy.BuildHundredFaceOverloadFeedback(interrupted, guards, window).SavePenalty);
                    }
                }
            }

            for (int first = -1; first <= 11; first++)
            {
                Assert.Equal(0, BossFlavorPolicy.BuildXanthirSwarmStepFeedback(first, null).SavePenalty);
                Assert.Equal(0, BossFlavorPolicy.BuildXanthirSwarmStepFeedback(first, first).SavePenalty);
                Assert.Equal(0, BossFlavorPolicy.BuildXanthirSwarmStepFeedback(first, first + 1).SavePenalty);
            }

            foreach (BossId bossId in Enum.GetValues(typeof(BossId)))
            {
                foreach (bool partnerDefeated in new[] { false, true })
                {
                    var duo = BossFlavorPolicy.BuildDrezenDuoReaction(bossId, partnerDefeated);
                    Assert.Equal(0, duo.SavePenalty);
                    Assert.Equal(0, duo.SaveBonus);
                }
            }
            var invalidDuo = BossFlavorPolicy.BuildDrezenDuoReaction((BossId)999, true);
            Assert.Equal(0, invalidDuo.SavePenalty);
            Assert.Equal(0, invalidDuo.SaveBonus);
        }

        // =====================================================================
        // 2. Pathetic Quasit — Chaotic Mischief Roulette & Backlash
        // =====================================================================

        [Fact]
        public void RollQuasitMischief_IsDeterministicAndNullEqualsEmptySeed()
        {
            var seeds = new[]
            {
                null,
                string.Empty,
                "   ",
                "quasit-unit-01:12.5",
                "AlushinyrraMediumCity:999.9",
                "可悲夸塞魔:第1战:🎲"
            };

            foreach (string seed in seeds)
            {
                for (int wave = 0; wave < 6; wave++)
                {
                    var a = BossFlavorPolicy.RollQuasitMischief(seed, wave);
                    var b = BossFlavorPolicy.RollQuasitMischief(seed, wave);
                    Assert.Equal(a.Prank, b.Prank);
                    Assert.Equal(a.WaveIndex, b.WaveIndex);
                    Assert.Equal(a.EnergyType, b.EnergyType);
                    Assert.Equal(a.SelfAcPenalty, b.SelfAcPenalty);
                    Assert.Equal(a.SelfExposedSeconds, b.SelfExposedSeconds);
                    Assert.Equal(a.ShrinkDurationSeconds, b.ShrinkDurationSeconds);
                    Assert.Equal(a.DisorientStaggerSeconds, b.DisorientStaggerSeconds);
                    Assert.Equal(a.HalfDamagePop, b.HalfDamagePop);
                    Assert.Equal(a.WarningCn, b.WarningCn);
                    Assert.Equal(a.WarningEn, b.WarningEn);
                    Assert.Equal(a.ResolveBarkCn, b.ResolveBarkCn);
                    Assert.Equal(a.ResolveBarkEn, b.ResolveBarkEn);
                    Assert.Equal(a.LogCn, b.LogCn);
                    Assert.Equal(a.LogEn, b.LogEn);
                }
            }

            // Contract: hash over encounterSeed ?? string.Empty
            for (int wave = 0; wave < 4; wave++)
            {
                var fromNull = BossFlavorPolicy.RollQuasitMischief(null, wave);
                var fromEmpty = BossFlavorPolicy.RollQuasitMischief(string.Empty, wave);
                Assert.Equal(fromNull.Prank, fromEmpty.Prank);
                Assert.Equal(fromNull.EnergyType, fromEmpty.EnergyType);
                Assert.Equal(fromNull.WarningCn, fromEmpty.WarningCn);
                Assert.Equal(fromNull.WarningEn, fromEmpty.WarningEn);
            }
        }

        [Fact]
        public void RollQuasitMischief_NonRepetitionAndVarietyAcross150VariedSeeds()
        {
            var seeds = new List<string>
            {
                null,
                string.Empty,
                " ",
                "\t\r\n",
                "a",
                "b",
                "c",
                "0",
                "1",
                "可悲夸塞魔",
                "恶作剧轮盘:αβγ:💥",
                "Quasit_Кириллица_テスト_01",
                new string('Q', 512)
            };
            for (int i = 0; i < 150; i++)
            {
                seeds.Add($"unit-{i:D4}:{(i * 3.7):F1}");
            }

            var wave0Pranks = new HashSet<QuasitMischiefPrank>();
            var sparkElements = new HashSet<int>();
            var cyclicSteps = new HashSet<int>();

            foreach (string seed in seeds)
            {
                var r0 = BossFlavorPolicy.RollQuasitMischief(seed, 0);
                var r1 = BossFlavorPolicy.RollQuasitMischief(seed, 1);
                var r2 = BossFlavorPolicy.RollQuasitMischief(seed, 2);
                var r3 = BossFlavorPolicy.RollQuasitMischief(seed, 3);

                // Wave 0 != Wave 1 always, and waves 0, 1, 2 form a permutation of all 3 pranks
                Assert.NotEqual(r0.Prank, r1.Prank);
                Assert.NotEqual(r1.Prank, r2.Prank);
                Assert.NotEqual(r0.Prank, r2.Prank);

                var covered = new HashSet<QuasitMischiefPrank> { r0.Prank, r1.Prank, r2.Prank };
                Assert.Equal(3, covered.Count);
                Assert.Contains(QuasitMischiefPrank.GigglingShrink, covered);
                Assert.Contains(QuasitMischiefPrank.FoolsSpark, covered);
                Assert.Contains(QuasitMischiefPrank.BoastfulTaunt, covered);

                // Period-3 wrap consistency
                Assert.Equal(r0.Prank, r3.Prank);

                wave0Pranks.Add(r0.Prank);
                int step = (((int)r1.Prank - (int)r0.Prank) % 3 + 3) % 3;
                Assert.True(step == 1 || step == 2);
                cyclicSteps.Add(step);

                foreach (var roll in new[] { r0, r1, r2 })
                {
                    AssertPrankInvariants(roll);
                    if (roll.Prank == QuasitMischiefPrank.FoolsSpark)
                        sparkElements.Add(roll.EnergyType);
                }
            }

            // Variety across seeds: all 3 pranks appear as Wave 0, both steps appear, and all 4 spark elements appear
            Assert.Equal(3, wave0Pranks.Count);
            Assert.Equal(2, cyclicSteps.Count);
            Assert.Equal(new[] { 0, 1, 2, 3 }, sparkElements.OrderBy(x => x).ToArray());
        }

        [Fact]
        public void RollQuasitMischief_FoolsSparkCyclesAllFourElementsAcrossWavePeriods()
        {
            const string seed = "quasit-spark-cycle-seed";
            int sparkBaseWave = -1;
            for (int w = 0; w < 3; w++)
            {
                if (BossFlavorPolicy.RollQuasitMischief(seed, w).Prank == QuasitMischiefPrank.FoolsSpark)
                {
                    sparkBaseWave = w;
                    break;
                }
            }
            Assert.InRange(sparkBaseWave, 0, 2);

            // Because gcd(3, 4) == 1, waves base, base+3, base+6, base+9 hit all 4 chaotic elements
            var elements = new HashSet<int>();
            for (int k = 0; k < 4; k++)
            {
                var roll = BossFlavorPolicy.RollQuasitMischief(seed, sparkBaseWave + k * 3);
                Assert.Equal(QuasitMischiefPrank.FoolsSpark, roll.Prank);
                AssertPrankInvariants(roll);
                elements.Add(roll.EnergyType);
            }
            Assert.Equal(new[] { 0, 1, 2, 3 }, elements.OrderBy(x => x).ToArray());
        }

        [Theory]
        [InlineData(-1)]
        [InlineData(-42)]
        [InlineData(int.MinValue)]
        public void RollQuasitMischief_NegativeWaveIndexClampsCleanlyToZero(int negativeWave)
        {
            const string seed = "quasit-clamp-test";
            var clamped = BossFlavorPolicy.RollQuasitMischief(seed, negativeWave);
            var wave0 = BossFlavorPolicy.RollQuasitMischief(seed, 0);

            Assert.Equal(0, clamped.WaveIndex);
            Assert.Equal(wave0.Prank, clamped.Prank);
            Assert.Equal(wave0.EnergyType, clamped.EnergyType);
            Assert.Equal(wave0.SelfAcPenalty, clamped.SelfAcPenalty);
            Assert.Equal(wave0.WarningCn, clamped.WarningCn);
            Assert.Equal(wave0.WarningEn, clamped.WarningEn);
            AssertPrankInvariants(clamped);
        }

        [Fact]
        public void RollQuasitMischief_NeverRepeatsConsecutiveWavesAndAllPranksAndSparksHaveDistinctText()
        {
            const string seed = "quasit-long-sequence:42.0";
            QuasitMischiefRoll? prev = null;
            for (int w = 0; w <= 24; w++)
            {
                var curr = BossFlavorPolicy.RollQuasitMischief(seed, w);
                Assert.Equal(w, curr.WaveIndex);
                AssertPrankInvariants(curr);
                if (prev.HasValue)
                    Assert.NotEqual(prev.Value.Prank, curr.Prank);
                prev = curr;
            }

            // Collect one roll per prank and one FoolsSpark per element {0..3}
            var byPrank = new Dictionary<QuasitMischiefPrank, QuasitMischiefRoll>();
            var sparkByElement = new Dictionary<int, QuasitMischiefRoll>();
            for (int w = 0; w < 12; w++)
            {
                var r = BossFlavorPolicy.RollQuasitMischief(seed, w);
                if (!byPrank.ContainsKey(r.Prank))
                    byPrank[r.Prank] = r;
                if (r.Prank == QuasitMischiefPrank.FoolsSpark && !sparkByElement.ContainsKey(r.EnergyType))
                    sparkByElement[r.EnergyType] = r;
            }

            Assert.Equal(3, byPrank.Count);
            Assert.Equal(3, byPrank.Values.Select(r => r.WarningCn).Distinct().Count());
            Assert.Equal(3, byPrank.Values.Select(r => r.WarningEn).Distinct().Count());
            Assert.Equal(3, byPrank.Values.Select(r => r.ResolveBarkCn).Distinct().Count());
            Assert.Equal(3, byPrank.Values.Select(r => r.ResolveBarkEn).Distinct().Count());
            Assert.Equal(3, byPrank.Values.Select(r => r.LogCn).Distinct().Count());
            Assert.Equal(3, byPrank.Values.Select(r => r.LogEn).Distinct().Count());

            Assert.Equal(4, sparkByElement.Count);
            Assert.Equal(4, sparkByElement.Values.Select(r => r.WarningCn).Distinct().Count());
            Assert.Equal(4, sparkByElement.Values.Select(r => r.WarningEn).Distinct().Count());
            Assert.Equal(4, sparkByElement.Values.Select(r => r.ResolveBarkCn).Distinct().Count());
            Assert.Equal(4, sparkByElement.Values.Select(r => r.ResolveBarkEn).Distinct().Count());
            Assert.Equal(4, sparkByElement.Values.Select(r => r.LogCn).Distinct().Count());
            Assert.Equal(4, sparkByElement.Values.Select(r => r.LogEn).Distinct().Count());
        }

        [Fact]
        public void RollQuasitMischief_LargeWaveIndexDoesNotOverflow()
        {
            var roll = BossFlavorPolicy.RollQuasitMischief("quasit-max-wave", int.MaxValue);
            Assert.Equal(int.MaxValue, roll.WaveIndex);
            AssertPrankInvariants(roll);
        }

        [Fact]
        public void GetQuasitBoastPunishFeedback_ReturnsDistinctLocalizedStrings()
        {
            var fb1 = BossFlavorPolicy.GetQuasitBoastPunishFeedback();
            var fb2 = BossFlavorPolicy.GetQuasitBoastPunishFeedback();

            Assert.Equal(fb1, fb2);
            AssertLocalizedPair(fb1.BarkCn, fb1.BarkEn, "QuasitBoastPunish.Bark");
            AssertLocalizedPair(fb1.DetailCn, fb1.DetailEn, "QuasitBoastPunish.Detail");
        }

        private static void AssertPrankInvariants(QuasitMischiefRoll roll)
        {
            Assert.True(roll.WaveIndex >= 0);
            AssertLocalizedPair(roll.WarningCn, roll.WarningEn, $"Quasit.{roll.Prank}.Warning");
            AssertLocalizedPair(roll.ResolveBarkCn, roll.ResolveBarkEn, $"Quasit.{roll.Prank}.ResolveBark");
            AssertLocalizedPair(roll.LogCn, roll.LogEn, $"Quasit.{roll.Prank}.Log");

            switch (roll.Prank)
            {
                case QuasitMischiefPrank.GigglingShrink:
                    Assert.Equal(-1, roll.EnergyType);
                    Assert.Equal(0, roll.SelfAcPenalty);
                    Assert.Equal(0f, roll.SelfExposedSeconds);
                    Assert.Equal(6f, roll.ShrinkDurationSeconds);
                    Assert.Equal(3f, roll.DisorientStaggerSeconds);
                    Assert.False(roll.HalfDamagePop);
                    break;

                case QuasitMischiefPrank.FoolsSpark:
                    Assert.Contains(roll.EnergyType, new[] { 0, 1, 2, 3 });
                    Assert.Equal(0, roll.SelfAcPenalty);
                    Assert.Equal(0f, roll.SelfExposedSeconds);
                    Assert.Equal(0f, roll.ShrinkDurationSeconds);
                    Assert.Equal(0f, roll.DisorientStaggerSeconds);
                    Assert.False(roll.HalfDamagePop);

                    string energyCn = BossFlavorPolicy.FormatEnergyName(roll.EnergyType, zh: true);
                    string energyEn = BossFlavorPolicy.FormatEnergyName(roll.EnergyType, zh: false);
                    Assert.Contains(energyCn, roll.WarningCn);
                    Assert.Contains(energyCn, roll.ResolveBarkCn);
                    Assert.Contains(energyCn, roll.LogCn);
                    Assert.True(ContainsIgnoreCase(roll.WarningEn, energyEn), $"FoolsSpark WarningEn missing '{energyEn}': {roll.WarningEn}");
                    Assert.True(ContainsIgnoreCase(roll.ResolveBarkEn, energyEn), $"FoolsSpark ResolveBarkEn missing '{energyEn}': {roll.ResolveBarkEn}");
                    Assert.True(ContainsIgnoreCase(roll.LogEn, energyEn), $"FoolsSpark LogEn missing '{energyEn}': {roll.LogEn}");
                    break;

                case QuasitMischiefPrank.BoastfulTaunt:
                    Assert.Equal(2, roll.EnergyType);
                    Assert.Equal(-3, roll.SelfAcPenalty);
                    Assert.Equal(6f, roll.SelfExposedSeconds);
                    Assert.Equal(0f, roll.ShrinkDurationSeconds);
                    Assert.Equal(0f, roll.DisorientStaggerSeconds);
                    Assert.True(roll.HalfDamagePop);
                    break;

                default:
                    Assert.Fail($"Unexpected QuasitMischiefPrank value: {roll.Prank}");
                    break;
            }
        }

        // =====================================================================
        // 3. Playful Darkness — Shadow Mantle Disruption
        // =====================================================================

        [Theory]
        [InlineData(ShadowHuntFoilReason.None, false, false, false)]
        [InlineData(ShadowHuntFoilReason.None, true, true, false)]
        [InlineData(ShadowHuntFoilReason.AllyGuardWithin3m, false, true, false)]
        [InlineData(ShadowHuntFoilReason.AllyGuardWithin3m, true, false, false)]
        [InlineData(ShadowHuntFoilReason.AllyGuardWithin3m, false, false, false)]
        [InlineData(ShadowHuntFoilReason.AllyGuardWithin3m, true, true, true)]
        [InlineData(ShadowHuntFoilReason.LineOfSightBroken, false, true, false)]
        [InlineData(ShadowHuntFoilReason.LineOfSightBroken, true, false, false)]
        [InlineData(ShadowHuntFoilReason.LineOfSightBroken, true, true, true)]
        [InlineData(ShadowHuntFoilReason.BossIncapacitated, false, true, false)]
        [InlineData(ShadowHuntFoilReason.BossIncapacitated, true, false, false)]
        [InlineData(ShadowHuntFoilReason.BossIncapacitated, true, true, true)]
        [InlineData((ShadowHuntFoilReason)(-1), true, true, false)]
        [InlineData((ShadowHuntFoilReason)int.MinValue, true, true, false)]
        [InlineData((ShadowHuntFoilReason)4, true, true, false)]
        [InlineData((ShadowHuntFoilReason)99, true, true, false)]
        [InlineData((ShadowHuntFoilReason)int.MaxValue, true, true, false)]
        public void EvaluateShadowHuntFoil_EnforcesExactTriggerGateAndZeroSavePenalty(
            ShadowHuntFoilReason reason,
            bool bossFighting,
            bool markAlive,
            bool expectedTriggered)
        {
            var res = BossFlavorPolicy.EvaluateShadowHuntFoil(reason, bossFighting, markAlive);

            Assert.Equal(expectedTriggered, res.Triggered);
            Assert.Equal(0, res.SavePenalty);

            if (expectedTriggered)
            {
                Assert.Equal(reason, res.Reason);
                Assert.Equal(-4, res.AcPenalty);
                Assert.Equal(12f, res.DurationSeconds);
                AssertLocalizedPair(res.BarkCn, res.BarkEn, $"ShadowFoil.{reason}.Bark");
                AssertLocalizedPair(res.LogCn, res.LogEn, $"ShadowFoil.{reason}.Log");
                AssertLocalizedPair(res.PayoffDetailCn, res.PayoffDetailEn, $"ShadowFoil.{reason}.Detail");
                Assert.Contains("猎手失势", res.BarkCn);
                Assert.True(ContainsIgnoreCase(res.BarkEn, "Shadow Mantle Disrupted"),
                    $"ShadowFoil BarkEn should mention 'Shadow Mantle Disrupted', got: {res.BarkEn}");
            }
            else
            {
                Assert.Equal(0, res.AcPenalty);
                Assert.Equal(0f, res.DurationSeconds);
                Assert.Equal(string.Empty, res.BarkCn);
                Assert.Equal(string.Empty, res.BarkEn);
                Assert.Equal(string.Empty, res.LogCn);
                Assert.Equal(string.Empty, res.LogEn);
                Assert.Equal(string.Empty, res.PayoffDetailCn);
                Assert.Equal(string.Empty, res.PayoffDetailEn);
            }
        }

        [Fact]
        public void EvaluateShadowHuntFoil_ThreeValidReasonsProduceDistinctLocalizedFeedback()
        {
            var guard = BossFlavorPolicy.EvaluateShadowHuntFoil(ShadowHuntFoilReason.AllyGuardWithin3m, true, true);
            var los = BossFlavorPolicy.EvaluateShadowHuntFoil(ShadowHuntFoilReason.LineOfSightBroken, true, true);
            var cc = BossFlavorPolicy.EvaluateShadowHuntFoil(ShadowHuntFoilReason.BossIncapacitated, true, true);

            Assert.Equal(3, new HashSet<string> { guard.BarkCn, los.BarkCn, cc.BarkCn }.Count);
            Assert.Equal(3, new HashSet<string> { guard.BarkEn, los.BarkEn, cc.BarkEn }.Count);
            Assert.Equal(3, new HashSet<string> { guard.LogCn, los.LogCn, cc.LogCn }.Count);
            Assert.Equal(3, new HashSet<string> { guard.LogEn, los.LogEn, cc.LogEn }.Count);
            Assert.Equal(3, new HashSet<string> { guard.PayoffDetailCn, los.PayoffDetailCn, cc.PayoffDetailCn }.Count);
            Assert.Equal(3, new HashSet<string> { guard.PayoffDetailEn, los.PayoffDetailEn, cc.PayoffDetailEn }.Count);
        }

        // =====================================================================
        // 4. Elemental Boss Counterplay Depth
        // =====================================================================

        [Fact]
        public void FormatEnergyName_MapsAllElevenStandardTypesUniquelyAndFallsBackSafely()
        {
            var expectedCn = new Dictionary<int, string>
            {
                [0] = "火焰",
                [1] = "寒冷",
                [2] = "音波",
                [3] = "闪电",
                [4] = "强酸",
                [5] = "负能量",
                [6] = "正能量",
                [7] = "神圣",
                [8] = "邪恶",
                [9] = "神力",
                [10] = "魔法"
            };

            var cnNames = new HashSet<string>(StringComparer.Ordinal);
            var enNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            for (int e = 0; e <= 10; e++)
            {
                string cn = BossFlavorPolicy.FormatEnergyName(e, zh: true);
                string en = BossFlavorPolicy.FormatEnergyName(e, zh: false);

                AssertLocalizedPair(cn, en, $"Energy({e})");
                Assert.Equal(expectedCn[e], cn);
                Assert.True(cnNames.Add(cn), $"Duplicate CN energy name '{cn}' at {e}");
                Assert.True(enNames.Add(en), $"Duplicate EN energy name '{en}' at {e}");
            }

            Assert.Equal("Fire", BossFlavorPolicy.FormatEnergyName(0, false));
            Assert.Equal("Cold", BossFlavorPolicy.FormatEnergyName(1, false));
            Assert.Equal("Sonic", BossFlavorPolicy.FormatEnergyName(2, false));
            Assert.Equal("Electricity", BossFlavorPolicy.FormatEnergyName(3, false));
            Assert.Equal("Acid", BossFlavorPolicy.FormatEnergyName(4, false));
            Assert.True(ContainsIgnoreCase(BossFlavorPolicy.FormatEnergyName(5, false), "Negative"));
            Assert.True(ContainsIgnoreCase(BossFlavorPolicy.FormatEnergyName(6, false), "Positive"));
            Assert.Equal("Holy", BossFlavorPolicy.FormatEnergyName(7, false));
            Assert.Equal("Unholy", BossFlavorPolicy.FormatEnergyName(8, false));
            Assert.Equal("Divine", BossFlavorPolicy.FormatEnergyName(9, false));
            Assert.Equal("Magic", BossFlavorPolicy.FormatEnergyName(10, false));

            foreach (int unknown in new[] { int.MinValue, -100, -1, 11, 42, 99, int.MaxValue })
            {
                Assert.Equal("元素", BossFlavorPolicy.FormatEnergyName(unknown, zh: true));
                Assert.Equal("Element", BossFlavorPolicy.FormatEnergyName(unknown, zh: false));
            }
        }

        [Fact]
        public void BuildWaterElementalSteamFeedback_DistinguishesInterruptedTideAndSanitizesWindow()
        {
            var interrupted = BossFlavorPolicy.BuildWaterElementalSteamFeedback(interruptedActiveTide: true, windowSeconds: 12f);
            var earlyMelt = BossFlavorPolicy.BuildWaterElementalSteamFeedback(interruptedActiveTide: false, windowSeconds: 12f);

            foreach (var fb in new[] { interrupted, earlyMelt })
            {
                Assert.Equal(BossId.WaterElemental, fb.BossId);
                Assert.Equal(0, fb.DisarmedGuardCount);
                Assert.Equal(12f, fb.WindowSeconds);
                Assert.Equal(-4, fb.AcPenalty);
                Assert.Equal(0, fb.SavePenalty);
                AssertLocalizedPair(fb.BarkCn, fb.BarkEn, "WaterSteam.Bark");
                AssertLocalizedPair(fb.LogCn, fb.LogEn, "WaterSteam.Log");
                AssertLocalizedPair(fb.PayoffDetailCn, fb.PayoffDetailEn, "WaterSteam.Detail");
            }

            Assert.True(interrupted.InterruptedActiveAbility);
            Assert.False(earlyMelt.InterruptedActiveAbility);
            Assert.NotEqual(interrupted.BarkCn, earlyMelt.BarkCn);
            Assert.NotEqual(interrupted.BarkEn, earlyMelt.BarkEn);
            Assert.NotEqual(interrupted.LogCn, earlyMelt.LogCn);
            Assert.NotEqual(interrupted.LogEn, earlyMelt.LogEn);
            Assert.NotEqual(interrupted.PayoffDetailCn, earlyMelt.PayoffDetailCn);
            Assert.NotEqual(interrupted.PayoffDetailEn, earlyMelt.PayoffDetailEn);

            var custom = BossFlavorPolicy.BuildWaterElementalSteamFeedback(true, 15.5f);
            Assert.Equal(15.5f, custom.WindowSeconds);

            foreach (float badWindow in new[] { 0f, -0.01f, -5f, float.NaN, float.PositiveInfinity, float.NegativeInfinity })
            {
                var sanitized = BossFlavorPolicy.BuildWaterElementalSteamFeedback(false, badWindow);
                Assert.Equal(12f, sanitized.WindowSeconds);
                Assert.Equal(-4, sanitized.AcPenalty);
                Assert.Equal(0, sanitized.SavePenalty);
            }
        }

        [Fact]
        public void BuildHundredFaceOverloadFeedback_DistinguishesDischargeGuardsLockoutAndSanitizesInputs()
        {
            var interruptedWithGuards = BossFlavorPolicy.BuildHundredFaceOverloadFeedback(
                interruptedCoreDischarge: true, disarmedGuardBuffCount: 2, lockedWindowSeconds: 10f);
            var interruptedNoGuards = BossFlavorPolicy.BuildHundredFaceOverloadFeedback(
                interruptedCoreDischarge: true, disarmedGuardBuffCount: 0, lockedWindowSeconds: 10f);
            var earlyNoGuards = BossFlavorPolicy.BuildHundredFaceOverloadFeedback(
                interruptedCoreDischarge: false, disarmedGuardBuffCount: 0, lockedWindowSeconds: 10f);
            var earlyWithGuards = BossFlavorPolicy.BuildHundredFaceOverloadFeedback(
                interruptedCoreDischarge: false, disarmedGuardBuffCount: 3, lockedWindowSeconds: 14f);

            foreach (var fb in new[] { interruptedWithGuards, interruptedNoGuards, earlyNoGuards, earlyWithGuards })
            {
                Assert.Equal(BossId.HundredFaces, fb.BossId);
                Assert.Equal(-6, fb.AcPenalty);
                Assert.Equal(0, fb.SavePenalty);
                AssertLocalizedPair(fb.BarkCn, fb.BarkEn, "HundredFace.Bark");
                AssertLocalizedPair(fb.LogCn, fb.LogEn, "HundredFace.Log");
                AssertLocalizedPair(fb.PayoffDetailCn, fb.PayoffDetailEn, "HundredFace.Detail");

                // Explicitly mentions Chain Lightning lockout in CN & EN
                Assert.True(
                    fb.LogCn.Contains("链状闪电") || fb.PayoffDetailCn.Contains("链状闪电"),
                    $"HundredFace CN feedback should mention '链状闪电'. Log='{fb.LogCn}', Detail='{fb.PayoffDetailCn}'");
                Assert.True(
                    ContainsIgnoreCase(fb.LogEn, "Chain Lightning") || ContainsIgnoreCase(fb.PayoffDetailEn, "Chain Lightning"),
                    $"HundredFace EN feedback should mention 'Chain Lightning'. Log='{fb.LogEn}', Detail='{fb.PayoffDetailEn}'");
            }

            Assert.True(interruptedWithGuards.InterruptedActiveAbility);
            Assert.Equal(2, interruptedWithGuards.DisarmedGuardCount);
            Assert.Equal(10f, interruptedWithGuards.WindowSeconds);
            Assert.Equal(3, earlyWithGuards.DisarmedGuardCount);
            Assert.Equal(14f, earlyWithGuards.WindowSeconds);

            // Distinguishes interruptedCoreDischarge == true vs false
            Assert.NotEqual(interruptedNoGuards.BarkCn, earlyNoGuards.BarkCn);
            Assert.NotEqual(interruptedNoGuards.BarkEn, earlyNoGuards.BarkEn);
            Assert.NotEqual(interruptedNoGuards.LogCn, earlyNoGuards.LogCn);
            Assert.NotEqual(interruptedNoGuards.LogEn, earlyNoGuards.LogEn);

            // Reflects disarmedGuardBuffCount == 0 vs > 0 and includes guard count when > 0
            Assert.NotEqual(interruptedWithGuards.LogCn, interruptedNoGuards.LogCn);
            Assert.NotEqual(interruptedWithGuards.LogEn, interruptedNoGuards.LogEn);
            Assert.True(
                interruptedWithGuards.LogCn.Contains("2") || interruptedWithGuards.PayoffDetailCn.Contains("2"),
                $"HundredFace CN feedback should mention disarmed guard count '2'. Log='{interruptedWithGuards.LogCn}', Detail='{interruptedWithGuards.PayoffDetailCn}'");
            Assert.True(
                interruptedWithGuards.LogEn.Contains("2") || interruptedWithGuards.PayoffDetailEn.Contains("2"),
                $"HundredFace EN feedback should mention disarmed guard count '2'. Log='{interruptedWithGuards.LogEn}', Detail='{interruptedWithGuards.PayoffDetailEn}'");

            // Custom lockout window duration appears in feedback text
            Assert.True(
                earlyWithGuards.LogCn.Contains("14") || earlyWithGuards.PayoffDetailCn.Contains("14"),
                $"HundredFace CN feedback should mention custom lockout duration '14'. Log='{earlyWithGuards.LogCn}', Detail='{earlyWithGuards.PayoffDetailCn}'");
            Assert.True(
                earlyWithGuards.LogEn.Contains("14") || earlyWithGuards.PayoffDetailEn.Contains("14"),
                $"HundredFace EN feedback should mention custom lockout duration '14'. Log='{earlyWithGuards.LogEn}', Detail='{earlyWithGuards.PayoffDetailEn}'");

            // Negative guard count clamps to 0; invalid lockedWindowSeconds sanitizes to 10f
            foreach (float badWindow in new[] { 0f, -3f, float.NaN, float.PositiveInfinity, float.NegativeInfinity })
            {
                var clamped = BossFlavorPolicy.BuildHundredFaceOverloadFeedback(true, -5, badWindow);
                Assert.Equal(0, clamped.DisarmedGuardCount);
                Assert.Equal(10f, clamped.WindowSeconds);
                Assert.Equal(-6, clamped.AcPenalty);
                Assert.Equal(0, clamped.SavePenalty);
                Assert.True(clamped.LogCn.Contains("10") || clamped.PayoffDetailCn.Contains("10"));
                Assert.True(clamped.LogEn.Contains("10") || clamped.PayoffDetailEn.Contains("10"));
            }
            Assert.Equal(0, BossFlavorPolicy.BuildHundredFaceOverloadFeedback(false, int.MinValue, 10f).DisarmedGuardCount);
        }

        [Fact]
        public void BuildXanthirSwarmStepFeedback_HandlesStepOneSameElementAndTwoElementDispersal()
        {
            // Step 1/2: secondEnergyType == null
            var step1 = BossFlavorPolicy.BuildXanthirSwarmStepFeedback(0, null);
            Assert.False(step1.Dispersed);
            Assert.Equal(0, step1.FirstEnergyType);
            Assert.Null(step1.SecondEnergyType);
            Assert.Equal(0, step1.AcPenalty);
            Assert.Equal(0, step1.SavePenalty);
            Assert.Equal(0f, step1.ExposedSeconds);
            AssertLocalizedPair(step1.BarkCn, step1.BarkEn, "XanthirStep1.Bark");
            AssertLocalizedPair(step1.LogCn, step1.LogEn, "XanthirStep1.Log");
            Assert.Contains("火焰", step1.BarkCn);
            Assert.Contains("1/2", step1.BarkCn);
            Assert.Contains("火焰", step1.LogCn);
            Assert.Contains("1/2", step1.LogCn);
            Assert.True(ContainsIgnoreCase(step1.BarkEn, "Fire") && step1.BarkEn.Contains("1/2"), $"Unexpected BarkEn: {step1.BarkEn}");
            Assert.True(ContainsIgnoreCase(step1.LogEn, "Fire") && step1.LogEn.Contains("1/2"), $"Unexpected LogEn: {step1.LogEn}");
            Assert.NotNull(step1.PayoffDetailCn);
            Assert.NotNull(step1.PayoffDetailEn);

            // Duplicate element: secondEnergyType == firstEnergyType MUST NOT disperse
            var duplicate = BossFlavorPolicy.BuildXanthirSwarmStepFeedback(3, 3);
            Assert.False(duplicate.Dispersed);
            Assert.Equal(3, duplicate.FirstEnergyType);
            Assert.Null(duplicate.SecondEnergyType);
            Assert.Equal(0, duplicate.AcPenalty);
            Assert.Equal(0, duplicate.SavePenalty);
            Assert.Equal(0f, duplicate.ExposedSeconds);
            Assert.Contains("闪电", duplicate.BarkCn);
            Assert.Contains("1/2", duplicate.BarkCn);
            Assert.True(ContainsIgnoreCase(duplicate.BarkEn, "Electricity") && duplicate.BarkEn.Contains("1/2"));

            // Step 2/2: two distinct elements -> dispersed!
            var dispersed = BossFlavorPolicy.BuildXanthirSwarmStepFeedback(0, 1);
            Assert.True(dispersed.Dispersed);
            Assert.Equal(0, dispersed.FirstEnergyType);
            Assert.Equal(1, dispersed.SecondEnergyType);
            Assert.Equal(-4, dispersed.AcPenalty);
            Assert.Equal(0, dispersed.SavePenalty);
            Assert.Equal(12f, dispersed.ExposedSeconds);
            AssertLocalizedPair(dispersed.BarkCn, dispersed.BarkEn, "XanthirStep2.Bark");
            AssertLocalizedPair(dispersed.LogCn, dispersed.LogEn, "XanthirStep2.Log");
            AssertLocalizedPair(dispersed.PayoffDetailCn, dispersed.PayoffDetailEn, "XanthirStep2.Detail");

            // All 3 CN/EN channels explicitly name BOTH elements
            Assert.True(dispersed.BarkCn.Contains("火焰") && dispersed.BarkCn.Contains("寒冷"), $"BarkCn missing both elements: {dispersed.BarkCn}");
            Assert.True(dispersed.LogCn.Contains("火焰") && dispersed.LogCn.Contains("寒冷"), $"LogCn missing both elements: {dispersed.LogCn}");
            Assert.True(dispersed.PayoffDetailCn.Contains("火焰") && dispersed.PayoffDetailCn.Contains("寒冷"), $"PayoffDetailCn missing both elements: {dispersed.PayoffDetailCn}");

            Assert.True(ContainsIgnoreCase(dispersed.BarkEn, "Fire") && ContainsIgnoreCase(dispersed.BarkEn, "Cold"), $"BarkEn missing both elements: {dispersed.BarkEn}");
            Assert.True(ContainsIgnoreCase(dispersed.LogEn, "Fire") && ContainsIgnoreCase(dispersed.LogEn, "Cold"), $"LogEn missing both elements: {dispersed.LogEn}");
            Assert.True(ContainsIgnoreCase(dispersed.PayoffDetailEn, "Fire") && ContainsIgnoreCase(dispersed.PayoffDetailEn, "Cold"), $"PayoffDetailEn missing both elements: {dispersed.PayoffDetailEn}");

            // Out-of-range energy types fall back safely to 元素 / Element
            var unknownPair = BossFlavorPolicy.BuildXanthirSwarmStepFeedback(-1, 4);
            Assert.True(unknownPair.Dispersed);
            Assert.Equal(-4, unknownPair.AcPenalty);
            Assert.Contains("元素", unknownPair.LogCn);
            Assert.Contains("强酸", unknownPair.LogCn);
            Assert.True(ContainsIgnoreCase(unknownPair.LogEn, "Element") && ContainsIgnoreCase(unknownPair.LogEn, "Acid"));
        }

        [Fact]
        public void BuildXanthirSwarmStepFeedback_ExhaustiveAll11x11StandardEnergyPairs()
        {
            for (int first = 0; first <= 10; first++)
            {
                string firstCn = BossFlavorPolicy.FormatEnergyName(first, zh: true);
                string firstEn = BossFlavorPolicy.FormatEnergyName(first, zh: false);

                for (int second = 0; second <= 10; second++)
                {
                    var fb = BossFlavorPolicy.BuildXanthirSwarmStepFeedback(first, second);
                    Assert.Equal(0, fb.SavePenalty);
                    Assert.Equal(first, fb.FirstEnergyType);

                    if (first == second)
                    {
                        Assert.False(fb.Dispersed);
                        Assert.Null(fb.SecondEnergyType);
                        Assert.Equal(0, fb.AcPenalty);
                        Assert.Equal(0f, fb.ExposedSeconds);
                        Assert.Contains(firstCn, fb.LogCn);
                        Assert.Contains("1/2", fb.LogCn);
                        Assert.True(ContainsIgnoreCase(fb.LogEn, firstEn) && fb.LogEn.Contains("1/2"));
                    }
                    else
                    {
                        string secondCn = BossFlavorPolicy.FormatEnergyName(second, zh: true);
                        string secondEn = BossFlavorPolicy.FormatEnergyName(second, zh: false);

                        Assert.True(fb.Dispersed);
                        Assert.Equal(second, fb.SecondEnergyType);
                        Assert.Equal(-4, fb.AcPenalty);
                        Assert.Equal(12f, fb.ExposedSeconds);
                        Assert.True(fb.BarkCn.Contains(firstCn) && fb.BarkCn.Contains(secondCn));
                        Assert.True(fb.LogCn.Contains(firstCn) && fb.LogCn.Contains(secondCn));
                        Assert.True(fb.PayoffDetailCn.Contains(firstCn) && fb.PayoffDetailCn.Contains(secondCn));
                        Assert.True(ContainsIgnoreCase(fb.BarkEn, firstEn) && ContainsIgnoreCase(fb.BarkEn, secondEn));
                        Assert.True(ContainsIgnoreCase(fb.LogEn, firstEn) && ContainsIgnoreCase(fb.LogEn, secondEn));
                        Assert.True(ContainsIgnoreCase(fb.PayoffDetailEn, firstEn) && ContainsIgnoreCase(fb.PayoffDetailEn, secondEn));
                    }
                }
            }
        }

        // =====================================================================
        // 5. Drezen Citadel Duo (Staunton Vhane & Minagho)
        // =====================================================================

        [Fact]
        public void BuildDrezenDuoReaction_StauntonVaneStatsAndDistinctWoundedVsDefeatedMessaging()
        {
            var wounded = BossFlavorPolicy.BuildDrezenDuoReaction(BossId.StauntonVane, partnerDefeated: false);
            var defeated = BossFlavorPolicy.BuildDrezenDuoReaction(BossId.StauntonVane, partnerDefeated: true);

            foreach (var r in new[] { wounded, defeated })
            {
                Assert.True(r.Valid);
                Assert.Equal(BossId.StauntonVane, r.ReactingBoss);
                Assert.Equal(2, r.AttackBonus);
                Assert.Equal(4, r.DamageBonus);
                Assert.Equal(15, r.SpeedBonus);
                Assert.Equal(0, r.NaturalArmorBonus);
                Assert.Equal(-2, r.AcPenalty);
                Assert.Equal(0, r.SaveBonus);
                Assert.Equal(0, r.SavePenalty);

                AssertLocalizedPair(r.BarkCn, r.BarkEn, "Staunton.Bark");
                AssertLocalizedPair(r.LogCn, r.LogEn, "Staunton.Log");
                AssertLocalizedPair(r.BattleReportCn, r.BattleReportEn, "Staunton.BattleReport");

                // Calls out Reckless Opening (-2 AC)
                Assert.True(r.LogCn.Contains("-2") || r.BattleReportCn.Contains("-2"),
                    $"Staunton CN should call out -2 AC. Log='{r.LogCn}', Report='{r.BattleReportCn}'");
                Assert.True(r.LogEn.Contains("-2") || r.BattleReportEn.Contains("-2"),
                    $"Staunton EN should call out -2 AC. Log='{r.LogEn}', Report='{r.BattleReportEn}'");
            }

            Assert.False(wounded.PartnerDefeated);
            Assert.True(defeated.PartnerDefeated);
            Assert.NotEqual(wounded.BarkCn, defeated.BarkCn);
            Assert.NotEqual(wounded.BarkEn, defeated.BarkEn);
            Assert.NotEqual(wounded.LogCn, defeated.LogCn);
            Assert.NotEqual(wounded.LogEn, defeated.LogEn);
        }

        [Fact]
        public void BuildDrezenDuoReaction_MinaghoStatsCounterplayHintsAndDistinctMessaging()
        {
            var wounded = BossFlavorPolicy.BuildDrezenDuoReaction(BossId.MinaghoDrezen, partnerDefeated: false);
            var defeated = BossFlavorPolicy.BuildDrezenDuoReaction(BossId.MinaghoDrezen, partnerDefeated: true);

            foreach (var r in new[] { wounded, defeated })
            {
                Assert.True(r.Valid);
                Assert.Equal(BossId.MinaghoDrezen, r.ReactingBoss);
                Assert.Equal(0, r.AttackBonus);
                Assert.Equal(0, r.DamageBonus);
                Assert.Equal(15, r.SpeedBonus);
                Assert.Equal(3, r.NaturalArmorBonus);
                Assert.Equal(0, r.AcPenalty);
                Assert.Equal(0, r.SaveBonus);
                Assert.Equal(0, r.SavePenalty);

                AssertLocalizedPair(r.BarkCn, r.BarkEn, "Minagho.Bark");
                AssertLocalizedPair(r.LogCn, r.LogEn, "Minagho.Log");
                AssertLocalizedPair(r.BattleReportCn, r.BattleReportEn, "Minagho.BattleReport");

                // Mentions touch bypass & Hold Person counterplay
                string combinedCn = $"{r.LogCn} {r.BattleReportCn}";
                string combinedEn = $"{r.LogEn} {r.BattleReportEn}";
                Assert.Contains("接触", combinedCn);
                Assert.Contains("定身", combinedCn);
                Assert.True(ContainsIgnoreCase(combinedEn, "touch"), $"Minagho EN missing touch bypass callout: {combinedEn}");
                Assert.True(ContainsIgnoreCase(combinedEn, "Hold Person"), $"Minagho EN missing Hold Person callout: {combinedEn}");
            }

            Assert.False(wounded.PartnerDefeated);
            Assert.True(defeated.PartnerDefeated);
            Assert.NotEqual(wounded.BarkCn, defeated.BarkCn);
            Assert.NotEqual(wounded.BarkEn, defeated.BarkEn);
            Assert.NotEqual(wounded.LogCn, defeated.LogCn);
            Assert.NotEqual(wounded.LogEn, defeated.LogEn);
        }

        [Fact]
        public void BuildDrezenDuoReaction_NonDuoAndInvalidBossIdsReturnInvalidEmptyZeroedResult()
        {
            var nonDuoIds = Enum.GetValues(typeof(BossId))
                .Cast<BossId>()
                .Where(id => id != BossId.StauntonVane && id != BossId.MinaghoDrezen)
                .Concat(new[] { (BossId)(-1), (BossId)999 });

            foreach (var id in nonDuoIds)
            {
                foreach (bool partnerDefeated in new[] { false, true })
                {
                    var r = BossFlavorPolicy.BuildDrezenDuoReaction(id, partnerDefeated);
                    Assert.False(r.Valid);
                    Assert.Equal(0, r.AttackBonus);
                    Assert.Equal(0, r.DamageBonus);
                    Assert.Equal(0, r.SpeedBonus);
                    Assert.Equal(0, r.NaturalArmorBonus);
                    Assert.Equal(0, r.AcPenalty);
                    Assert.Equal(0, r.SaveBonus);
                    Assert.Equal(0, r.SavePenalty);
                    Assert.Equal(string.Empty, r.BarkCn);
                    Assert.Equal(string.Empty, r.BarkEn);
                    Assert.Equal(string.Empty, r.LogCn);
                    Assert.Equal(string.Empty, r.LogEn);
                    Assert.Equal(string.Empty, r.BattleReportCn);
                    Assert.Equal(string.Empty, r.BattleReportEn);
                }
            }
        }

        // =====================================================================
        // 6. Multi-Wave Telegraph Rhythm, Interrupt Feedback & Queue Integration
        // =====================================================================

        [Theory]
        [InlineData(BossActionEffectKind.FrostTideTelegraph)]
        [InlineData(BossActionEffectKind.FinalTide)]
        [InlineData(BossActionEffectKind.Storm)]
        [InlineData(BossActionEffectKind.Mischief)]
        [InlineData(BossActionEffectKind.None)]
        [InlineData((BossActionEffectKind)999)]
        public void BuildWaveTelegraphLabel_SingleWaveReturnsEmptyBadgesAndHints(BossActionEffectKind effectKind)
        {
            var label = BossFlavorPolicy.BuildWaveTelegraphLabel(effectKind, zeroBasedPulseIndex: 0, totalWaves: 1);
            Assert.Equal(1, label.WaveNumber);
            Assert.Equal(1, label.TotalWaves);
            Assert.Equal(0, label.RemainingAfterCurrent);
            Assert.False(label.IsMultiWave);
            Assert.Equal(string.Empty, label.BadgeCn);
            Assert.Equal(string.Empty, label.BadgeEn);
            Assert.Equal(string.Empty, label.RhythmHintCn);
            Assert.Equal(string.Empty, label.RhythmHintEn);
        }

        [Fact]
        public void BuildWaveTelegraphLabel_FinalTideSequencesFrostFireLightning()
        {
            var w0 = BossFlavorPolicy.BuildWaveTelegraphLabel(BossActionEffectKind.FinalTide, 0, 3);
            var w1 = BossFlavorPolicy.BuildWaveTelegraphLabel(BossActionEffectKind.FinalTide, 1, 3);
            var w2 = BossFlavorPolicy.BuildWaveTelegraphLabel(BossActionEffectKind.FinalTide, 2, 3);

            Assert.True(w0.IsMultiWave && w1.IsMultiWave && w2.IsMultiWave);
            Assert.Equal(1, w0.WaveNumber);
            Assert.Equal(3, w0.TotalWaves);
            Assert.Equal(2, w0.RemainingAfterCurrent);
            Assert.Equal("第 1/3 波", w0.BadgeCn);
            Assert.Equal("Wave 1/3", w0.BadgeEn);

            Assert.Equal(2, w1.WaveNumber);
            Assert.Equal(1, w1.RemainingAfterCurrent);
            Assert.Equal("第 2/3 波", w1.BadgeCn);
            Assert.Equal("Wave 2/3", w1.BadgeEn);

            Assert.Equal(3, w2.WaveNumber);
            Assert.Equal(0, w2.RemainingAfterCurrent);
            Assert.Equal("第 3/3 波", w2.BadgeCn);
            Assert.Equal("Wave 3/3", w2.BadgeEn);

            AssertLocalizedPair(w0.RhythmHintCn, w0.RhythmHintEn, "FinalTide.W0");
            AssertLocalizedPair(w1.RhythmHintCn, w1.RhythmHintEn, "FinalTide.W1");
            AssertLocalizedPair(w2.RhythmHintCn, w2.RhythmHintEn, "FinalTide.W2");

            // Distinct progression & Frost -> Fire -> Lightning callouts
            Assert.Equal(3, new HashSet<string> { w0.RhythmHintCn, w1.RhythmHintCn, w2.RhythmHintCn }.Count);
            Assert.Equal(3, new HashSet<string> { w0.RhythmHintEn, w1.RhythmHintEn, w2.RhythmHintEn }.Count);

            Assert.True(ContainsIgnoreCase(w0.RhythmHintEn, "Frost") && ContainsIgnoreCase(w0.RhythmHintEn, "Fire"),
                $"FinalTide W0 EN should cue Frost -> Fire: {w0.RhythmHintEn}");
            Assert.True(ContainsIgnoreCase(w1.RhythmHintEn, "Fire") && ContainsIgnoreCase(w1.RhythmHintEn, "Lightning"),
                $"FinalTide W1 EN should cue Fire -> Lightning: {w1.RhythmHintEn}");
            Assert.True(ContainsIgnoreCase(w2.RhythmHintEn, "Lightning"),
                $"FinalTide W2 EN should cue Lightning: {w2.RhythmHintEn}");

            Assert.True((w0.RhythmHintCn.Contains("冰") || w0.RhythmHintCn.Contains("寒")) && (w0.RhythmHintCn.Contains("火") || w0.RhythmHintCn.Contains("焰")),
                $"FinalTide W0 CN should cue Frost -> Fire: {w0.RhythmHintCn}");
            Assert.True((w1.RhythmHintCn.Contains("火") || w1.RhythmHintCn.Contains("焰")) && (w1.RhythmHintCn.Contains("雷") || w1.RhythmHintCn.Contains("电")),
                $"FinalTide W1 CN should cue Fire -> Lightning: {w1.RhythmHintCn}");
            Assert.True(w2.RhythmHintCn.Contains("雷") || w2.RhythmHintCn.Contains("电"),
                $"FinalTide W2 CN should cue Lightning: {w2.RhythmHintCn}");
        }

        [Fact]
        public void BuildWaveTelegraphLabel_NonStandardWaveCountsForNamedEffectsNeverThrow()
        {
            foreach (var effect in new[] { BossActionEffectKind.FinalTide, BossActionEffectKind.Storm, BossActionEffectKind.Mischief })
            {
                foreach (int total in new[] { 2, 4, 5 })
                {
                    for (int idx = 0; idx < total; idx++)
                    {
                        var label = BossFlavorPolicy.BuildWaveTelegraphLabel(effect, idx, total);
                        Assert.True(label.IsMultiWave);
                        Assert.Equal(idx + 1, label.WaveNumber);
                        Assert.Equal(total, label.TotalWaves);
                        Assert.Equal(total - (idx + 1), label.RemainingAfterCurrent);
                        Assert.Equal($"第 {idx + 1}/{total} 波", label.BadgeCn);
                        Assert.Equal($"Wave {idx + 1}/{total}", label.BadgeEn);
                        AssertLocalizedPair(label.RhythmHintCn, label.RhythmHintEn, $"{effect}({idx}/{total})");
                    }
                }
            }
        }

        [Fact]
        public void BuildWaveTelegraphLabel_StormMischiefAndGenericFallbackShowAccurateRemainingCounts()
        {
            // Storm (3 waves)
            var s0 = BossFlavorPolicy.BuildWaveTelegraphLabel(BossActionEffectKind.Storm, 0, 3);
            var s1 = BossFlavorPolicy.BuildWaveTelegraphLabel(BossActionEffectKind.Storm, 1, 3);
            var s2 = BossFlavorPolicy.BuildWaveTelegraphLabel(BossActionEffectKind.Storm, 2, 3);

            Assert.Equal("第 1/3 波", s0.BadgeCn);
            Assert.Equal("Wave 1/3", s0.BadgeEn);
            Assert.Equal(2, s0.RemainingAfterCurrent);
            Assert.Equal(1, s1.RemainingAfterCurrent);
            Assert.Equal(0, s2.RemainingAfterCurrent);
            AssertLocalizedPair(s0.RhythmHintCn, s0.RhythmHintEn, "Storm.W0");
            AssertLocalizedPair(s1.RhythmHintCn, s1.RhythmHintEn, "Storm.W1");
            AssertLocalizedPair(s2.RhythmHintCn, s2.RhythmHintEn, "Storm.W2");
            Assert.Contains("2", s0.RhythmHintCn);
            Assert.Contains("2", s0.RhythmHintEn);
            Assert.Contains("1", s1.RhythmHintCn);
            Assert.Contains("1", s1.RhythmHintEn);

            // Mischief (2 waves)
            var m0 = BossFlavorPolicy.BuildWaveTelegraphLabel(BossActionEffectKind.Mischief, 0, 2);
            var m1 = BossFlavorPolicy.BuildWaveTelegraphLabel(BossActionEffectKind.Mischief, 1, 2);
            Assert.Equal("第 1/2 波", m0.BadgeCn);
            Assert.Equal("Wave 1/2", m0.BadgeEn);
            Assert.Equal(1, m0.RemainingAfterCurrent);
            Assert.Equal("第 2/2 波", m1.BadgeCn);
            Assert.Equal("Wave 2/2", m1.BadgeEn);
            Assert.Equal(0, m1.RemainingAfterCurrent);
            AssertLocalizedPair(m0.RhythmHintCn, m0.RhythmHintEn, "Mischief.W0");
            AssertLocalizedPair(m1.RhythmHintCn, m1.RhythmHintEn, "Mischief.W1");
            Assert.Contains("1", m0.RhythmHintCn);
            Assert.Contains("1", m0.RhythmHintEn);
            Assert.NotEqual(m0.RhythmHintCn, m1.RhythmHintCn);
            Assert.NotEqual(m0.RhythmHintEn, m1.RhythmHintEn);

            // Generic multi-wave fallback
            var g0 = BossFlavorPolicy.BuildWaveTelegraphLabel(BossActionEffectKind.Hellfire, 0, 3);
            var g2 = BossFlavorPolicy.BuildWaveTelegraphLabel((BossActionEffectKind)999, 2, 3);
            Assert.True(g0.IsMultiWave && g2.IsMultiWave);
            Assert.Equal("第 1/3 波", g0.BadgeCn);
            Assert.Equal("Wave 3/3", g2.BadgeEn);
            AssertLocalizedPair(g0.RhythmHintCn, g0.RhythmHintEn, "Generic.W0");
            AssertLocalizedPair(g2.RhythmHintCn, g2.RhythmHintEn, "Generic.W2");
        }

        [Theory]
        [InlineData(-1, 3, 1, 3, 2, true)]
        [InlineData(int.MinValue, 3, 1, 3, 2, true)]
        [InlineData(3, 3, 3, 3, 0, true)]
        [InlineData(int.MaxValue, 3, 3, 3, 0, true)]
        [InlineData(0, 0, 1, 1, 0, false)]
        [InlineData(5, -3, 1, 1, 0, false)]
        [InlineData(-5, int.MinValue, 1, 1, 0, false)]
        public void BuildWaveTelegraphLabel_ClampsOutOfRangeInputsWithoutThrowing(
            int pulseIndex,
            int totalWaves,
            int expectedWave,
            int expectedTotal,
            int expectedRemaining,
            bool expectedMulti)
        {
            var label = BossFlavorPolicy.BuildWaveTelegraphLabel(BossActionEffectKind.Storm, pulseIndex, totalWaves);
            Assert.Equal(expectedWave, label.WaveNumber);
            Assert.Equal(expectedTotal, label.TotalWaves);
            Assert.Equal(expectedRemaining, label.RemainingAfterCurrent);
            Assert.Equal(expectedMulti, label.IsMultiWave);

            if (expectedMulti)
            {
                Assert.Equal($"第 {expectedWave}/{expectedTotal} 波", label.BadgeCn);
                Assert.Equal($"Wave {expectedWave}/{expectedTotal}", label.BadgeEn);
                AssertLocalizedPair(label.RhythmHintCn, label.RhythmHintEn, "ClampedMulti");
            }
            else
            {
                Assert.Equal(string.Empty, label.BadgeCn);
                Assert.Equal(string.Empty, label.BadgeEn);
                Assert.Equal(string.Empty, label.RhythmHintCn);
                Assert.Equal(string.Empty, label.RhythmHintEn);
            }
        }

        [Fact]
        public void BuildWaveInterruptFeedback_DistinguishesClutchFinalSingleAndQuasitBacklash()
        {
            // 1. Khorramzadeh wave 1/3 cancelling 2 follow-up waves -> multi-wave clutch
            var khorrClutch = BossFlavorPolicy.BuildWaveInterruptFeedback(
                BossId.Khorramzadeh, "Khorramzadeh", interruptedWaveNumber: 1, totalWaves: 3, cancelledFollowUpWaves: 2);
            Assert.Equal(BossId.Khorramzadeh, khorrClutch.BossId);
            Assert.Equal(1, khorrClutch.InterruptedWaveNumber);
            Assert.Equal(3, khorrClutch.TotalWaves);
            Assert.Equal(2, khorrClutch.CancelledFollowUpWaves);
            Assert.Equal(3, khorrClutch.CancelledTotalWaves);
            Assert.True(khorrClutch.IsMultiWaveClutch);
            Assert.False(khorrClutch.AppliesQuasitSelfBacklash);
            AssertLocalizedPair(khorrClutch.BarkCn, khorrClutch.BarkEn, "KhorrClutch.Bark");
            AssertLocalizedPair(khorrClutch.LogCn, khorrClutch.LogEn, "KhorrClutch.Log");
            AssertLocalizedPair(khorrClutch.PayoffDetailCn, khorrClutch.PayoffDetailEn, "KhorrClutch.Detail");
            Assert.Contains("2", khorrClutch.LogCn);
            Assert.Contains("2", khorrClutch.LogEn);
            Assert.Contains("Khorramzadeh", khorrClutch.LogEn);

            // 2. Areelu wave 1/3 cancelling 2 follow-up waves & wave 2/3 cancelling 1 follow-up wave
            var areeluClutch = BossFlavorPolicy.BuildWaveInterruptFeedback(
                BossId.Areelu, "阿瑞露", interruptedWaveNumber: 1, totalWaves: 3, cancelledFollowUpWaves: 2);
            Assert.True(areeluClutch.IsMultiWaveClutch);
            Assert.False(areeluClutch.AppliesQuasitSelfBacklash);
            Assert.Equal(2, areeluClutch.CancelledFollowUpWaves);
            Assert.Equal(3, areeluClutch.CancelledTotalWaves);
            Assert.Contains("2", areeluClutch.LogCn);
            Assert.Contains("阿瑞露", areeluClutch.LogCn);

            var wave2Clutch = BossFlavorPolicy.BuildWaveInterruptFeedback(
                BossId.Areelu, "Areelu", interruptedWaveNumber: 2, totalWaves: 3, cancelledFollowUpWaves: 1);
            Assert.True(wave2Clutch.IsMultiWaveClutch);
            Assert.False(wave2Clutch.AppliesQuasitSelfBacklash);
            Assert.Equal(2, wave2Clutch.InterruptedWaveNumber);
            Assert.Equal(1, wave2Clutch.CancelledFollowUpWaves);
            Assert.Equal(2, wave2Clutch.CancelledTotalWaves);
            Assert.Contains("1", wave2Clutch.LogCn);
            Assert.Contains("1", wave2Clutch.LogEn);

            // 3. Wave 3/3 final wave interrupt (0 follow-up waves)
            var finalWave = BossFlavorPolicy.BuildWaveInterruptFeedback(
                BossId.Khorramzadeh, "Khorramzadeh", interruptedWaveNumber: 3, totalWaves: 3, cancelledFollowUpWaves: 0);
            Assert.False(finalWave.IsMultiWaveClutch);
            Assert.False(finalWave.AppliesQuasitSelfBacklash);
            Assert.Equal(3, finalWave.InterruptedWaveNumber);
            Assert.Equal(3, finalWave.TotalWaves);
            Assert.Equal(0, finalWave.CancelledFollowUpWaves);
            Assert.Equal(1, finalWave.CancelledTotalWaves);
            AssertLocalizedPair(finalWave.BarkCn, finalWave.BarkEn, "FinalWave.Bark");
            AssertLocalizedPair(finalWave.LogCn, finalWave.LogEn, "FinalWave.Log");
            AssertLocalizedPair(finalWave.PayoffDetailCn, finalWave.PayoffDetailEn, "FinalWave.Detail");

            // 4. Single-wave boss interrupt
            var singleWave = BossFlavorPolicy.BuildWaveInterruptFeedback(
                BossId.Blightmaw, "Blightmaw", interruptedWaveNumber: 1, totalWaves: 1, cancelledFollowUpWaves: 0);
            Assert.False(singleWave.IsMultiWaveClutch);
            Assert.False(singleWave.AppliesQuasitSelfBacklash);
            Assert.Equal(1, singleWave.InterruptedWaveNumber);
            Assert.Equal(1, singleWave.TotalWaves);
            Assert.Equal(0, singleWave.CancelledFollowUpWaves);
            Assert.Equal(1, singleWave.CancelledTotalWaves);
            AssertLocalizedPair(singleWave.BarkCn, singleWave.BarkEn, "SingleWave.Bark");
            AssertLocalizedPair(singleWave.LogCn, singleWave.LogEn, "SingleWave.Log");
            AssertLocalizedPair(singleWave.PayoffDetailCn, singleWave.PayoffDetailEn, "SingleWave.Detail");

            // Clutch, final-wave, and single-wave messaging must be distinct
            Assert.NotEqual(khorrClutch.LogCn, finalWave.LogCn);
            Assert.NotEqual(khorrClutch.LogEn, finalWave.LogEn);
            Assert.NotEqual(finalWave.LogCn, singleWave.LogCn);
            Assert.NotEqual(finalWave.LogEn, singleWave.LogEn);

            // 5. Pathetic Quasit interrupt -> self backlash flag + humorous messaging
            var quasitW1 = BossFlavorPolicy.BuildWaveInterruptFeedback(
                BossId.PatheticQuasit, "Pathetic Quasit", interruptedWaveNumber: 1, totalWaves: 2, cancelledFollowUpWaves: 1);
            var quasitW2 = BossFlavorPolicy.BuildWaveInterruptFeedback(
                BossId.PatheticQuasit, "Pathetic Quasit", interruptedWaveNumber: 2, totalWaves: 2, cancelledFollowUpWaves: 0);
            Assert.True(quasitW1.AppliesQuasitSelfBacklash);
            Assert.True(quasitW1.IsMultiWaveClutch);
            Assert.Equal(1, quasitW1.CancelledFollowUpWaves);
            Assert.Equal(2, quasitW1.CancelledTotalWaves);
            Assert.True(quasitW2.AppliesQuasitSelfBacklash);
            Assert.False(quasitW2.IsMultiWaveClutch);
            Assert.Equal(0, quasitW2.CancelledFollowUpWaves);
            Assert.Equal(1, quasitW2.CancelledTotalWaves);
            AssertLocalizedPair(quasitW1.BarkCn, quasitW1.BarkEn, "QuasitInterruptW1.Bark");
            AssertLocalizedPair(quasitW1.LogCn, quasitW1.LogEn, "QuasitInterruptW1.Log");
            AssertLocalizedPair(quasitW1.PayoffDetailCn, quasitW1.PayoffDetailEn, "QuasitInterruptW1.Detail");
            AssertLocalizedPair(quasitW2.BarkCn, quasitW2.BarkEn, "QuasitInterruptW2.Bark");
            AssertLocalizedPair(quasitW2.LogCn, quasitW2.LogEn, "QuasitInterruptW2.Log");

            // Quasit backlash messaging differs from generic boss with same wave numbers
            var genericTwoWave = BossFlavorPolicy.BuildWaveInterruptFeedback(
                BossId.Baphomet, "Pathetic Quasit", interruptedWaveNumber: 1, totalWaves: 2, cancelledFollowUpWaves: 1);
            Assert.False(genericTwoWave.AppliesQuasitSelfBacklash);
            Assert.NotEqual(quasitW1.BarkCn, genericTwoWave.BarkCn);
            Assert.NotEqual(quasitW1.BarkEn, genericTwoWave.BarkEn);
        }

        [Theory]
        [InlineData(null, -5, 0, -2, 1, 1, 0, 1, false)]
        [InlineData("", int.MinValue, int.MinValue, int.MinValue, 1, 1, 0, 1, false)]
        [InlineData("   \t ", 99, 3, 99, 3, 3, 2, 3, true)]
        [InlineData("   ", 0, 3, -1, 1, 3, 0, 1, false)]
        [InlineData(null, int.MaxValue, 2, int.MaxValue, 2, 2, 1, 2, true)]
        [InlineData("  ", 1, 1, 5, 1, 1, 0, 1, false)]
        public void BuildWaveInterruptFeedback_SanitizesBlankNamesAndOutOfRangeCounts(
            string displayName,
            int interruptedWave,
            int totalWaves,
            int cancelledFollowUp,
            int expectedWave,
            int expectedTotal,
            int expectedFollowUp,
            int expectedTotalCancelled,
            bool expectedClutch)
        {
            var fb = BossFlavorPolicy.BuildWaveInterruptFeedback(
                BossId.Areelu, displayName, interruptedWave, totalWaves, cancelledFollowUp);

            Assert.Equal(expectedWave, fb.InterruptedWaveNumber);
            Assert.Equal(expectedTotal, fb.TotalWaves);
            Assert.Equal(expectedFollowUp, fb.CancelledFollowUpWaves);
            Assert.Equal(expectedTotalCancelled, fb.CancelledTotalWaves);
            Assert.Equal(expectedClutch, fb.IsMultiWaveClutch);
            AssertLocalizedPair(fb.BarkCn, fb.BarkEn, "SanitizedInterrupt.Bark");
            AssertLocalizedPair(fb.LogCn, fb.LogEn, "SanitizedInterrupt.Log");
            AssertLocalizedPair(fb.PayoffDetailCn, fb.PayoffDetailEn, "SanitizedInterrupt.Detail");

            // Blank displayName falls back to 首领 / Boss
            Assert.Contains("首领", fb.LogCn);
            Assert.True(ContainsIgnoreCase(fb.LogEn, "Boss"), $"Sanitized LogEn should use fallback 'Boss': {fb.LogEn}");
        }

        [Fact]
        public void BuildWaveInterruptFeedback_OnlyPatheticQuasitAppliesSelfBacklashAcrossAllBossIds()
        {
            var allIds = Enum.GetValues(typeof(BossId))
                .Cast<BossId>()
                .Concat(new[] { (BossId)(-1), (BossId)999 });

            foreach (BossId id in allIds)
            {
                var fb = BossFlavorPolicy.BuildWaveInterruptFeedback(id, "BossName", 1, 2, 1);
                Assert.Equal(id == BossId.PatheticQuasit, fb.AppliesQuasitSelfBacklash);
                Assert.Equal(id, fb.BossId);
                AssertLocalizedPair(fb.BarkCn, fb.BarkEn, $"Interrupt({id}).Bark");
                AssertLocalizedPair(fb.LogCn, fb.LogEn, $"Interrupt({id}).Log");
                AssertLocalizedPair(fb.PayoffDetailCn, fb.PayoffDetailEn, $"Interrupt({id}).Detail");
            }
        }

        // =====================================================================
        // 7. BossTelegraphQueue Extensions & End-to-End Integration
        // =====================================================================

        [Fact]
        public void BossTelegraphQueue_EmptyQueueInspectionAndFinishPulseAreSafe()
        {
            var storm = BossCatalog.Encounters[BossId.Khorramzadeh].Phases[0];
            var queue = new BossTelegraphQueue();

            Assert.False(queue.HasPending);
            Assert.Null(queue.PeekNextPhase());
            Assert.Equal(0, queue.RemainingPulsesFor(storm));
            Assert.Equal(0, queue.RemainingPulsesFor(null));
            Assert.Equal(0, queue.FinishPulse(storm, 10f, interrupted: true));
            Assert.Equal(0, queue.FinishPulse(storm, 10f, interrupted: false));
            Assert.Equal(0, queue.FinishPulse(null, 10f, interrupted: true));
            Assert.False(queue.HasPending);
            Assert.Null(queue.PeekNextPhase());

            // Single-pulse phase: Enqueue -> Advance -> FinishPulse(interrupted: true) returns 0
            var single = BossCatalog.Encounters[BossId.WaterElemental].Phases[0];
            queue.Enqueue(single, 0f);
            Assert.True(queue.HasPending);
            Assert.Same(single, queue.PeekNextPhase());
            Assert.Equal(1, queue.RemainingPulsesFor(single));
            queue.Advance(0f);
            Assert.False(queue.HasPending);
            Assert.Equal(0, queue.RemainingPulsesFor(single));
            Assert.Equal(0, queue.FinishPulse(single, 0f, interrupted: true));
        }

        [Fact]
        public void BossTelegraphQueue_StormInterruptAtWave1Wave2Wave3ReturnsExactCancelledCounts()
        {
            var storm = BossCatalog.Encounters[BossId.Khorramzadeh].Phases[0];

            // Interrupt on wave 1/3 -> cancels 2 remaining pulses
            var q1 = new BossTelegraphQueue();
            q1.Enqueue(storm, 0f);
            Assert.True(q1.HasPending);
            Assert.Same(storm, q1.PeekNextPhase());
            Assert.Equal(3, q1.RemainingPulsesFor(storm));
            // Non-mutating check: inspecting twice preserves count
            Assert.Same(storm, q1.PeekNextPhase());
            Assert.Equal(3, q1.RemainingPulsesFor(storm));

            q1.Advance(0f, "ally1");
            Assert.True(q1.HasPending);
            Assert.Same(storm, q1.PeekNextPhase());
            Assert.Equal(2, q1.RemainingPulsesFor(storm));

            int cancelled1 = q1.FinishPulse(storm, 1f, interrupted: true);
            Assert.Equal(2, cancelled1);
            Assert.False(q1.HasPending);
            Assert.Null(q1.PeekNextPhase());
            Assert.Equal(0, q1.RemainingPulsesFor(storm));

            // Interrupt on wave 2/3 -> wave 1 finished cleanly (returns 0), wave 2 interrupt cancels 1
            var q2 = new BossTelegraphQueue();
            q2.Enqueue(storm, 0f);
            q2.Advance(0f, "ally1");
            Assert.Equal(0, q2.FinishPulse(storm, 2.5f, interrupted: false));
            Assert.Equal(2, q2.RemainingPulsesFor(storm));

            Assert.Same(storm, q2.Ready(8f));
            q2.Advance(8f, "ally2");
            Assert.Equal(1, q2.RemainingPulsesFor(storm));

            int cancelled2 = q2.FinishPulse(storm, 9f, interrupted: true);
            Assert.Equal(1, cancelled2);
            Assert.False(q2.HasPending);
            Assert.Null(q2.PeekNextPhase());
            Assert.Equal(0, q2.RemainingPulsesFor(storm));

            // Interrupt on wave 3/3 -> waves 1 & 2 finished cleanly, wave 3 interrupt cancels 0
            var q3 = new BossTelegraphQueue();
            q3.Enqueue(storm, 0f);
            q3.Advance(0f, "ally1");
            Assert.Equal(0, q3.FinishPulse(storm, 2.5f, interrupted: false));
            q3.Advance(8f, "ally2");
            Assert.Equal(0, q3.FinishPulse(storm, 10.5f, interrupted: false));
            q3.Advance(16f, "ally3");
            Assert.False(q3.HasPending);
            Assert.Equal(0, q3.RemainingPulsesFor(storm));

            int cancelled3 = q3.FinishPulse(storm, 17f, interrupted: true);
            Assert.Equal(0, cancelled3);
            Assert.False(q3.HasPending);
        }

        [Fact]
        public void BossTelegraphQueue_FinalTideInterruptPreservesQueuedDistinctPhaseAndCountsLeadingContiguousOnly()
        {
            var finalTide = BossCatalog.Encounters[BossId.Areelu].Phases[1];
            var rift = BossCatalog.Encounters[BossId.Areelu].Phases[0];
            var queue = new BossTelegraphQueue();

            // Enqueue: FinalTide (3), Rift (1), FinalTide (3)
            queue.Enqueue(finalTide, 0f);
            queue.Enqueue(rift, 0f);
            queue.Enqueue(finalTide, 0f);

            // RemainingPulsesFor MUST count only leading contiguous copies of finalTide (3, not 6)
            Assert.True(queue.HasPending);
            Assert.Same(finalTide, queue.PeekNextPhase());
            Assert.Equal(3, queue.RemainingPulsesFor(finalTide));
            Assert.Equal(0, queue.RemainingPulsesFor(rift));

            // Start wave 1 of first FinalTide
            queue.Advance(0f, "ally1");
            Assert.Equal(2, queue.RemainingPulsesFor(finalTide));

            // Wrong phase interrupted must NOT drop head pulses
            Assert.Equal(0, queue.FinishPulse(rift, 0.5f, interrupted: true));
            Assert.Equal(2, queue.RemainingPulsesFor(finalTide));

            // Interrupting FinalTide cancels ONLY the 2 remaining pulses of the leading FinalTide
            int cancelled = queue.FinishPulse(finalTide, 1f, interrupted: true);
            Assert.Equal(2, cancelled);

            // Distinct phase Rift is preserved at head
            Assert.True(queue.HasPending);
            Assert.Same(rift, queue.PeekNextPhase());
            Assert.Equal(1, queue.RemainingPulsesFor(rift));
            Assert.Equal(0, queue.RemainingPulsesFor(finalTide));
            Assert.Null(queue.Ready(1.49f));
            Assert.Same(rift, queue.Ready(1.5f));

            // Advance Rift -> trailing FinalTide (3 pulses) is still intact behind it
            queue.Advance(1.5f, "ally2");
            Assert.Equal(0, queue.FinishPulse(rift, 4f, interrupted: false));
            Assert.True(queue.HasPending);
            Assert.Same(finalTide, queue.PeekNextPhase());
            Assert.Equal(3, queue.RemainingPulsesFor(finalTide));

            // Clear empties everything
            queue.Clear();
            Assert.False(queue.HasPending);
            Assert.Null(queue.PeekNextPhase());
            Assert.Equal(0, queue.RemainingPulsesFor(finalTide));
            Assert.Equal(0, queue.RemainingPulsesFor(rift));
        }

        [Fact]
        public void BossTelegraphQueue_And_BossFlavorPolicy_EndToEndMischiefAndFinalTideInterruptFlow()
        {
            // End-to-end Quasit Mischief 2-wave interrupt on wave 1/2
            var mischief = BossCatalog.Encounters[BossId.PatheticQuasit].Phases[0];
            int mischiefTotal = BossTelegraphQueue.PulseCount(mischief.EffectKind);
            Assert.Equal(2, mischiefTotal);

            var qQuasit = new BossTelegraphQueue();
            qQuasit.Enqueue(mischief, 0f);
            int waveIdx = qQuasit.PulseIndex;
            var label = BossFlavorPolicy.BuildWaveTelegraphLabel(mischief.EffectKind, waveIdx, mischiefTotal);
            Assert.Equal("第 1/2 波", label.BadgeCn);
            Assert.Equal("Wave 1/2", label.BadgeEn);

            qQuasit.Advance(0f, "tank");
            int cancelledQuasit = qQuasit.FinishPulse(mischief, 1f, interrupted: true);
            Assert.Equal(1, cancelledQuasit);

            var quasitFb = BossFlavorPolicy.BuildWaveInterruptFeedback(
                BossId.PatheticQuasit, "可悲夸塞魔", label.WaveNumber, label.TotalWaves, cancelledQuasit);
            Assert.True(quasitFb.AppliesQuasitSelfBacklash);
            Assert.True(quasitFb.IsMultiWaveClutch);
            Assert.Equal(1, quasitFb.CancelledFollowUpWaves);
            Assert.Equal(2, quasitFb.CancelledTotalWaves);

            // End-to-end Areelu FinalTide 3-wave interrupt on wave 2/3
            var finalTide = BossCatalog.Encounters[BossId.Areelu].Phases[1];
            int tideTotal = BossTelegraphQueue.PulseCount(finalTide.EffectKind);
            Assert.Equal(3, tideTotal);

            var qAreelu = new BossTelegraphQueue();
            qAreelu.Enqueue(finalTide, 0f);
            qAreelu.Advance(0f, "ally1");
            Assert.Equal(0, qAreelu.FinishPulse(finalTide, 2.5f, interrupted: false));
            Assert.Same(finalTide, qAreelu.Ready(8f));
            int wave2Idx = qAreelu.PulseIndex;
            var wave2Label = BossFlavorPolicy.BuildWaveTelegraphLabel(finalTide.EffectKind, wave2Idx, tideTotal);
            Assert.Equal(2, wave2Label.WaveNumber);
            Assert.Equal("第 2/3 波", wave2Label.BadgeCn);
            Assert.Equal("Wave 2/3", wave2Label.BadgeEn);

            qAreelu.Advance(8f, "ally2");
            int cancelledTide = qAreelu.FinishPulse(finalTide, 9f, interrupted: true);
            Assert.Equal(1, cancelledTide);

            var areeluFb = BossFlavorPolicy.BuildWaveInterruptFeedback(
                BossId.Areelu, "Areelu", wave2Label.WaveNumber, wave2Label.TotalWaves, cancelledTide);
            Assert.False(areeluFb.AppliesQuasitSelfBacklash);
            Assert.True(areeluFb.IsMultiWaveClutch);
            Assert.Equal(2, areeluFb.InterruptedWaveNumber);
            Assert.Equal(1, areeluFb.CancelledFollowUpWaves);
            Assert.Equal(2, areeluFb.CancelledTotalWaves);
        }
    }
}
