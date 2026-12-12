using WrathEnemyEvolution.Blueprints;
using WrathEnemyEvolution.Core;
using Xunit;

namespace WrathEnemyEvolution.Tests
{
    public sealed class MentalResilienceTests
    {
        [Fact]
        public void PersistentReroll_UsesTheFirstSavesProtectionOnlyOnce()
        {
            var guard = new PersistentSaveGuard();
            var cast = new object();
            var target = new object();
            Assert.False(guard.TryTake(cast, target, 1, 30, true));
            guard.Remember(cast, target, 1, 30);
            Assert.False(guard.TryTake(cast, new object(), 1, 30, true));
            Assert.True(guard.TryTake(cast, target, 1, 30, true));
            Assert.False(guard.TryTake(cast, target, 1, 30, true));
        }

        [Theory]
        [InlineData(false, 1, 30, true)]
        [InlineData(true, 2, 30, true)]
        [InlineData(true, 1, 31, true)]
        [InlineData(true, 1, 30, false)]
        public void IndependentSaves_DoNotInheritProtection(bool sameCast, int type, int dc, bool reroll)
        {
            var guard = new PersistentSaveGuard();
            var cast = new object();
            var target = new object();
            guard.Remember(cast, target, 1, 30);
            Assert.False(guard.TryTake(sameCast ? cast : new object(), target, type, dc, reroll));
            Assert.False(guard.TryTake(cast, target, 1, 30, true));
        }

        [Fact]
        public void CombatReset_DiscardsPendingRerollsForAllTargets()
        {
            var guard = new PersistentSaveGuard();
            var cast = new object();
            var first = new object();
            var second = new object();
            guard.Remember(cast, first, 1, 30);
            guard.Remember(cast, second, 1, 30);
            guard.Clear();
            Assert.False(guard.TryTake(cast, first, 1, 30, true));
            Assert.False(guard.TryTake(cast, second, 1, 30, true));
        }

        [Theory]
        [InlineData(VanillaGuids.SpellPhantasmalKiller, true, false, false)]
        [InlineData(VanillaGuids.SpellWeird, true, false, false)]
        [InlineData("FingerOfDeath", false, true, false)]
        [InlineData("PowerWordKill", true, true, false)]
        [InlineData(VanillaGuids.SpellHoldMonster, true, false, true)]
        [InlineData(VanillaGuids.SpellFireball, false, false, false)]
        [InlineData(VanillaGuids.SpellDoom, true, false, false)]
        [InlineData(VanillaGuids.SpellBane, true, false, false)]
        [InlineData(VanillaGuids.SpellCrushingDespair, true, false, false)]
        [InlineData(VanillaGuids.SpellOverwhelmingPresence, true, false, true)]
        [InlineData(VanillaGuids.SpellIcyPrison, false, false, true)]
        [InlineData(VanillaGuids.SpellIcyPrisonMass, false, false, true)]
        [InlineData(VanillaGuids.SpellShout, false, false, true)]
        [InlineData(VanillaGuids.SpellShoutGreater, false, false, true)]
        public void HardControlClassification_IsSharedWithPhaseBonusExceptDeath(string spell, bool control, bool death, bool consume)
        {
            Assert.Equal(consume, MentalResiliencePolicy.ResistsSave(control, death, spell));
            bool lethal = death || spell == VanillaGuids.SpellPhantasmalKiller || spell == VanillaGuids.SpellWeird;
            Assert.Equal(consume || lethal, MentalResiliencePolicy.ResistsSave(control, death, spell, includeDeath: true));
        }

        [Theory]
        [InlineData(400, 400, 100)]
        [InlineData(5000, 3000, 250)]
        [InlineData(400, 5, 4)]
        [InlineData(400, 1, 0)]
        [InlineData(40, 40, 15)]
        public void BacklashIsCappedAndCannotKill(int hp, int left, int expected)
        {
            Assert.Equal(expected, MentalResiliencePolicy.Backlash(hp, left));
        }
    }
}
