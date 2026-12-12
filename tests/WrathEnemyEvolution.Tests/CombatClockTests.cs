using WrathEnemyEvolution.Core;
using Xunit;

namespace WrathEnemyEvolution.Tests
{
    public sealed class CombatClockTests
    {
        private const double Day200 = 200 * 86400;

        [Theory]
        [InlineData(0.15)]
        [InlineData(0.25)]
        [InlineData(0.90)]
        [InlineData(2.50)]
        [InlineData(15.0)]
        public void LateCampaignPreservesCooldownsAndWarnings(double delay)
        {
            var clock = new CombatClock();
            Assert.Equal(0f, clock.Elapsed(Day200));
            Assert.Equal((float)delay, clock.Elapsed(Day200 + delay), 5);
        }

        [Fact]
        public void PauseReloadAndNewEncounterDoNotCarryTime()
        {
            var clock = new CombatClock();
            clock.Elapsed(Day200);
            Assert.Equal(1f, clock.Elapsed(Day200 + 1));
            Assert.Equal(1f, clock.Elapsed(Day200 + 1));
            Assert.Equal(0f, clock.Elapsed(120));
            clock.Reset();
            Assert.Equal(0f, clock.Elapsed(Day200 + 900));
        }
    }
}
