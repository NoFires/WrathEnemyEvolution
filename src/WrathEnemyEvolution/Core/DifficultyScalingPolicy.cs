using System;

namespace WrathEnemyEvolution.Core
{
    public sealed class CustomScalingOptions
    {
        public int HpPercentBonus { get; set; }
        public int AbBonus { get; set; }
        public int AcBonus { get; set; }
        public bool EnableMentalResilience { get; set; }
    }

    public sealed class ScalingModifiers
    {
        public ScalingModifiers(
            int hpPercentBonus,
            int abBonus,
            int acBonus,
            int saveBonus,
            int srBonus,
            int touchAcBonus,
            bool enableMentalResilience,
            bool enableBossDamageOnMiss)
        {
            HpPercentBonus = hpPercentBonus;
            AbBonus = abBonus;
            AcBonus = acBonus;
            SaveBonus = saveBonus;
            SrBonus = srBonus;
            TouchAcBonus = touchAcBonus;
            EnableMentalResilience = enableMentalResilience;
            EnableBossDamageOnMiss = enableBossDamageOnMiss;
        }

        public int HpPercentBonus { get; }
        public int AbBonus { get; }
        public int AcBonus { get; }
        public int SaveBonus { get; }
        public int SrBonus { get; }
        public int TouchAcBonus { get; }
        public bool EnableMentalResilience { get; }
        public bool EnableBossDamageOnMiss { get; }
    }

    /// <summary>
    /// Resolves difficulty-tier stat adjustments while strictly upholding Redline A:
    /// SaveBonus = 0, SrBonus = 0, TouchAcBonus = 0 across all built-in tiers.
    /// </summary>
    public static class DifficultyScalingPolicy
    {
        public static int DamageAfterRemovingBonus(int maxHp, int bonus, int damage)
        {
            if (bonus <= 0 || maxHp <= bonus || damage <= 0 || damage >= maxHp)
                return damage;
            return (int)((long)damage * (maxHp - bonus) / maxHp);
        }

        public static ScalingModifiers Resolve(
            DifficultyPresetTier tier,
            int effectiveCr,
            bool isElite,
            bool isBoss,
            CustomScalingOptions custom = null)
        {
            if (!isElite && !isBoss)
            {
                return new ScalingModifiers(0, 0, 0, 0, 0, 0, false, false);
            }

            switch (tier)
            {
                case DifficultyPresetTier.MechanicsOnly:
                    return new ScalingModifiers(0, 0, 0, 0, 0, 0, false, false);

                case DifficultyPresetTier.LightEnhanced:
                    return new ScalingModifiers(
                        hpPercentBonus: isBoss ? 35 : 20,
                        abBonus: effectiveCr >= 8 ? 1 : 0,
                        acBonus: effectiveCr >= 10 ? 1 : 0,
                        saveBonus: 0,
                        srBonus: 0,
                        touchAcBonus: 0,
                        enableMentalResilience: false,
                        enableBossDamageOnMiss: false);

                case DifficultyPresetTier.HighPowerMultiMod:
                    return new ScalingModifiers(
                        hpPercentBonus: isBoss ? 75 : 45,
                        abBonus: effectiveCr >= 10 ? 3 : 1,
                        acBonus: effectiveCr >= 10 ? 2 : 1,
                        saveBonus: 0,
                        srBonus: 0,
                        touchAcBonus: 0,
                        enableMentalResilience: effectiveCr >= 12,
                        enableBossDamageOnMiss: isBoss && effectiveCr >= 16);

                case DifficultyPresetTier.Custom:
                    var opts = custom ?? new CustomScalingOptions();
                    return new ScalingModifiers(
                        hpPercentBonus: Math.Max(0, Math.Min(300, opts.HpPercentBonus)),
                        abBonus: Math.Max(0, Math.Min(15, opts.AbBonus)),
                        acBonus: Math.Max(0, Math.Min(15, opts.AcBonus)),
                        saveBonus: 0,
                        srBonus: 0,
                        touchAcBonus: 0,
                        enableMentalResilience: opts.EnableMentalResilience && effectiveCr >= 12,
                        enableBossDamageOnMiss: false);

                default:
                    return new ScalingModifiers(0, 0, 0, 0, 0, 0, false, false);
            }
        }
    }
}
