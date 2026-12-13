using System;
using System.Collections.Generic;
using System.Linq;
using WrathEnemyEvolution.Core;
using Xunit;

namespace WrathEnemyEvolution.Tests
{
    public sealed class SquadFormationPolicyTests
    {
        [Fact]
        public void PolicyConstants_AndEnumValues_MatchRedlineAAndSpecification()
        {
            Assert.Equal(1, SquadFormationPolicy.FormationSynergyAttackBonus);
            Assert.Equal(1, SquadFormationPolicy.FormationSynergyNaturalArmorBonus);

            Assert.Equal(0, (int)SquadFormationId.None);
            Assert.Equal(1, (int)SquadFormationId.SpellbreakerPhalanx);
            Assert.Equal(2, (int)SquadFormationId.ArcaneCabal);
            Assert.Equal(3, (int)SquadFormationId.DecapitationHunt);
            Assert.Equal(4, (int)SquadFormationId.WarbandRampage);

            Assert.Equal(0, (int)EliteRoleVisualId.Bulwark);
            Assert.Equal(1, (int)EliteRoleVisualId.Arcane);
            Assert.Equal(2, (int)EliteRoleVisualId.Divine);
            Assert.Equal(3, (int)EliteRoleVisualId.Assassin);
            Assert.Equal(4, (int)EliteRoleVisualId.Sniper);
            Assert.Equal(5, (int)EliteRoleVisualId.Commander);
        }

        [Theory]
        [InlineData(RoleArchetype.MeleeVanguard, EliteRoleVisualId.Bulwark)]
        [InlineData(RoleArchetype.ArcaneController, EliteRoleVisualId.Arcane)]
        [InlineData(RoleArchetype.DivineSupport, EliteRoleVisualId.Divine)]
        [InlineData(RoleArchetype.SkirmisherAssassin, EliteRoleVisualId.Assassin)]
        [InlineData(RoleArchetype.RangedSniper, EliteRoleVisualId.Sniper)]
        [InlineData(RoleArchetype.CommanderBoss, EliteRoleVisualId.Commander)]
        [InlineData((RoleArchetype)(-1), EliteRoleVisualId.Bulwark)]
        [InlineData((RoleArchetype)99, EliteRoleVisualId.Bulwark)]
        [InlineData((RoleArchetype)int.MaxValue, EliteRoleVisualId.Bulwark)]
        public void ResolveRoleVisual_MapsAllSixRolesAndFallbacksToBulwark(
            RoleArchetype role,
            EliteRoleVisualId expected)
        {
            Assert.Equal(expected, SquadFormationPolicy.ResolveRoleVisual(role));
        }

        [Fact]
        public void FormationDetection_SpellbreakerPhalanx_NamesHintsAndDifferentMemberConstraint()
        {
            var members = new[]
            {
                new SquadFormationMember("u-shield", "Iron Vanguard", RoleArchetype.MeleeVanguard,
                    RaceTraitId.FanaticSacrifice, UniversalAffixId.AbyssalPainLink, effectiveCr: 15),
                new SquadFormationMember("u-anti", "Vrock Spellbreaker", RoleArchetype.ArcaneController,
                    RaceTraitId.RunicResonance, UniversalAffixId.SpellbreakerFocus, effectiveCr: 14)
            };

            var match = SquadFormationPolicy.Evaluate(members);
            Assert.NotNull(match);
            Assert.Equal(SquadFormationId.SpellbreakerPhalanx, match.Formation);
            Assert.Equal("铁桶破魔阵", match.CnName);
            Assert.Equal("Spellbreaker Phalanx", match.EnName);
            Assert.Equal("u-anti", match.AnchorUnitId);
            Assert.Equal("Vrock Spellbreaker", match.AnchorDisplayName);
            Assert.Contains("Vrock Spellbreaker", match.CnCounterplayHint);
            Assert.Contains("Vrock Spellbreaker", match.EnCounterplayHint);
            Assert.Equal(2, match.MemberUnitIds.Count);
            Assert.Contains("u-shield", match.MemberUnitIds);
            Assert.Contains("u-anti", match.MemberUnitIds);

            // Adversarial check: single member satisfying BOTH anti-magic AND frontline protection
            // paired with a non-protection member must NOT self-match SpellbreakerPhalanx!
            var selfOnly = new[]
            {
                new SquadFormationMember("u-both", "Dual Role", RoleArchetype.MeleeVanguard,
                    RaceTraitId.GraveChill, UniversalAffixId.SpellbreakerFocus, effectiveCr: 16),
                new SquadFormationMember("u-plain", "Lone Caster", RoleArchetype.ArcaneController,
                    RaceTraitId.GraveChill, UniversalAffixId.BloodRage, effectiveCr: 16)
            };
            Assert.Null(SquadFormationPolicy.Evaluate(selfOnly));
        }

        [Theory]
        [InlineData(UniversalAffixId.SpellbreakerFocus, RoleArchetype.ArcaneController, UniversalAffixId.AbyssalPainLink)]
        [InlineData(UniversalAffixId.SpellbreakerFocus, RoleArchetype.ArcaneController, UniversalAffixId.FortifiedBarrier)]
        [InlineData(UniversalAffixId.SpellbreakerFocus, RoleArchetype.ArcaneController, UniversalAffixId.AdaptiveCarapace)]
        [InlineData(UniversalAffixId.SpellbreakerFocus, RoleArchetype.MeleeVanguard, UniversalAffixId.BloodRage)]
        [InlineData(UniversalAffixId.SpellbreakerFocus, RoleArchetype.CommanderBoss, UniversalAffixId.WarCry)]
        [InlineData(UniversalAffixId.SpellCounter, RoleArchetype.ArcaneController, UniversalAffixId.AbyssalPainLink)]
        [InlineData(UniversalAffixId.SpellCounter, RoleArchetype.ArcaneController, UniversalAffixId.FortifiedBarrier)]
        [InlineData(UniversalAffixId.SpellCounter, RoleArchetype.ArcaneController, UniversalAffixId.AdaptiveCarapace)]
        [InlineData(UniversalAffixId.SpellCounter, RoleArchetype.MeleeVanguard, UniversalAffixId.BloodRage)]
        [InlineData(UniversalAffixId.SpellCounter, RoleArchetype.CommanderBoss, UniversalAffixId.WarCry)]
        public void SpellbreakerPhalanx_MatchesAllAntiMagicAndDistinctProtectionPairings(
            UniversalAffixId antiMagicAffix,
            RoleArchetype protectorRole,
            UniversalAffixId protectorAffix)
        {
            var members = new[]
            {
                new SquadFormationMember("m-anti", "AntiMage", RoleArchetype.RangedSniper,
                    RaceTraitId.GraveChill, antiMagicAffix, effectiveCr: 12),
                new SquadFormationMember("m-prot", "Protector", protectorRole,
                    RaceTraitId.GraveChill, protectorAffix, effectiveCr: 12)
            };

            var match = SquadFormationPolicy.Evaluate(members);
            Assert.NotNull(match);
            Assert.Equal(SquadFormationId.SpellbreakerPhalanx, match.Formation);
        }

        [Fact]
        public void FormationDetection_ArcaneCabal_BothBranchesAndDistinctKitGuard()
        {
            // Branch 1: >= 2 casters/supports even without arcane kits
            var twoCasters = new[]
            {
                new SquadFormationMember("c1", "Cultist Cleric", RoleArchetype.DivineSupport,
                    RaceTraitId.GraveChill, UniversalAffixId.BloodRage, effectiveCr: 14),
                new SquadFormationMember("c2", "Nabasu Arcanist", RoleArchetype.ArcaneController,
                    RaceTraitId.GraveChill, UniversalAffixId.DeathEmbers, effectiveCr: 12)
            };
            var match1 = SquadFormationPolicy.Evaluate(twoCasters);
            Assert.NotNull(match1);
            Assert.Equal(SquadFormationId.ArcaneCabal, match1.Formation);
            Assert.Equal("双核法术阵", match1.CnName);
            Assert.Equal("Arcane Cabal", match1.EnName);
            Assert.Equal("c2", match1.AnchorUnitId); // ArcaneController (2) > DivineSupport (1) despite lower CR
            Assert.Contains("Nabasu Arcanist", match1.CnCounterplayHint);
            Assert.Contains("Nabasu Arcanist", match1.EnCounterplayHint);

            // Branch 2: 1 caster + 2 distinct members with arcane/runic/circuit kits
            var hybridCabal = new[]
            {
                new SquadFormationMember("h1", "Runic Mage", RoleArchetype.ArcaneController,
                    RaceTraitId.RunicResonance, UniversalAffixId.BloodRage, effectiveCr: 11),
                new SquadFormationMember("h2", "Storm Construct", RoleArchetype.MeleeVanguard,
                    RaceTraitId.OverloadCircuit, UniversalAffixId.DeathEmbers, effectiveCr: 13)
            };
            var match2 = SquadFormationPolicy.Evaluate(hybridCabal);
            Assert.NotNull(match2);
            Assert.Equal(SquadFormationId.ArcaneCabal, match2.Formation);
            Assert.Equal("h1", match2.AnchorUnitId);

            // Negative trap: 1 caster carrying TWO arcane kits on itself + 1 non-arcane vanguard -> must NOT match ArcaneCabal
            var singleKitHolder = new[]
            {
                new SquadFormationMember("s1", "Solo Runic", RoleArchetype.ArcaneController,
                    RaceTraitId.RunicResonance, UniversalAffixId.AdaptiveCarapace, effectiveCr: 12),
                new SquadFormationMember("s2", "Plain Guard", RoleArchetype.MeleeVanguard,
                    RaceTraitId.GraveChill, UniversalAffixId.BloodRage, effectiveCr: 12)
            };
            Assert.Null(SquadFormationPolicy.Evaluate(singleKitHolder));
        }

        [Fact]
        public void FormationDetection_DecapitationHunt_AssassinAndSniperWithExactNamesAndHints()
        {
            var members = new[]
            {
                new SquadFormationMember("sniper-1", "Shadow Marksman", RoleArchetype.RangedSniper,
                    RaceTraitId.GraveChill, UniversalAffixId.DeathEmbers, effectiveCr: 18),
                new SquadFormationMember("assassin-1", "Babau Stalker", RoleArchetype.SkirmisherAssassin,
                    RaceTraitId.AbyssalBloodlust, UniversalAffixId.BloodRage, effectiveCr: 10)
            };

            var match = SquadFormationPolicy.Evaluate(members);
            Assert.NotNull(match);
            Assert.Equal(SquadFormationId.DecapitationHunt, match.Formation);
            Assert.Equal("斩首围猎阵", match.CnName);
            Assert.Equal("Decapitation Hunt", match.EnName);
            Assert.Equal("assassin-1", match.AnchorUnitId); // SkirmisherAssassin (4) > RangedSniper (3)
            Assert.Contains("Babau Stalker", match.CnCounterplayHint);
            Assert.Contains("Babau Stalker", match.EnCounterplayHint);

            // Sniper paired with non-matching vanguard -> still DecapitationHunt with Sniper as anchor
            var sniperPair = new[]
            {
                new SquadFormationMember("v1", "Shield Guard", RoleArchetype.MeleeVanguard,
                    RaceTraitId.AbyssalBloodlust, UniversalAffixId.FortifiedBarrier, effectiveCr: 20),
                new SquadFormationMember("sn1", "Viper Archer", RoleArchetype.RangedSniper,
                    RaceTraitId.GraveChill, UniversalAffixId.BloodRage, effectiveCr: 8)
            };
            var sniperMatch = SquadFormationPolicy.Evaluate(sniperPair);
            Assert.NotNull(sniperMatch);
            Assert.Equal(SquadFormationId.DecapitationHunt, sniperMatch.Formation);
            Assert.Equal("sn1", sniperMatch.AnchorUnitId);
        }

        [Fact]
        public void FormationDetection_WarbandRampage_Ch1DualEliteAndNonVanguardPressurePair()
        {
            // Ch1 classic dual elite: FortifiedBarrier + BloodRage
            var ch1Dual = new[]
            {
                new SquadFormationMember("ch1-a", "Shield Cultist", RoleArchetype.MeleeVanguard,
                    RaceTraitId.GraveChill, UniversalAffixId.FortifiedBarrier, effectiveCr: 5),
                new SquadFormationMember("ch1-b", "Frenzied Cultist", RoleArchetype.MeleeVanguard,
                    RaceTraitId.GraveChill, UniversalAffixId.BloodRage, effectiveCr: 5)
            };

            var match = SquadFormationPolicy.Evaluate(ch1Dual);
            Assert.NotNull(match);
            Assert.Equal(SquadFormationId.WarbandRampage, match.Formation);
            Assert.Equal("狂战压迫阵", match.CnName);
            Assert.Equal("Warband Rampage", match.EnName);
            Assert.Equal("ch1-b", match.AnchorUnitId); // BloodRage (1) > other (0)
            Assert.Contains("Frenzied Cultist", match.CnCounterplayHint);
            Assert.Contains("Frenzied Cultist", match.EnCounterplayHint);

            // Second branch of WarbandRampage: only 1 vanguard, but 2 distinct members carry {BloodRage, FortifiedBarrier}
            var mixedPressure = new[]
            {
                new SquadFormationMember("p1", "Battle Cleric", RoleArchetype.DivineSupport,
                    RaceTraitId.GraveChill, UniversalAffixId.BloodRage, effectiveCr: 9),
                new SquadFormationMember("p2", "Iron Guard", RoleArchetype.MeleeVanguard,
                    RaceTraitId.GraveChill, UniversalAffixId.FortifiedBarrier, effectiveCr: 9)
            };
            var match2 = SquadFormationPolicy.Evaluate(mixedPressure);
            Assert.NotNull(match2);
            Assert.Equal(SquadFormationId.WarbandRampage, match2.Formation);
            Assert.Equal("p1", match2.AnchorUnitId);
        }

        [Fact]
        public void BlankAnchorDisplayName_FallsBackToAnchorUnitIdInNameAndHints()
        {
            foreach (var blankName in new[] { null, "", "   " })
            {
                var members = new[]
                {
                    new SquadFormationMember("anchor_raw_id", blankName, RoleArchetype.SkirmisherAssassin,
                        RaceTraitId.AbyssalBloodlust, UniversalAffixId.BloodRage, effectiveCr: 12),
                    new SquadFormationMember("partner_1", "Partner", RoleArchetype.MeleeVanguard,
                        RaceTraitId.GraveChill, UniversalAffixId.FortifiedBarrier, effectiveCr: 12)
                };

                var match = SquadFormationPolicy.Evaluate(members);
                Assert.NotNull(match);
                Assert.Equal("anchor_raw_id", match.AnchorUnitId);
                Assert.Equal("anchor_raw_id", match.AnchorDisplayName);
                Assert.Contains("anchor_raw_id", match.CnCounterplayHint);
                Assert.Contains("anchor_raw_id", match.EnCounterplayHint);
            }
        }

        [Fact]
        public void PriorityPrecedence_StrictlyEnforcesPhalanxOverCabalOverHuntOverRampage()
        {
            // Squad satisfies ALL 4 formations simultaneously -> must select SpellbreakerPhalanx
            var allFour = new[]
            {
                new SquadFormationMember("u1", "Breaker", RoleArchetype.ArcaneController,
                    RaceTraitId.RunicResonance, UniversalAffixId.SpellbreakerFocus, effectiveCr: 15),
                new SquadFormationMember("u2", "Linker", RoleArchetype.DivineSupport,
                    RaceTraitId.FanaticSacrifice, UniversalAffixId.AbyssalPainLink, effectiveCr: 15),
                new SquadFormationMember("u3", "Assassin", RoleArchetype.SkirmisherAssassin,
                    RaceTraitId.AbyssalBloodlust, UniversalAffixId.WarCry, effectiveCr: 15),
                new SquadFormationMember("u4", "Brute", RoleArchetype.MeleeVanguard,
                    RaceTraitId.ApexTrample, UniversalAffixId.BloodRage, effectiveCr: 15)
            };
            Assert.Equal(SquadFormationId.SpellbreakerPhalanx, SquadFormationPolicy.Evaluate(allFour).Formation);

            // Satisfies Cabal + Hunt + Rampage (no anti-magic -> no Phalanx) -> must select ArcaneCabal
            var cabalHuntRampage = new[]
            {
                new SquadFormationMember("u1", "Mage", RoleArchetype.ArcaneController,
                    RaceTraitId.RunicResonance, UniversalAffixId.BloodRage, effectiveCr: 15),
                new SquadFormationMember("u2", "Cleric", RoleArchetype.DivineSupport,
                    RaceTraitId.GraveChill, UniversalAffixId.FortifiedBarrier, effectiveCr: 15),
                new SquadFormationMember("u3", "Assassin", RoleArchetype.SkirmisherAssassin,
                    RaceTraitId.AbyssalBloodlust, UniversalAffixId.WarCry, effectiveCr: 15),
                new SquadFormationMember("u4", "Brute", RoleArchetype.MeleeVanguard,
                    RaceTraitId.ApexTrample, UniversalAffixId.DeathEmbers, effectiveCr: 15)
            };
            Assert.Equal(SquadFormationId.ArcaneCabal, SquadFormationPolicy.Evaluate(cabalHuntRampage).Formation);

            // Satisfies Hunt + Rampage (no anti-magic, no casters) -> must select DecapitationHunt
            var huntRampage = new[]
            {
                new SquadFormationMember("u1", "Assassin", RoleArchetype.SkirmisherAssassin,
                    RaceTraitId.AbyssalBloodlust, UniversalAffixId.WarCry, effectiveCr: 15),
                new SquadFormationMember("u2", "Commander", RoleArchetype.CommanderBoss,
                    RaceTraitId.ApexTrample, UniversalAffixId.BloodRage, effectiveCr: 20),
                new SquadFormationMember("u3", "Vanguard", RoleArchetype.MeleeVanguard,
                    RaceTraitId.FanaticSacrifice, UniversalAffixId.FortifiedBarrier, effectiveCr: 18)
            };
            Assert.Equal(SquadFormationId.DecapitationHunt, SquadFormationPolicy.Evaluate(huntRampage).Formation);
        }

        [Fact]
        public void AnchorPriorityAndTieBreaking_RankDesc_ThenCrDesc_ThenUnitIdOrdinalAsc_OrderIndependent()
        {
            // 1) SpellbreakerPhalanx rank ladder: SpellbreakerFocus (4) > AbyssalPainLink (3) > SpellCounter (2) > Commander/Vanguard (1)
            AssertAnchorOrderIndependent(
                expectedAnchor: "r4",
                new SquadFormationMember("r1", "Cmd", RoleArchetype.CommanderBoss, RaceTraitId.GraveChill, UniversalAffixId.WarCry, 30),
                new SquadFormationMember("r2", "Cnt", RoleArchetype.ArcaneController, RaceTraitId.GraveChill, UniversalAffixId.SpellCounter, 25),
                new SquadFormationMember("r3", "Lnk", RoleArchetype.MeleeVanguard, RaceTraitId.GraveChill, UniversalAffixId.AbyssalPainLink, 20),
                new SquadFormationMember("r4", "Brk", RoleArchetype.RangedSniper, RaceTraitId.GraveChill, UniversalAffixId.SpellbreakerFocus, 5));

            AssertAnchorOrderIndependent(
                expectedAnchor: "r3",
                new SquadFormationMember("r2", "Cnt", RoleArchetype.ArcaneController, RaceTraitId.GraveChill, UniversalAffixId.SpellCounter, 25),
                new SquadFormationMember("r3", "Lnk", RoleArchetype.MeleeVanguard, RaceTraitId.GraveChill, UniversalAffixId.AbyssalPainLink, 10));

            AssertAnchorOrderIndependent(
                expectedAnchor: "r2",
                new SquadFormationMember("r1", "Vng", RoleArchetype.MeleeVanguard, RaceTraitId.GraveChill, UniversalAffixId.FortifiedBarrier, 25),
                new SquadFormationMember("r2", "Cnt", RoleArchetype.RangedSniper, RaceTraitId.GraveChill, UniversalAffixId.SpellCounter, 8));

            // 2) ArcaneCabal rank ladder: SpellCounter (4) > SpellbreakerFocus (3) > ArcaneController (2) > DivineSupport (1)
            // Note: no protection roles/affixes so Phalanx does not trigger
            AssertAnchorOrderIndependent(
                expectedAnchor: "c4",
                new SquadFormationMember("c3", "Brk", RoleArchetype.DivineSupport, RaceTraitId.GraveChill, UniversalAffixId.SpellbreakerFocus, 25),
                new SquadFormationMember("c4", "Cnt", RoleArchetype.DivineSupport, RaceTraitId.GraveChill, UniversalAffixId.SpellCounter, 5));

            AssertAnchorOrderIndependent(
                expectedAnchor: "c3",
                new SquadFormationMember("c2", "Arc", RoleArchetype.ArcaneController, RaceTraitId.GraveChill, UniversalAffixId.BloodRage, 25),
                new SquadFormationMember("c3", "Brk", RoleArchetype.DivineSupport, RaceTraitId.GraveChill, UniversalAffixId.SpellbreakerFocus, 5));

            // 3) WarbandRampage rank ladder: WarCry (4) > CommanderBoss (3) > ApexTrample (2) > BloodRage (1) > other (0)
            AssertAnchorOrderIndependent(
                expectedAnchor: "w4",
                new SquadFormationMember("w3", "Cmd", RoleArchetype.CommanderBoss, RaceTraitId.ApexTrample, UniversalAffixId.BloodRage, 30),
                new SquadFormationMember("w4", "Cry", RoleArchetype.MeleeVanguard, RaceTraitId.GraveChill, UniversalAffixId.WarCry, 5));

            AssertAnchorOrderIndependent(
                expectedAnchor: "w3",
                new SquadFormationMember("w2", "Trp", RoleArchetype.MeleeVanguard, RaceTraitId.ApexTrample, UniversalAffixId.BloodRage, 30),
                new SquadFormationMember("w3", "Cmd", RoleArchetype.CommanderBoss, RaceTraitId.GraveChill, UniversalAffixId.FortifiedBarrier, 5));

            AssertAnchorOrderIndependent(
                expectedAnchor: "w2",
                new SquadFormationMember("w1", "Rag", RoleArchetype.MeleeVanguard, RaceTraitId.GraveChill, UniversalAffixId.BloodRage, 30),
                new SquadFormationMember("w2", "Trp", RoleArchetype.MeleeVanguard, RaceTraitId.ApexTrample, UniversalAffixId.FortifiedBarrier, 5));

            // 4) Equal rank -> higher EffectiveCr wins regardless of input order
            AssertAnchorOrderIndependent(
                expectedAnchor: "high-cr",
                new SquadFormationMember("a-low-cr", "Low", RoleArchetype.MeleeVanguard, RaceTraitId.GraveChill, UniversalAffixId.WarCry, 12),
                new SquadFormationMember("high-cr", "High", RoleArchetype.MeleeVanguard, RaceTraitId.GraveChill, UniversalAffixId.WarCry, 15));

            // 5) Equal rank & equal EffectiveCr -> StringComparer.Ordinal ascending ("B" (66) < "a" (97) in Ordinal!)
            AssertAnchorOrderIndependent(
                expectedAnchor: "B-unit",
                new SquadFormationMember("a-unit", "LowerAlpha", RoleArchetype.MeleeVanguard, RaceTraitId.GraveChill, UniversalAffixId.WarCry, 15),
                new SquadFormationMember("B-unit", "UpperBeta", RoleArchetype.MeleeVanguard, RaceTraitId.GraveChill, UniversalAffixId.WarCry, 15));

            // 6) Extreme EffectiveCr values must not suffer int subtraction overflow (int.MaxValue vs -1 / int.MinValue)
            AssertAnchorOrderIndependent(
                expectedAnchor: "cr-max",
                new SquadFormationMember("a-cr-min", "MinCr", RoleArchetype.MeleeVanguard, RaceTraitId.GraveChill, UniversalAffixId.WarCry, int.MinValue),
                new SquadFormationMember("cr-max", "MaxCr", RoleArchetype.MeleeVanguard, RaceTraitId.GraveChill, UniversalAffixId.WarCry, int.MaxValue));
        }

        [Theory]
        [InlineData(RaceTraitId.GraveChill, UniversalAffixId.WarCry)]
        [InlineData(RaceTraitId.GraveChill, UniversalAffixId.BloodRage)]
        [InlineData(RaceTraitId.GraveChill, UniversalAffixId.DeathEmbers)]
        [InlineData(RaceTraitId.ApexTrample, UniversalAffixId.AdaptiveCarapace)]
        [InlineData(RaceTraitId.AbyssalBloodlust, UniversalAffixId.AdaptiveCarapace)]
        [InlineData(RaceTraitId.FanaticSacrifice, UniversalAffixId.AdaptiveCarapace)]
        public void WarbandRampage_MatchesEveryPressureKit_AndRejectsSingleHolderWithoutSecondMeleeOrKit(
            RaceTraitId pressureTrait,
            UniversalAffixId pressureAffix)
        {
            // Branch A: >= 2 MeleeVanguard/CommanderBoss with 1 pressure kit
            var twoVanguards = new[]
            {
                new SquadFormationMember("v1", "Pressure", RoleArchetype.MeleeVanguard, pressureTrait, pressureAffix, 10),
                new SquadFormationMember("v2", "SupportGuard", RoleArchetype.MeleeVanguard, RaceTraitId.GraveChill, UniversalAffixId.AdaptiveCarapace, 10)
            };
            var match = SquadFormationPolicy.Evaluate(twoVanguards);
            Assert.NotNull(match);
            Assert.Equal(SquadFormationId.WarbandRampage, match.Formation);

            // Negative check: only 1 vanguard + 1 caster with NO arcane/pressure/barrier overlap
            // (when pressureAffix isn't AdaptiveCarapace which would give 2 arcane kits)
            if (pressureAffix != UniversalAffixId.AdaptiveCarapace)
            {
                var singlePressureOnly = new[]
                {
                    new SquadFormationMember("s1", "SoloPressure", RoleArchetype.MeleeVanguard, pressureTrait, pressureAffix, 10),
                    new SquadFormationMember("s2", "NeutralCaster", RoleArchetype.ArcaneController, RaceTraitId.GraveChill, UniversalAffixId.AdaptiveCarapace, 10)
                };
                Assert.Null(SquadFormationPolicy.Evaluate(singlePressureOnly));
            }
        }

        [Fact]
        public void CrossFormationEdgeCases_AntiMagicWithoutProtector_CaseSensitiveIds_FormatChars_AndCallerListImmutability()
        {
            // Two anti-magic elites WITHOUT any Phalanx protector -> falls through P1 to ArcaneCabal (P2)
            var twoAntiMagicWithCaster = new[]
            {
                new SquadFormationMember("am1", "SniperBreaker", RoleArchetype.RangedSniper,
                    RaceTraitId.GraveChill, UniversalAffixId.SpellbreakerFocus, 14),
                new SquadFormationMember("am2", "CasterCounter", RoleArchetype.ArcaneController,
                    RaceTraitId.GraveChill, UniversalAffixId.SpellCounter, 12)
            };
            var cabalMatch = SquadFormationPolicy.Evaluate(twoAntiMagicWithCaster);
            Assert.NotNull(cabalMatch);
            Assert.Equal(SquadFormationId.ArcaneCabal, cabalMatch.Formation);
            Assert.Equal("am2", cabalMatch.AnchorUnitId); // SpellCounter (4) > SpellbreakerFocus (3)

            // Two anti-magic elites with NO protector and NO caster -> falls through P1 & P2 to DecapitationHunt (P3)
            var twoAntiMagicNoCaster = new[]
            {
                new SquadFormationMember("hm1", "SniperBreaker", RoleArchetype.RangedSniper,
                    RaceTraitId.GraveChill, UniversalAffixId.SpellbreakerFocus, 18),
                new SquadFormationMember("hm2", "AssassinCounter", RoleArchetype.SkirmisherAssassin,
                    RaceTraitId.GraveChill, UniversalAffixId.SpellCounter, 10)
            };
            var huntMatch = SquadFormationPolicy.Evaluate(twoAntiMagicNoCaster);
            Assert.NotNull(huntMatch);
            Assert.Equal(SquadFormationId.DecapitationHunt, huntMatch.Formation);
            Assert.Equal("hm2", huntMatch.AnchorUnitId); // SkirmisherAssassin (4) > RangedSniper (3)

            // Ordinal case-sensitive deduplication: "unit-a" and "UNIT-A" are TWO distinct elites!
            var casePair = new[]
            {
                new SquadFormationMember("unit-a", "Lower", RoleArchetype.MeleeVanguard,
                    RaceTraitId.GraveChill, UniversalAffixId.FortifiedBarrier, 10),
                new SquadFormationMember("UNIT-A", "Upper", RoleArchetype.MeleeVanguard,
                    RaceTraitId.GraveChill, UniversalAffixId.BloodRage, 10)
            };
            var caseMatch = SquadFormationPolicy.Evaluate(casePair);
            Assert.NotNull(caseMatch);
            Assert.Equal(SquadFormationId.WarbandRampage, caseMatch.Formation);
            Assert.Equal(2, caseMatch.MemberUnitIds.Count);

            // Special format-string characters & Unicode in DisplayName must not throw or corrupt hints
            var specialNameList = new List<SquadFormationMember>
            {
                new SquadFormationMember("z-last", "Partner", RoleArchetype.MeleeVanguard,
                    RaceTraitId.GraveChill, UniversalAffixId.FortifiedBarrier, 10),
                new SquadFormationMember("a-first", "巴洛炎魔 {0} {1}", RoleArchetype.MeleeVanguard,
                    RaceTraitId.GraveChill, UniversalAffixId.WarCry, 15)
            };
            var specialMatch = SquadFormationPolicy.Evaluate(specialNameList);
            Assert.NotNull(specialMatch);
            Assert.Equal("巴洛炎魔 {0} {1}", specialMatch.AnchorDisplayName);
            Assert.Contains("巴洛炎魔 {0} {1}", specialMatch.CnCounterplayHint);
            Assert.Contains("巴洛炎魔 {0} {1}", specialMatch.EnCounterplayHint);

            // Caller's mutable List must NOT be mutated/reordered in place
            Assert.Equal("z-last", specialNameList[0].UnitId);
            Assert.Equal("a-first", specialNameList[1].UnitId);
        }

        [Fact]
        public void NegativeAndBoundaryInputs_ReturnNullOrFilterCorrectly()
        {
            var validPair = new[]
            {
                new SquadFormationMember("e1", "E1", RoleArchetype.MeleeVanguard, RaceTraitId.GraveChill, UniversalAffixId.FortifiedBarrier, 10),
                new SquadFormationMember("e2", "E2", RoleArchetype.MeleeVanguard, RaceTraitId.GraveChill, UniversalAffixId.BloodRage, 10)
            };

            // Disabled toggle
            Assert.Null(SquadFormationPolicy.Evaluate(validPair, enabled: false));

            // Null / empty / single elite
            Assert.Null(SquadFormationPolicy.Evaluate(null));
            Assert.Null(SquadFormationPolicy.Evaluate(Array.Empty<SquadFormationMember>()));
            Assert.Null(SquadFormationPolicy.Evaluate(new[] { validPair[0] }));

            // Duplicate UnitId listed twice -> only 1 distinct elite -> null
            Assert.Null(SquadFormationPolicy.Evaluate(new[]
            {
                new SquadFormationMember("dup", "First", RoleArchetype.ArcaneController, RaceTraitId.RunicResonance, UniversalAffixId.SpellbreakerFocus, 15),
                new SquadFormationMember("dup", "Second", RoleArchetype.MeleeVanguard, RaceTraitId.FanaticSacrifice, UniversalAffixId.AbyssalPainLink, 15)
            }));

            // Duplicate UnitId with different traits keeps FIRST occurrence
            var dupKeepFirst = new[]
            {
                new SquadFormationMember("u1", "FirstRecord", RoleArchetype.MeleeVanguard, RaceTraitId.GraveChill, UniversalAffixId.FortifiedBarrier, 8),
                new SquadFormationMember("u1", "SecondIgnored", RoleArchetype.ArcaneController, RaceTraitId.RunicResonance, UniversalAffixId.SpellbreakerFocus, 25),
                new SquadFormationMember("u2", "Partner", RoleArchetype.MeleeVanguard, RaceTraitId.GraveChill, UniversalAffixId.BloodRage, 10)
            };
            var dupMatch = SquadFormationPolicy.Evaluate(dupKeepFirst);
            Assert.NotNull(dupMatch);
            Assert.Equal(SquadFormationId.WarbandRampage, dupMatch.Formation); // NOT SpellbreakerPhalanx!
            Assert.Equal("u2", dupMatch.AnchorUnitId);
            Assert.Equal(2, dupMatch.MemberUnitIds.Count);

            // Dead and blank/whitespace UnitIds filtered out before counting/matching
            var filteredToOne = new[]
            {
                new SquadFormationMember("alive-1", "Alive", RoleArchetype.SkirmisherAssassin, RaceTraitId.AbyssalBloodlust, UniversalAffixId.WarCry, 12, isAlive: true),
                new SquadFormationMember("dead-2", "Dead", RoleArchetype.MeleeVanguard, RaceTraitId.ApexTrample, UniversalAffixId.BloodRage, 12, isAlive: false),
                new SquadFormationMember("", "EmptyId", RoleArchetype.MeleeVanguard, RaceTraitId.ApexTrample, UniversalAffixId.BloodRage, 12, isAlive: true),
                new SquadFormationMember("   ", "WhitespaceId", RoleArchetype.MeleeVanguard, RaceTraitId.ApexTrample, UniversalAffixId.BloodRage, 12, isAlive: true),
                new SquadFormationMember(null, "NullId", RoleArchetype.MeleeVanguard, RaceTraitId.ApexTrample, UniversalAffixId.BloodRage, 12, isAlive: true)
            };
            Assert.Null(SquadFormationPolicy.Evaluate(filteredToOne));

            // Dead entry with same UnitId before a living entry must NOT block the living entry
            var deadThenAliveSameId = new[]
            {
                new SquadFormationMember("u1", "DeadGhost", RoleArchetype.MeleeVanguard, RaceTraitId.GraveChill, UniversalAffixId.FortifiedBarrier, 5, isAlive: false),
                new SquadFormationMember("u1", "LivingElite", RoleArchetype.MeleeVanguard, RaceTraitId.GraveChill, UniversalAffixId.BloodRage, 12, isAlive: true),
                new SquadFormationMember("u2", "Partner", RoleArchetype.MeleeVanguard, RaceTraitId.GraveChill, UniversalAffixId.FortifiedBarrier, 10, isAlive: true)
            };
            var revivedMatch = SquadFormationPolicy.Evaluate(deadThenAliveSameId);
            Assert.NotNull(revivedMatch);
            Assert.Equal(SquadFormationId.WarbandRampage, revivedMatch.Formation);
            Assert.Equal("u1", revivedMatch.AnchorUnitId);
            Assert.Equal("LivingElite", revivedMatch.AnchorDisplayName);

            // Non-matching 2-elite defensive pair (0 anti-magic, 0 caster, 0 assassin/sniper, 0 pressure) -> null
            var defensiveOnly = new[]
            {
                new SquadFormationMember("d1", "Stone Guard A", RoleArchetype.MeleeVanguard, RaceTraitId.OverloadCircuit, UniversalAffixId.FortifiedBarrier, 12),
                new SquadFormationMember("d2", "Stone Guard B", RoleArchetype.MeleeVanguard, RaceTraitId.RunicResonance, UniversalAffixId.AdaptiveCarapace, 12)
            };
            Assert.Null(SquadFormationPolicy.Evaluate(defensiveOnly));
        }

        [Fact]
        public void StaggeredReinforcementWaveProgression_SingleThenDualActivatesFormation()
        {
            var wave1 = new List<SquadFormationMember>
            {
                new SquadFormationMember("w1", "Vanguard Alpha", RoleArchetype.MeleeVanguard,
                    RaceTraitId.FanaticSacrifice, UniversalAffixId.AbyssalPainLink, effectiveCr: 14)
            };
            Assert.Null(SquadFormationPolicy.Evaluate(wave1));

            // Wave 2 reinforcement brings complementary SpellbreakerFocus elite
            wave1.Add(new SquadFormationMember("w2", "Arcane Breaker", RoleArchetype.ArcaneController,
                RaceTraitId.RunicResonance, UniversalAffixId.SpellbreakerFocus, effectiveCr: 14));

            var wave2Match = SquadFormationPolicy.Evaluate(wave1);
            Assert.NotNull(wave2Match);
            Assert.Equal(SquadFormationId.SpellbreakerPhalanx, wave2Match.Formation);
            Assert.Equal("w2", wave2Match.AnchorUnitId);
            Assert.Equal(2, wave2Match.MemberUnitIds.Count);
        }

        [Theory]
        [InlineData(SquadFormationId.SpellbreakerPhalanx, "anchor-1", "anchor-1", false, true)]
        [InlineData(SquadFormationId.ArcaneCabal, "anchor-1", "anchor-1", false, true)]
        [InlineData(SquadFormationId.DecapitationHunt, "anchor-1", "anchor-1", false, true)]
        [InlineData(SquadFormationId.WarbandRampage, "anchor-1", "anchor-1", false, true)]
        [InlineData(SquadFormationId.None, "anchor-1", "anchor-1", false, false)]
        [InlineData(SquadFormationId.SpellbreakerPhalanx, "anchor-1", "anchor-1", true, false)] // non-reentrancy
        [InlineData(SquadFormationId.SpellbreakerPhalanx, "anchor-1", "other-2", false, false)] // non-anchor death
        [InlineData(SquadFormationId.SpellbreakerPhalanx, "Anchor-1", "anchor-1", false, false)] // ordinal case-sensitive
        [InlineData(SquadFormationId.SpellbreakerPhalanx, "anchor-1", "anchor-1 ", false, false)] // whitespace mismatch
        [InlineData(SquadFormationId.SpellbreakerPhalanx, "", "", false, false)]
        [InlineData(SquadFormationId.SpellbreakerPhalanx, "   ", "   ", false, false)]
        [InlineData(SquadFormationId.SpellbreakerPhalanx, null, null, false, false)]
        [InlineData(SquadFormationId.SpellbreakerPhalanx, "anchor-1", null, false, false)]
        [InlineData(SquadFormationId.SpellbreakerPhalanx, "anchor-1", "", false, false)]
        public void ShouldBreakFormation_EnforcesExactContractAndNonReentrancy(
            SquadFormationId activeFormation,
            string anchorUnitId,
            string dyingUnitId,
            bool alreadyBroken,
            bool expected)
        {
            Assert.Equal(expected, SquadFormationPolicy.ShouldBreakFormation(
                activeFormation, anchorUnitId, dyingUnitId, alreadyBroken));
        }

        [Fact]
        public void RandomizedPermutationInvariance_150Squads_AlwaysMatchesOracleRegardlessOfOrder()
        {
            var rng = new Random(20261213);
            var roles = (RoleArchetype[])Enum.GetValues(typeof(RoleArchetype));
            var traits = (RaceTraitId[])Enum.GetValues(typeof(RaceTraitId));
            var affixes = (UniversalAffixId[])Enum.GetValues(typeof(UniversalAffixId));
            string[] idPool = { "A-1", "a-1", "B-2", "b-2", "C-3", "Z-9", "0-zero", "m-4" };

            for (int trial = 0; trial < 150; trial++)
            {
                int count = rng.Next(2, 7);
                var squad = new List<SquadFormationMember>(count + 2);
                var usedIds = new HashSet<string>(StringComparer.Ordinal);

                while (squad.Count < count)
                {
                    string uid = idPool[rng.Next(idPool.Length)] + "-" + rng.Next(0, 4);
                    if (!usedIds.Add(uid))
                        continue;

                    string display = rng.NextDouble() < 0.15 ? "  " : $"Elite_{uid}";
                    squad.Add(new SquadFormationMember(
                        uid,
                        display,
                        roles[rng.Next(roles.Length)],
                        traits[rng.Next(traits.Length)],
                        affixes[rng.Next(affixes.Length)],
                        rng.Next(1, 26),
                        isAlive: rng.NextDouble() < 0.85));
                }

                // Inject occasional noise (dead or whitespace ID)
                if (rng.NextDouble() < 0.3)
                {
                    squad.Add(new SquadFormationMember("  ", "Noise", roles[rng.Next(roles.Length)],
                        traits[rng.Next(traits.Length)], affixes[rng.Next(affixes.Length)], 30, isAlive: true));
                }

                var expected = ReferenceEvaluate(squad);
                var baseline = SquadFormationPolicy.Evaluate(squad);

                AssertMatchesOracle(expected, baseline);

                // Shuffle the same distinct-ID squad 10 times: result must be 100% invariant
                for (int perm = 0; perm < 10; perm++)
                {
                    var shuffled = new List<SquadFormationMember>(squad);
                    for (int i = shuffled.Count - 1; i > 0; i--)
                    {
                        int j = rng.Next(i + 1);
                        var tmp = shuffled[i];
                        shuffled[i] = shuffled[j];
                        shuffled[j] = tmp;
                    }

                    var actual = SquadFormationPolicy.Evaluate(shuffled);
                    AssertMatchesOracle(expected, actual);

                    if (baseline == null)
                    {
                        Assert.Null(actual);
                    }
                    else
                    {
                        Assert.NotNull(actual);
                        Assert.Equal(baseline.Formation, actual.Formation);
                        Assert.Equal(baseline.AnchorUnitId, actual.AnchorUnitId);
                        Assert.Equal(baseline.AnchorDisplayName, actual.AnchorDisplayName);
                        Assert.Equal(baseline.CnName, actual.CnName);
                        Assert.Equal(baseline.EnName, actual.EnName);
                        Assert.Equal(baseline.CnCounterplayHint, actual.CnCounterplayHint);
                        Assert.Equal(baseline.EnCounterplayHint, actual.EnCounterplayHint);
                        Assert.Equal(
                            baseline.MemberUnitIds.OrderBy(x => x, StringComparer.Ordinal),
                            actual.MemberUnitIds.OrderBy(x => x, StringComparer.Ordinal));
                    }
                }
            }
        }

        private static void AssertAnchorOrderIndependent(string expectedAnchor, params SquadFormationMember[] members)
        {
            var forward = SquadFormationPolicy.Evaluate(members);
            Assert.NotNull(forward);
            Assert.Equal(expectedAnchor, forward.AnchorUnitId);

            var reversed = members.Reverse().ToArray();
            var backward = SquadFormationPolicy.Evaluate(reversed);
            Assert.NotNull(backward);
            Assert.Equal(forward.Formation, backward.Formation);
            Assert.Equal(expectedAnchor, backward.AnchorUnitId);
        }

        private static void AssertMatchesOracle((SquadFormationId Formation, string AnchorId, string AnchorName, HashSet<string> Members)? expected, SquadFormationMatch actual)
        {
            if (expected == null)
            {
                Assert.Null(actual);
                return;
            }

            Assert.NotNull(actual);
            Assert.Equal(expected.Value.Formation, actual.Formation);
            Assert.Equal(expected.Value.AnchorId, actual.AnchorUnitId);
            Assert.Equal(expected.Value.AnchorName, actual.AnchorDisplayName);
            Assert.False(string.IsNullOrWhiteSpace(actual.CnName));
            Assert.False(string.IsNullOrWhiteSpace(actual.EnName));
            Assert.Contains(expected.Value.AnchorName, actual.CnCounterplayHint);
            Assert.Contains(expected.Value.AnchorName, actual.EnCounterplayHint);
            Assert.Equal(expected.Value.Members.Count, actual.MemberUnitIds.Count);
            Assert.True(expected.Value.Members.SetEquals(actual.MemberUnitIds));
        }

        private static (SquadFormationId Formation, string AnchorId, string AnchorName, HashSet<string> Members)?
            ReferenceEvaluate(IReadOnlyList<SquadFormationMember> members)
        {
            var filtered = new List<SquadFormationMember>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var m in members)
            {
                if (!m.IsAlive || string.IsNullOrWhiteSpace(m.UnitId))
                    continue;
                if (seen.Add(m.UnitId))
                    filtered.Add(m);
            }

            if (filtered.Count < 2)
                return null;

            // Priority 1: SpellbreakerPhalanx
            bool phalanx = false;
            for (int i = 0; i < filtered.Count && !phalanx; i++)
            {
                if (!IsAntiMagic(filtered[i])) continue;
                for (int j = 0; j < filtered.Count; j++)
                {
                    if (i != j && IsPhalanxProtection(filtered[j]))
                    {
                        phalanx = true;
                        break;
                    }
                }
            }
            if (phalanx)
                return BuildExpected(SquadFormationId.SpellbreakerPhalanx, filtered, RankPhalanx);

            // Priority 2: ArcaneCabal
            int casterCount = filtered.Count(m => m.Role == RoleArchetype.ArcaneController || m.Role == RoleArchetype.DivineSupport);
            int arcaneKitCount = filtered.Count(IsArcaneKit);
            if (casterCount >= 2 || (casterCount >= 1 && arcaneKitCount >= 2))
                return BuildExpected(SquadFormationId.ArcaneCabal, filtered, RankCabal);

            // Priority 3: DecapitationHunt
            if (filtered.Any(m => m.Role == RoleArchetype.SkirmisherAssassin || m.Role == RoleArchetype.RangedSniper))
                return BuildExpected(SquadFormationId.DecapitationHunt, filtered, RankHunt);

            // Priority 4: WarbandRampage
            bool hasPressure = filtered.Any(IsPressureKit);
            int meleeCount = filtered.Count(m => m.Role == RoleArchetype.MeleeVanguard || m.Role == RoleArchetype.CommanderBoss);
            int warbandKitCount = filtered.Count(m => IsPressureKit(m) || m.Affix == UniversalAffixId.FortifiedBarrier);
            if (hasPressure && (meleeCount >= 2 || warbandKitCount >= 2))
                return BuildExpected(SquadFormationId.WarbandRampage, filtered, RankRampage);

            return null;
        }

        private static (SquadFormationId, string, string, HashSet<string>) BuildExpected(
            SquadFormationId id,
            List<SquadFormationMember> filtered,
            Func<SquadFormationMember, int> ranker)
        {
            var anchor = filtered
                .OrderByDescending(ranker)
                .ThenByDescending(m => m.EffectiveCr)
                .ThenBy(m => m.UnitId, StringComparer.Ordinal)
                .First();

            string anchorName = string.IsNullOrWhiteSpace(anchor.DisplayName) ? anchor.UnitId : anchor.DisplayName;
            return (id, anchor.UnitId, anchorName, new HashSet<string>(filtered.Select(m => m.UnitId), StringComparer.Ordinal));
        }

        private static bool IsAntiMagic(SquadFormationMember m) =>
            m.Affix == UniversalAffixId.SpellbreakerFocus || m.Affix == UniversalAffixId.SpellCounter;

        private static bool IsPhalanxProtection(SquadFormationMember m) =>
            m.Affix == UniversalAffixId.AbyssalPainLink ||
            m.Affix == UniversalAffixId.FortifiedBarrier ||
            m.Affix == UniversalAffixId.AdaptiveCarapace ||
            m.Role == RoleArchetype.MeleeVanguard ||
            m.Role == RoleArchetype.CommanderBoss;

        private static bool IsArcaneKit(SquadFormationMember m) =>
            m.Affix == UniversalAffixId.SpellCounter ||
            m.Affix == UniversalAffixId.SpellbreakerFocus ||
            m.Affix == UniversalAffixId.AdaptiveCarapace ||
            m.RaceTrait == RaceTraitId.RunicResonance ||
            m.RaceTrait == RaceTraitId.OverloadCircuit;

        private static bool IsPressureKit(SquadFormationMember m) =>
            m.Affix == UniversalAffixId.WarCry ||
            m.Affix == UniversalAffixId.BloodRage ||
            m.Affix == UniversalAffixId.DeathEmbers ||
            m.RaceTrait == RaceTraitId.ApexTrample ||
            m.RaceTrait == RaceTraitId.AbyssalBloodlust ||
            m.RaceTrait == RaceTraitId.FanaticSacrifice;

        private static int RankPhalanx(SquadFormationMember m)
        {
            if (m.Affix == UniversalAffixId.SpellbreakerFocus) return 4;
            if (m.Affix == UniversalAffixId.AbyssalPainLink) return 3;
            if (m.Affix == UniversalAffixId.SpellCounter) return 2;
            if (m.Role == RoleArchetype.CommanderBoss || m.Role == RoleArchetype.MeleeVanguard) return 1;
            return 0;
        }

        private static int RankCabal(SquadFormationMember m)
        {
            if (m.Affix == UniversalAffixId.SpellCounter) return 4;
            if (m.Affix == UniversalAffixId.SpellbreakerFocus) return 3;
            if (m.Role == RoleArchetype.ArcaneController) return 2;
            if (m.Role == RoleArchetype.DivineSupport) return 1;
            return 0;
        }

        private static int RankHunt(SquadFormationMember m)
        {
            if (m.Role == RoleArchetype.SkirmisherAssassin) return 4;
            if (m.Role == RoleArchetype.RangedSniper) return 3;
            if (m.RaceTrait == RaceTraitId.AbyssalBloodlust) return 2;
            if (m.Affix == UniversalAffixId.DeathEmbers) return 1;
            return 0;
        }

        private static int RankRampage(SquadFormationMember m)
        {
            if (m.Affix == UniversalAffixId.WarCry) return 4;
            if (m.Role == RoleArchetype.CommanderBoss) return 3;
            if (m.RaceTrait == RaceTraitId.ApexTrample) return 2;
            if (m.Affix == UniversalAffixId.BloodRage) return 1;
            return 0;
        }
    }
}
