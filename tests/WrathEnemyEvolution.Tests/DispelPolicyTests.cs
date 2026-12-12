using WrathEnemyEvolution.Core;
using Xunit;

namespace WrathEnemyEvolution.Tests
{
    public sealed class DispelPolicyTests
    {
        [Theory]
        [InlineData(true, true, false, false, "Native")]
        [InlineData(false, false, false, false, "Native")]
        [InlineData(false, true, false, false, "Suppress")]
        [InlineData(false, true, true, false, "LeaveSuppressed")]
        [InlineData(false, true, true, true, "Suppress")]
        public void DispelRespectsOwnershipAndSpellEligibility(bool featured, bool eligible, bool suppressed,
            bool owned, string expected)
        {
            Assert.Equal(expected, DispelPolicy.Resolve(featured, eligible, suppressed, owned).ToString());
        }

        [Theory]
        [InlineData(30, 86400, true)]
        [InlineData(14, 86400, false)]
        [InlineData(15, 30, true)]
        [InlineData(15, 15, false)]
        [InlineData(9, 4, true)]
        [InlineData(0, 9, false)]
        [InlineData(30, 0, true)]
        public void FocusPrefersShortestBuffCoveringTheWholeWindow(double candidate, double current, bool prefer)
        {
            Assert.Equal(prefer, DispelPolicy.PreferBuff(candidate, current, 15));
        }

        [Theory]
        [InlineData(15, 86400, 15)]
        [InlineData(15, 6.1, 7)]
        [InlineData(0.1, 2, 1)]
        [InlineData(-1, 10, 0)]
        [InlineData(8, 0, 0)]
        public void RemainingTimeCannotExceedTheOriginalSpell(double suppression, double remaining, int seconds)
        {
            Assert.Equal(seconds, DispelPolicy.RemainingSeconds(suppression, remaining));
        }
    }
}
