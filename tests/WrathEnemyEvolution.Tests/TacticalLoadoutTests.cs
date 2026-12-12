using System;
using System.Linq;
using WrathEnemyEvolution.Core;
using Xunit;

namespace WrathEnemyEvolution.Tests
{
    public sealed class TacticalLoadoutTests
    {
        [Fact]
        public void AllSixRolesHaveDistinctNonDuplicatedPacksAtEveryBand()
        {
            foreach (CrBand band in Enum.GetValues(typeof(CrBand)))
            {
                var packs = Enum.GetValues(typeof(RoleArchetype)).Cast<RoleArchetype>()
                    .Select(role => TacticalLoadout.Get(role, band)).ToArray();
                Assert.Equal(6, packs.Select(pack => string.Join(",", pack)).Distinct().Count());
                foreach (var pack in packs)
                {
                    Assert.NotEmpty(pack);
                    Assert.Equal(pack.Length, pack.Distinct().Count());
                }
            }
        }

        [Fact]
        public void AllTacticsAreReachableAndRolePacksHaveAtMostSixActions()
        {
            var packs = from CrBand band in Enum.GetValues(typeof(CrBand))
                        from RoleArchetype role in Enum.GetValues(typeof(RoleArchetype))
                        select TacticalLoadout.Get(role, band);
            Assert.All(packs, pack => Assert.InRange(pack.Length, 1, 6));
            Assert.Equal(Enum.GetValues(typeof(Tactic)).Cast<Tactic>(), packs.SelectMany(p => p).Distinct().OrderBy(t => t));
        }

        [Theory]
        [InlineData(5, 30, CrBand.Low)]
        [InlineData(6, 18, CrBand.Low)]
        [InlineData(8, 25, CrBand.Mid)]
        [InlineData(13, 25, CrBand.High)]
        [InlineData(16, 22, CrBand.MythicEndgame)]
        [InlineData(20, 10, CrBand.Mid)]
        public void EarlyHighCrEncountersDoNotUnlockEndgameActions(int level, int cr, CrBand expected)
        {
            Assert.Equal(expected, TacticalLoadout.ResolveBand(level, cr));
        }

        [Fact]
        public void NoDispelsOrSwiftActionsInIntro()
        {
            foreach (RoleArchetype role in Enum.GetValues(typeof(RoleArchetype)))
            {
                var actions = TacticalLoadout.Get(role, CrBand.Low);
                Assert.DoesNotContain(actions, a => a.ToString().Contains("Dispel") || a.ToString().Contains("Swift"));
            }
        }

        [Theory]
        [InlineData(RoleArchetype.DivineSupport, CrBand.Mid, "DivineCureSerious")]
        [InlineData(RoleArchetype.DivineSupport, CrBand.High, "DivineRemoveParalysis")]
        [InlineData(RoleArchetype.DivineSupport, CrBand.MythicEndgame, "DivineRemoveParalysis")]
        [InlineData(RoleArchetype.ArcaneController, CrBand.High, "ArcaneMirrorImageSwift")]
        [InlineData(RoleArchetype.ArcaneController, CrBand.MythicEndgame, "ArcaneMirrorImageSwift")]
        [InlineData(RoleArchetype.CommanderBoss, CrBand.High, "CommanderHaste")]
        [InlineData(RoleArchetype.CommanderBoss, CrBand.MythicEndgame, "CommanderHaste")]
        public void RescueAndRallyUnlockWithTheirRoles(RoleArchetype role, CrBand band, string action)
        {
            Assert.Contains(TacticalLoadout.Get(role, band), a => a.ToString() == action);
            Assert.DoesNotContain(TacticalLoadout.Get(role, CrBand.Low), a => a.ToString() == action);
        }

        [Theory]
        [InlineData(BossId.MinaghoDrezen, Tactic.ArcaneHoldPerson)]
        [InlineData(BossId.StauntonVane, Tactic.DivineSearingLight)]
        [InlineData(BossId.HundredFaces, Tactic.ArcaneChainLightning)]
        [InlineData(BossId.Melazmera, Tactic.ArcaneFear)]
        [InlineData(BossId.PatheticQuasit, Tactic.DivineCommandGreater)]
        [InlineData(BossId.Alderpash, Tactic.ArcaneIcyPrison)]
        [InlineData(BossId.Areshkagal, Tactic.ArcaneHoldMonsterMass)]
        [InlineData(BossId.Mephistopheles, Tactic.ArcaneFireball)]
        [InlineData(BossId.Khorramzadeh, Tactic.ArcaneChainLightning)]
        public void OnlyDesignatedPhaseUnlocksTheFollowUp(BossId boss, Tactic followUp)
        {
            var phases = BossCatalog.Encounters[boss].Phases;
            Assert.Equal(followUp, phases.Last().BonusTactic);
            Assert.Single(phases, p => p.BonusTactic.HasValue);
            Assert.False(TacticalLoadout.CanUnlockBonus(followUp, CrBand.Low, false));
            Assert.False(TacticalLoadout.CanUnlockBonus(followUp, CrBand.MythicEndgame, true));
            Assert.True(TacticalLoadout.CanUnlockBonus(followUp, CrBand.MythicEndgame, false));
        }

        [Fact]
        public void HoldStormSpellUntilPhaseOnlyWhenBossCanUnlockIt()
        {
            var storm = BossCatalog.Encounters[BossId.Khorramzadeh];
            Assert.Contains(Tactic.ArcaneChainLightning, TacticalLoadout.Get(RoleArchetype.ArcaneController, CrBand.High));
            Assert.Equal(Tactic.ArcaneChainLightning, TacticalLoadout.ReserveBonus(storm, CrBand.High, false));
            Assert.Null(TacticalLoadout.ReserveBonus(storm, CrBand.Mid, false));
            Assert.Null(TacticalLoadout.ReserveBonus(storm, CrBand.High, true));
            Assert.Null(TacticalLoadout.ReserveBonus(null, CrBand.High, false));
        }

        [Fact]
        public void ProtectedAndStoryEncountersNeverReceiveBonusOrders()
        {
            foreach (var boss in BossCatalog.Encounters.Values)
                if (boss.AllowInPrologueWithToggle || boss.StorySensitive || boss.BossId == BossId.PlayfulDarkness)
                    Assert.DoesNotContain(boss.Phases, phase => phase.BonusTactic.HasValue);
        }
    }
}
