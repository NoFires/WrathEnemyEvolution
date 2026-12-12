using WrathEnemyEvolution.Core;
using Xunit;

namespace WrathEnemyEvolution.Tests
{
    public sealed class ElitePromotionPolicyTests
    {
        [Fact]
        public void Reinforcements_FillMissingRoleWithoutReplacingSpentSlots()
        {
            var request = new EncounterPromotionRequest { LevelBaseline = 18, ActivePartyCount = 6 };
            var units = new EliteCandidate[8];
            for (int i = 0; i < units.Length; i++)
                units[i] = new EliteCandidate
                {
                    UnitId = "u" + i, EffectiveCr = 22 - i,
                    Archetype = i == 3 ? RoleArchetype.ArcaneController : RoleArchetype.MeleeVanguard
                };
            request.Candidates = units;
            request.PriorPromotions.Add("u0", RoleArchetype.MeleeVanguard);
            Assert.Equal(new[] { "u3" }, ElitePromotionPolicy.Evaluate(request).PromotedUnitIds);
            request.PriorPromotions.Add("u3", RoleArchetype.ArcaneController);
            units[0].UnitId = "reinforcement";
            Assert.Empty(ElitePromotionPolicy.Evaluate(request).PromotedUnitIds);
        }

        [Fact]
        public void ASecondMediumWave_CannotConsumeAnotherDynamicRoll()
        {
            var request = new EncounterPromotionRequest { LevelBaseline = 12, ActivePartyCount = 6 };
            var units = new EliteCandidate[6];
            for (int i = 0; i < units.Length; i++)
                units[i] = new EliteCandidate { UnitId = "u" + i, EffectiveCr = 13 };
            request.Candidates = units;
            request.PriorPromotions.Add("u0", RoleArchetype.MeleeVanguard);
            request.MediumRollPassed = true;
            var result = ElitePromotionPolicy.Evaluate(request);
            Assert.False(result.ConsumedDynamicRoll);
            Assert.Single(result.PromotedUnitIds);
            request.PriorPromotions.Clear();
            request.MediumRollPassed = false;
            request.EncountersSinceLastPromotion = 5;
            Assert.Empty(ElitePromotionPolicy.Evaluate(request).PromotedUnitIds);
        }

        [Fact]
        public void RoleQuota_DoesNotPairLevelOneCasterWithEndgameVanguard()
        {
            var candidates = new EliteCandidate[8];
            for (int i = 0; i < candidates.Length; i++)
                candidates[i] = new EliteCandidate { UnitId = "u" + i, EffectiveCr = 22 - i };
            candidates[7].Archetype = RoleArchetype.DivineSupport;
            candidates[7].EffectiveCr = 1;
            var result = ElitePromotionPolicy.Evaluate(new EncounterPromotionRequest
            {
                Candidates = candidates, LevelBaseline = 19
            });
            Assert.Equal(new[] { "u0", "u1" }, result.PromotedUnitIds);
        }

        [Fact]
        public void NamedSniper_PrefersFrontlineAndCasterOverAnotherSniper()
        {
            var candidates = new EliteCandidate[12];
            for (int i = 0; i < candidates.Length; i++)
                candidates[i] = new EliteCandidate
                {
                    UnitId = "u" + i, EffectiveCr = 21, Archetype = RoleArchetype.RangedSniper, IsNamedMiniBoss = i == 0
                };
            candidates[8].Archetype = RoleArchetype.DivineSupport;
            candidates[9].Archetype = RoleArchetype.MeleeVanguard;
            var result = ElitePromotionPolicy.Evaluate(new EncounterPromotionRequest { Candidates = candidates });
            Assert.Contains("u8", result.PromotedUnitIds);
            Assert.Contains("u9", result.PromotedUnitIds);
        }

        [Fact]
        public void FirstAct_OnlyOneNamedEnemyEvenInLargeEncounters()
        {
            var units = new EliteCandidate[12];
            for (int i = 0; i < units.Length; i++)
                units[i] = new EliteCandidate { UnitId = "u" + i, EffectiveCr = 6 };
            var request = new EncounterPromotionRequest { Candidates = units, Chapter = 1 };
            Assert.Empty(ElitePromotionPolicy.Evaluate(request).PromotedUnitIds);
            units[2].IsNamedMiniBoss = true;
            Assert.Equal(new[] { "u2" }, ElitePromotionPolicy.Evaluate(request).PromotedUnitIds);
        }

        [Fact]
        public void Evaluate_LargeEncounterHasIndependentCapAndExcludesBoss()
        {
            var candidates = new EliteCandidate[13];
            for (int i = 0; i < candidates.Length; i++)
                candidates[i] = new EliteCandidate { UnitId = "u" + i, EffectiveCr = 20, IsBoss = i == 0 };
            var request = new EncounterPromotionRequest { Candidates = candidates, ActivePartyCount = 3 };
            var small = ElitePromotionPolicy.Evaluate(request);
            Assert.Single(small.PromotedUnitIds);
            Assert.DoesNotContain("u0", small.PromotedUnitIds);
            request.ActivePartyCount = 6;
            var normal = ElitePromotionPolicy.Evaluate(request);
            Assert.Equal(3, normal.PromotedUnitIds.Count);
            Assert.DoesNotContain("u0", normal.PromotedUnitIds);
        }

        [Fact]
        public void Evaluate_NamedFrontlinerAlreadyFillsFrontlineQuota()
        {
            var candidates = new EliteCandidate[8];
            for (int i = 0; i < candidates.Length; i++)
                candidates[i] = new EliteCandidate
                {
                    UnitId = "u" + i,
                    EffectiveCr = 18 - i,
                    IsNamedMiniBoss = i == 0,
                    Archetype = i == 3 ? RoleArchetype.DivineSupport : RoleArchetype.MeleeVanguard
                };

            var res = ElitePromotionPolicy.Evaluate(new EncounterPromotionRequest
            {
                Candidates = candidates, LevelBaseline = 16f, ActivePartyCount = 6
            });
            Assert.Equal(new[] { "u0", "u3" }, res.PromotedUnitIds);
        }

        [Fact]
        public void Evaluate_SingleSlotSelectsStrongestRoleAndIgnoresDuplicates()
        {
            var priest = new EliteCandidate { UnitId = "priest", EffectiveCr = 12, Archetype = RoleArchetype.DivineSupport };
            var captain = new EliteCandidate { UnitId = "fighter", EffectiveCr = 8, Archetype = RoleArchetype.MeleeVanguard };
            var res = ElitePromotionPolicy.Evaluate(new EncounterPromotionRequest
            {
                Candidates = new[] { priest, captain, priest, captain },
                LevelBaseline = 12f, EncountersSinceLastPromotion = 2
            });
            Assert.Empty(res.PromotedUnitIds);

            res = ElitePromotionPolicy.Evaluate(new EncounterPromotionRequest
            {
                Candidates = new[] { priest, captain,
                    new EliteCandidate { UnitId = "scout", EffectiveCr = 9 },
                    new EliteCandidate { UnitId = "ranger", EffectiveCr = 8 } },
                LevelBaseline = 12f, EncountersSinceLastPromotion = 2
            });
            Assert.Equal(new[] { "priest" }, res.PromotedUnitIds);
        }

        [Fact]
        public void Evaluate_ObsoleteEncounterDeltaCr_SkipsAll()
        {
            var req = new EncounterPromotionRequest
            {
                GroupId = "grp_low",
                LevelBaseline = 15f,
                Candidates = new[]
                {
                    new EliteCandidate { UnitId = "u1", EffectiveCr = 12, Archetype = RoleArchetype.MeleeVanguard },
                    new EliteCandidate { UnitId = "u2", EffectiveCr = 11, Archetype = RoleArchetype.ArcaneController },
                    new EliteCandidate { UnitId = "u3", EffectiveCr = 10, Archetype = RoleArchetype.MeleeVanguard },
                    new EliteCandidate { UnitId = "u4", EffectiveCr = 10, Archetype = RoleArchetype.DivineSupport }
                }
            };

            var res = ElitePromotionPolicy.Evaluate(req);

            Assert.Equal(PromotionSkipReason.ObsoleteEncounter, res.SkippedReason);
            Assert.Empty(res.PromotedUnitIds);
        }

        [Fact]
        public void Evaluate_MediumEncounter_RespectsCooldownAndChance()
        {
            var candidates = new[]
            {
                new EliteCandidate { UnitId = "m1", EffectiveCr = 12, Archetype = RoleArchetype.MeleeVanguard },
                new EliteCandidate { UnitId = "m2", EffectiveCr = 12, Archetype = RoleArchetype.ArcaneController },
                new EliteCandidate { UnitId = "m3", EffectiveCr = 11, Archetype = RoleArchetype.MeleeVanguard },
                new EliteCandidate { UnitId = "m4", EffectiveCr = 11, Archetype = RoleArchetype.DivineSupport }
            };

            // On cooldown -> skipped
            var cdSkip = ElitePromotionPolicy.Evaluate(new EncounterPromotionRequest
            {
                GroupId = "g1",
                Candidates = candidates,
                LevelBaseline = 12f,
                DynamicPromotionChancePercent = 40,
                EncountersSinceLastPromotion = 0,
                PromotionCooldownEncounters = 1,
                DeterministicRoll0To99 = 10
            });
            Assert.Equal(PromotionSkipReason.CooldownOrChanceSkipped, cdSkip.SkippedReason);

            // Roll >= 40 -> skipped
            var rollSkip = ElitePromotionPolicy.Evaluate(new EncounterPromotionRequest
            {
                GroupId = "g1",
                Candidates = candidates,
                LevelBaseline = 12f,
                DynamicPromotionChancePercent = 40,
                EncountersSinceLastPromotion = 1,
                PromotionCooldownEncounters = 1,
                DeterministicRoll0To99 = 45
            });
            Assert.Equal(PromotionSkipReason.CooldownOrChanceSkipped, rollSkip.SkippedReason);

            // Roll < 40 & off cooldown -> promoted!
            var promoted = ElitePromotionPolicy.Evaluate(new EncounterPromotionRequest
            {
                GroupId = "g1",
                Candidates = candidates,
                LevelBaseline = 12f,
                DynamicPromotionChancePercent = 40,
                EncountersSinceLastPromotion = 1,
                PromotionCooldownEncounters = 1,
                DeterministicRoll0To99 = 15
            });
            Assert.Equal(PromotionSkipReason.None, promoted.SkippedReason);
            Assert.True(promoted.ConsumedDynamicRoll);
            Assert.Single(promoted.PromotedUnitIds);
        }

        [Fact]
        public void Evaluate_LargeEncounter_PrioritizesRoleDiversityOverMeatshieldCRSpam()
        {
            var candidates = new[]
            {
                new EliteCandidate { UnitId = "beast1", EffectiveCr = 22, Archetype = RoleArchetype.MeleeVanguard },
                new EliteCandidate { UnitId = "beast2", EffectiveCr = 21, Archetype = RoleArchetype.MeleeVanguard },
                new EliteCandidate { UnitId = "beast3", EffectiveCr = 20, Archetype = RoleArchetype.MeleeVanguard },
                new EliteCandidate { UnitId = "priest", EffectiveCr = 18, Archetype = RoleArchetype.DivineSupport },
                new EliteCandidate { UnitId = "grunt1", EffectiveCr = 17, Archetype = RoleArchetype.MeleeVanguard },
                new EliteCandidate { UnitId = "grunt2", EffectiveCr = 17, Archetype = RoleArchetype.MeleeVanguard },
                new EliteCandidate { UnitId = "grunt3", EffectiveCr = 17, Archetype = RoleArchetype.MeleeVanguard },
                new EliteCandidate { UnitId = "grunt4", EffectiveCr = 17, Archetype = RoleArchetype.MeleeVanguard }
            };

            var res = ElitePromotionPolicy.Evaluate(new EncounterPromotionRequest
            {
                GroupId = "large_pack",
                Candidates = candidates,
                LevelBaseline = 18f,
                ActivePartyCount = 6
            });

            Assert.Equal(2, res.PromotedUnitIds.Count);
            Assert.Contains("beast1", res.PromotedUnitIds);
            Assert.Contains("priest", res.PromotedUnitIds);
        }
    }
}
