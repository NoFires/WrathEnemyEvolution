using Kingmaker.Enums.Damage;
using Kingmaker.PubSubSystem;
using Kingmaker.RuleSystem;
using Kingmaker.RuleSystem.Rules;
using Kingmaker.RuleSystem.Rules.Damage;
using WrathEnemyEvolution.Blueprints;
using WrathEnemyEvolution.Core;
using WrathEnemyEvolution.Perception;

namespace WrathEnemyEvolution.Mechanics
{
    public sealed class AntiCheeseComponents :
        IGlobalRulebookHandler<RuleAttackRoll>,
        IGlobalRulebookHandler<RuleCalculateDamage>
    {
        public void OnEventAboutToTrigger(RuleAttackRoll evt) { }

        public void OnEventDidTrigger(RuleAttackRoll evt)
        {
            var settings = Main.Settings;
            if (!Main.IsEnabled || !settings.EnableBossDamageOnMiss || evt == null || evt.IsHit || evt.IsFake
                || PartyPowerSampler.CachedPartyMaxLevel < 15
                || PartyPowerSampler.CurrentSafetyGate.Phase != SafetyGatePhase.ActiveFull
                || (settings.EnableSmallPartyProtection && PartyPowerSampler.CurrentReport.ActivePartyCount < 4))
                return;

            var attacker = evt.Initiator;
            var target = evt.Target;
            if (!BossPhaseController.IsValidTarget(target) || !BossPhaseController.IsFighting(attacker)
                || !attacker.CanAttack(target)
                || !IconicEncounterRegistry.TryGetBossDefinition(attacker, out var def) || !def.AllowGraze)
                return;

            bool negated = evt.HitMirrorImageIndex > 0 || evt.Result == AttackResult.MirrorImage
                || evt.Result == AttackResult.Concealment || evt.Result == AttackResult.Parried;
            int damage = BossPhaseMachine.ComputeBossDamageOnMiss(attacker.Blueprint.CR, true, true, negated);
            if (damage > 0)
                BossPhaseController.ApplyDamage(attacker, target, new DirectDamage(DiceFormula.Zero, damage), damage);
        }

        public void OnEventAboutToTrigger(RuleCalculateDamage evt)
        {
            if (!Main.IsEnabled || evt?.DamageBundle == null)
                return;

            var settings = Main.Settings;
            if (settings.EnableBossPhaseSystem && settings.BossDeathProtectionMode == BossDeathProtectionMode.PhaseDeathBreaker
                && evt.Initiator?.IsPlayerFaction == true && BossPhaseController.IsFighting(evt.Target)
                && EliteAffixBlueprints.BuffPhaseBreakerExposed != null
                && evt.Target.Buffs?.GetBuff(EliteAffixBlueprints.BuffPhaseBreakerExposed) != null)
            {
                foreach (var damage in evt.DamageBundle)
                    if (damage is PhysicalDamage)
                        damage.IgnoreReduction = true;
            }

            if (settings.EnableBossElementalPenetration && PartyPowerSampler.CurrentSafetyGate.Phase == SafetyGatePhase.ActiveFull
                && BossPhaseController.IsValidTarget(evt.Target) && BossPhaseController.IsFighting(evt.Initiator)
                && evt.Initiator.CanAttack(evt.Target)
                && IconicEncounterRegistry.TryGetSignatureElement(evt.Initiator, out DamageEnergyType sigElement)
                && IconicEncounterRegistry.TryGetBossDefinition(evt.Initiator, out _))
            {
                foreach (var damage in evt.DamageBundle)
                {
                    if (damage is EnergyDamage energy && energy.EnergyType == sigElement)
                    {
                        energy.IgnoreImmunities = true;
                        energy.IgnoreReduction = true;
                    }
                }
            }
        }

        public void OnEventDidTrigger(RuleCalculateDamage evt) { }
    }
}
