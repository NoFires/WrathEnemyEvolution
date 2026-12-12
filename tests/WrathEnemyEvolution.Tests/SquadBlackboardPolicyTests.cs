using WrathEnemyEvolution.Core;
using Xunit;

namespace WrathEnemyEvolution.Tests
{
    public sealed class SquadBlackboardPolicyTests
    {
        [Fact]
        public void ExploitAnExposedCasterButFinishARealWoundedTargetFirst()
        {
            var caster = new HostileTargetSnapshot { UnitId = "caster", IsAlive = true, IsSquishyCaster = true, IsControlled = true };
            var tank = new HostileTargetSnapshot { UnitId = "tank", IsAlive = true, IsControlled = true };
            Assert.Equal("caster", SquadBlackboardPolicy.ComputeDirectives(null, new[] { tank, caster }).ExecuteTargetId);
            tank.HpRatio = 0.2f;
            Assert.Equal("tank", SquadBlackboardPolicy.ComputeDirectives(null, new[] { caster, tank }).ExecuteTargetId);
            tank.HpRatio = 0.35f;
            caster.IsSummonFodder = true;
            Assert.Null(SquadBlackboardPolicy.ComputeDirectives(null, new[] { tank, caster }).ExecuteTargetId);
        }

        [Fact]
        public void TieForDispelAndFinisherFavorsExposedCasterRegardlessOfIterationOrder()
        {
            var decoy = new HostileTargetSnapshot { UnitId = "bruiser", IsAlive = true, ActiveBuffCount = 9, HpRatio = 0.2f };
            var caster = new HostileTargetSnapshot { UnitId = "caster", IsAlive = true, ActiveBuffCount = 9, HpRatio = 0.2f, IsSquishyCaster = true };
            foreach (var order in new[] { new[] { decoy, caster }, new[] { caster, decoy } })
            {
                var plan = SquadBlackboardPolicy.ComputeDirectives(null, order);
                Assert.Equal("caster", plan.ExecuteTargetId);
                Assert.Equal("caster", plan.HighBuffTargetId);
            }
        }

        [Fact]
        public void InterceptClosestRealThreatOnlyWhenCommanderIsPresent()
        {
            var commander = new SquadMemberSnapshot { IsAlive = true, IsCommander = true };
            var attackers = new[]
            {
                new HostileTargetSnapshot { UnitId = "summon", IsAlive = true, IsSummonFodder = true, DistanceToWoundedCommander = 1f },
                new HostileTargetSnapshot { UnitId = "fighter", IsAlive = true, DistanceToWoundedCommander = 3f },
                new HostileTargetSnapshot { UnitId = "archer", IsAlive = true, DistanceToWoundedCommander = 12f }
            };
            Assert.Equal("fighter", SquadBlackboardPolicy.ComputeDirectives(new[] { commander }, attackers).InterceptTargetId);
            commander.IsAlive = false;
            Assert.Null(SquadBlackboardPolicy.ComputeDirectives(new[] { commander }, attackers).InterceptTargetId);
        }

        [Fact]
        public void ComputeDirectives_CommanderAliveVsDead_TogglesIntelShareBonus()
        {
            var hostiles = new[]
            {
                new HostileTargetSnapshot { UnitId = "summon1", IsAlive = true, IsSummonFodder = true, HpRatio = 0.1f, ActiveBuffCount = 12 },
                new HostileTargetSnapshot { UnitId = "mage", IsAlive = true, IsSummonFodder = false, HpRatio = 0.8f, ActiveBuffCount = 9 },
                new HostileTargetSnapshot { UnitId = "wounded", IsAlive = true, IsSummonFodder = false, HpRatio = 0.2f, ActiveBuffCount = 3 }
            };

            var squadWithCmdr = new[]
            {
                new SquadMemberSnapshot { UnitId = "cmdr", IsAlive = true, IsCommander = true, Archetype = RoleArchetype.CommanderBoss },
                new SquadMemberSnapshot { UnitId = "grunt", IsAlive = true, IsCommander = false, Archetype = RoleArchetype.MeleeVanguard }
            };

            var aliveDirectives = SquadBlackboardPolicy.ComputeDirectives(squadWithCmdr, hostiles);
            Assert.True(aliveDirectives.CommanderAlive);
            Assert.Equal(1.25f, aliveDirectives.IntelShareBonus, precision: 2);
            Assert.Equal("mage", aliveDirectives.HighBuffTargetId);
            Assert.Equal("wounded", aliveDirectives.ExecuteTargetId);

            // Decapitate commander
            squadWithCmdr[0].IsAlive = false;
            var deadDirectives = SquadBlackboardPolicy.ComputeDirectives(squadWithCmdr, hostiles);
            Assert.False(deadDirectives.CommanderAlive);
            Assert.Equal(1.0f, deadDirectives.IntelShareBonus, precision: 2);
        }
    }
}
