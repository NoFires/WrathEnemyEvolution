using System;
using WrathEnemyEvolution.Core;
using Xunit;

namespace WrathEnemyEvolution.Tests
{
    public sealed class TacticalUsageTests
    {
        private static readonly TimeSpan Start = TimeSpan.FromDays(200);

        [Fact]
        public void RejoiningWithFreshNativeCountersDoesNotRefillCharges()
        {
            var used = new TacticalUsage().Spend(Start + TimeSpan.FromSeconds(12));
            Assert.Equal(1, used.Remaining(2, 1));
            Assert.Equal(1, used.Remaining(2, 0));
            Assert.Equal(0, used.Spend(Start + TimeSpan.FromSeconds(24)).Remaining(2, 1));
            Assert.Equal(2, new TacticalUsage().Remaining(2, 0));
        }

        [Fact]
        public void NativeCounterAlsoCapsUsesIfTrackingWasUnavailable()
        {
            Assert.Equal(1, new TacticalUsage().Remaining(3, 2));
            Assert.Equal(0, new TacticalUsage().Remaining(3, 5));
        }

        [Theory]
        [InlineData(0, 12)]
        [InlineData(500, 12)]
        [InlineData(11000, 1)]
        [InlineData(11999, 1)]
        [InlineData(12000, 0)]
        [InlineData(30000, 0)]
        public void CooldownRoundsUpWithoutLosingLateCampaignPrecision(int elapsedMs, int seconds)
        {
            var used = new TacticalUsage().Spend(Start + TimeSpan.FromSeconds(12));
            Assert.Equal(seconds, used.CooldownSeconds(Start + TimeSpan.FromMilliseconds(elapsedMs)));
        }
    }
}
