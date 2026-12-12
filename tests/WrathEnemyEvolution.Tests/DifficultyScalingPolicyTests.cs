using WrathEnemyEvolution.Core;
using Xunit;

namespace WrathEnemyEvolution.Tests
{
    public sealed class DifficultyScalingPolicyTests
    {
        [Theory]
        [InlineData(175, 75, 0, 0)]
        [InlineData(175, 75, 140, 80)]
        [InlineData(175, 75, 174, 99)]
        [InlineData(175, 75, 175, 175)]
        [InlineData(175, 0, 111, 111)]
        public void RemovingHpBonus_PreservesLivingHpRatioAndDoesNotResurrect(int maxHp, int bonus, int damage, int expected)
        {
            Assert.Equal(expected, DifficultyScalingPolicy.DamageAfterRemovingBonus(maxHp, bonus, damage));
        }

        [Theory]
        [InlineData(DifficultyPresetTier.MechanicsOnly)]
        [InlineData(DifficultyPresetTier.LightEnhanced)]
        [InlineData(DifficultyPresetTier.HighPowerMultiMod)]
        [InlineData(DifficultyPresetTier.Custom)]
        public void Resolve_AlwaysFreezesSavesSrAndTouchAcAtZero(DifficultyPresetTier tier)
        {
            var elite = DifficultyScalingPolicy.Resolve(tier, effectiveCr: 20, isElite: true, isBoss: false,
                new CustomScalingOptions { HpPercentBonus = 100, AbBonus = 5, AcBonus = 5, EnableMentalResilience = true });
            var boss = DifficultyScalingPolicy.Resolve(tier, effectiveCr: 25, isElite: false, isBoss: true,
                new CustomScalingOptions { HpPercentBonus = 100, AbBonus = 5, AcBonus = 5, EnableMentalResilience = true });

            Assert.Equal(0, elite.SaveBonus);
            Assert.Equal(0, elite.SrBonus);
            Assert.Equal(0, elite.TouchAcBonus);
            Assert.Equal(0, boss.SaveBonus);
            Assert.Equal(0, boss.SrBonus);
            Assert.Equal(0, boss.TouchAcBonus);
        }

        [Fact]
        public void Resolve_HighPowerTier_EnablesMentalResilienceAndHighCrBossDamageOnMiss()
        {
            var highElite = DifficultyScalingPolicy.Resolve(DifficultyPresetTier.HighPowerMultiMod, effectiveCr: 15, isElite: true, isBoss: false);
            var highBoss = DifficultyScalingPolicy.Resolve(DifficultyPresetTier.HighPowerMultiMod, effectiveCr: 20, isElite: false, isBoss: true);
            var lowMinion = DifficultyScalingPolicy.Resolve(DifficultyPresetTier.HighPowerMultiMod, effectiveCr: 20, isElite: false, isBoss: false);

            Assert.True(highElite.EnableMentalResilience);
            Assert.False(highElite.EnableBossDamageOnMiss);
            Assert.True(highBoss.EnableMentalResilience);
            Assert.True(highBoss.EnableBossDamageOnMiss);
            Assert.Equal(0, lowMinion.HpPercentBonus);
            Assert.False(lowMinion.EnableMentalResilience);
        }
    }
}
