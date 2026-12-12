using System;
using static WrathEnemyEvolution.Core.Tactic;

namespace WrathEnemyEvolution.Core
{
    public enum Tactic
    {
        ArcaneMagicMissile, ArcaneSnowball, ArcaneFireball, ArcaneLightningBolt, ArcaneDeepSlumber,
        ArcaneFear, ArcaneHoldPerson, ArcaneHoldMonster, ArcaneIcyPrison, ArcaneChainLightning,
        ArcaneHoldMonsterMass, ArcaneStormbolts, ArcaneOverwhelmingPresence, ArcaneDisintegrateSwift,
        ArcaneFireballSwift, DivineDispel, DivineDispelGreater, DivineDispelGreaterSwift, DivineUnholyBlight,
        DivineSearingLight, DivineFlameStrike, DivineCommandGreater, DivineBoneshatter, DivineHeal,
        DivineHealMass, DivineBladeBarrier, DivineHarm, VanguardVitalStrike, VanguardVitalStrikeImproved,
        VanguardVitalStrikeGreater, SenseVitals, TrueStrike,
        DivineCureSerious, DivineRemoveParalysis, ArcaneMirrorImageSwift, CommanderHaste
    }

    public static class TacticalLoadout
    {
        public static CrBand ResolveBand(int level, int cr)
        {
            int maxCr = level <= 6 ? 5 : level < 10 ? 12 : level < 15 ? 19 : int.MaxValue;
            return ClassificationPolicy.ResolveCrBand(Math.Min(cr, maxCr));
        }

        public static bool CanUnlockBonus(Tactic tactic, CrBand band, bool smallParty)
        {
            if (smallParty || band == CrBand.Low)
                return false;
            switch (tactic)
            {
                case ArcaneHoldPerson:
                case DivineSearingLight:
                case ArcaneFireball: return true;
                case ArcaneFear:
                case ArcaneChainLightning:
                case ArcaneIcyPrison:
                case DivineCommandGreater: return band >= CrBand.High;
                case ArcaneHoldMonsterMass: return band == CrBand.MythicEndgame;
                default: return false;
            }
        }

        public static Tactic? ReserveBonus(BossEncounterDefinition boss, CrBand band, bool smallParty)
        {
            if (boss == null || boss.StorySensitive || boss.AllowInPrologueWithToggle)
                return null;
            foreach (var phase in boss.Phases)
                if (phase.BonusTactic is Tactic tactic && CanUnlockBonus(tactic, band, smallParty))
                    return tactic;
            return null;
        }

        public static Tactic[] Get(RoleArchetype role, CrBand band)
        {
            bool low = band == CrBand.Low;
            bool mid = band == CrBand.Mid;
            bool high = band == CrBand.High;
            var strike = low || mid ? VanguardVitalStrike : high ? VanguardVitalStrikeImproved : VanguardVitalStrikeGreater;

            switch (role)
            {
                case RoleArchetype.MeleeVanguard:
                    return new[] { strike };
                case RoleArchetype.SkirmisherAssassin:
                    return low ? new[] { SenseVitals } : new[] { SenseVitals, strike };
                case RoleArchetype.RangedSniper:
                    return low ? new[] { TrueStrike } : new[] { TrueStrike, strike };
                case RoleArchetype.ArcaneController:
                    if (low) return new[] { ArcaneMagicMissile, ArcaneSnowball };
                    if (mid) return new[] { ArcaneMagicMissile, ArcaneFireball, ArcaneLightningBolt, ArcaneHoldPerson, ArcaneDeepSlumber };
                    if (high) return new[] { ArcaneFireballSwift, ArcaneChainLightning, ArcaneHoldMonster, ArcaneIcyPrison, ArcaneFear, ArcaneMirrorImageSwift };
                    return new[] { ArcaneDisintegrateSwift, ArcaneChainLightning, ArcaneStormbolts, ArcaneHoldMonsterMass, ArcaneOverwhelmingPresence, ArcaneMirrorImageSwift };
                case RoleArchetype.DivineSupport:
                    if (low) return new[] { DivineSearingLight };
                    if (mid) return new[] { DivineDispel, DivineUnholyBlight, DivineSearingLight, DivineBoneshatter, DivineCureSerious };
                    if (high) return new[] { DivineDispelGreater, DivineFlameStrike, DivineCommandGreater, DivineHeal, DivineRemoveParalysis };
                    return new[] { DivineDispelGreaterSwift, DivineCommandGreater, DivineHarm, DivineBladeBarrier, DivineHealMass, DivineRemoveParalysis };
                case RoleArchetype.CommanderBoss:
                    if (low) return new[] { TrueStrike, strike };
                    if (mid) return new[] { strike, DivineDispel };
                    if (high) return new[] { strike, DivineDispelGreater, ArcaneHoldMonster, CommanderHaste };
                    return new[] { strike, DivineDispelGreaterSwift, ArcaneDisintegrateSwift, ArcaneOverwhelmingPresence, CommanderHaste };
                default:
                    throw new ArgumentOutOfRangeException(nameof(role));
            }
        }
    }
}
