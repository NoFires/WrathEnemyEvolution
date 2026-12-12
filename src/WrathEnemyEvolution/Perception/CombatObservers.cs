using System;
using System.Diagnostics;
using Kingmaker.EntitySystem.Entities;
using Kingmaker.PubSubSystem;
using Kingmaker.RuleSystem.Rules;
using Kingmaker.RuleSystem.Rules.Damage;
using Kingmaker.UnitLogic.Commands.Base;
using TurnBased.Controllers;
using WrathEnemyEvolution.AI;
using WrathEnemyEvolution.Core;
using WrathEnemyEvolution.Feedback;
using WrathEnemyEvolution.Mechanics;

namespace WrathEnemyEvolution.Perception
{
    public sealed class CombatObservers :
        IGlobalRulebookHandler<RuleAttackRoll>,
        IGlobalRulebookHandler<RuleDealDamage>,
        IGlobalRulebookHandler<RuleSavingThrow>,
        IGlobalRulebookHandler<RuleSpellResistanceCheck>,
        IGlobalRulebookHandler<RuleDispelMagic>,
        IUnitRunCommandHandler,
        IUnitCommandEndHandler,
        ITurnBasedModeEnabledHandler,
        IPartyCombatHandler
    {
        private static bool LearningActive => Main.IsEnabled && Main.Settings.EnableT3AiTargeting
            && PartyPowerSampler.CurrentSafetyGate.Phase == SafetyGatePhase.ActiveFull
            && !CombatController.IsInTurnBasedCombat();

        private static bool IsEnemyAttack(UnitEntityData actor, UnitEntityData target)
        {
            return target?.IsPlayerFaction == true && actor?.IsInCombat == true && EnemyScope.IsEnemy(actor);
        }

        public void HandleUnitRunCommand(UnitCommand cmd)
        {
            if (cmd?.AiAction == null || cmd.IsFinished || !Main.IsEnabled
                || (!Main.Settings.EnableT3AiTargeting && !Main.Settings.EnableSquadBlackboard)
                || PartyPowerSampler.CurrentSafetyGate.Phase != SafetyGatePhase.ActiveFull
                || CombatController.IsInTurnBasedCombat())
                return;

            long started = Stopwatch.GetTimestamp();
            try
            {
                var actor = cmd.Executor;
                if (actor?.IsInCombat == true && EnemyScope.IsEnemy(actor) && actor.Commands.Contains(cmd))
                    RtwpEnemyDirector.ObserveCommand(cmd);
            }
            catch (Exception ex)
            {
                TickBrainEnemyPatch.LogFailure(ex);
            }
            finally
            {
                RtwpEnemyDirector.ChargeTime(started);
            }
        }

        public void HandleUnitCommandDidEnd(UnitCommand command) => RtwpEnemyDirector.ReleaseCommand(command);

        public void OnEventAboutToTrigger(RuleAttackRoll evt) { }

        public void OnEventDidTrigger(RuleAttackRoll evt)
        {
            if (!LearningActive || evt == null || evt.IsFake || evt.AutoHit || evt.AutoMiss
                || evt.ACRule == null || !IsEnemyAttack(evt.Initiator, evt.Target))
                return;

            EnemyKnowledgeStore.Observe(evt.Initiator, evt.Target).RecordAttack(evt.AttackBonus, evt.TargetAC);
        }

        public void OnEventAboutToTrigger(RuleDealDamage evt) { }

        public void OnEventDidTrigger(RuleDealDamage evt)
        {
            if (!LearningActive || evt == null || evt.IsFake)
                return;

            if (evt.Result > 0 && IsEnemyAttack(evt.Target, evt.Initiator))
            {
                EnemyKnowledgeStore.Observe(evt.Target, evt.Initiator).RecordThreat(evt.Result,
                    evt.Target.Stats.HitPoints.ModifiedValue, Main.CombatSeconds);
                return;
            }

            if (!IsEnemyAttack(evt.Initiator, evt.Target) || evt.ResultList == null)
                return;

            var knowledge = EnemyKnowledgeStore.Observe(evt.Initiator, evt.Target);
            bool physical = false;
            bool hurt = false;
            foreach (var damage in evt.ResultList)
            {
                if (damage.RollAndBonusValue <= 0)
                    continue;
                if (damage.Source is EnergyDamage energy
                    && RiskAndLearningPolicy.EnergyImmunity(energy.IgnoreImmunities, energy.Immune, damage.FinalValue) is bool immune)
                    knowledge.RecordEnergy(energy.EnergyType, immune);
                if (damage.Source is PhysicalDamage)
                {
                    physical = true;
                    hurt |= damage.FinalValue > 0;
                }
            }
            if (physical && evt.AttackRoll != null)
                knowledge.RecordPhysicalHit(hurt);
        }

        public void OnEventAboutToTrigger(RuleSavingThrow evt)
        {
            if (Main.IsEnabled)
                BossPhaseController.ApplyProgressiveSaveBonus(evt);
        }

        public void OnEventDidTrigger(RuleSavingThrow evt)
        {
            if (!Main.IsEnabled || evt == null)
                return;

            if (!BossPhaseController.ShouldSkipMentalResilience(evt))
                MentalResilienceRuntime.TryConsumeOnFailedSave(evt);

            var caster = evt.Reason?.Caster ?? evt.Reason?.Context?.MaybeCaster;
            if (LearningActive && !evt.AutoPass && evt.IsAlternativePassed == null && evt.D20 != null
                && IsEnemyAttack(caster, evt.Initiator))
                EnemyKnowledgeStore.Observe(caster, evt.Initiator).RecordSave(evt.Type, evt.StatValue);
        }

        public void OnEventAboutToTrigger(RuleSpellResistanceCheck evt) { }

        public void OnEventDidTrigger(RuleSpellResistanceCheck evt)
        {
            if (!LearningActive || evt == null || !IsEnemyAttack(evt.Initiator, evt.Target))
                return;

            // Immunity ends the rule before a penetration roll and only applies to this spell.
            var knowledge = EnemyKnowledgeStore.Observe(evt.Initiator, evt.Target);
            knowledge.RecordSpellImmunity(evt.Ability, evt.TargetIsImmune && evt.IsSpellResisted);
            if (evt.HasResistanceRoll)
                knowledge.RecordSpellResistance(evt.IsSpellResisted);
        }

        public void OnEventAboutToTrigger(RuleDispelMagic evt) { }

        public void OnEventDidTrigger(RuleDispelMagic evt)
        {
            if (Main.IsEnabled && Main.Settings.EnableSquadBlackboard && evt?.Buff != null && evt.Success
                && (evt.Buff.IsSuppressed || !evt.Buff.IsAttached)
                && IsEnemyAttack(evt.Initiator, evt.Target) && !CombatController.IsInTurnBasedCombat()
                && PartyPowerSampler.CurrentSafetyGate.Phase == SafetyGatePhase.ActiveFull)
                SquadBlackboard.MarkDispelled(evt.Initiator, evt.Target, Main.CombatSeconds);
        }

        public void HandlePartyCombatStateChanged(bool inCombat)
        {
            if (!inCombat)
                Main.ResetCombat(keepJournal: true);
            else if (Main.IsEnabled)
            {
                CombatFeedback.Journal.Begin();
                PartyPowerSampler.RefreshIfNeeded(true);
            }
        }

        // Switching between turn-based and real-time modes is not a new boss fight.
        internal static void ResetTactics()
        {
            SquadBlackboard.Clear();
            RtwpTacticalOverrides.Clear();
            EnemyKnowledgeStore.Clear();
            RtwpEnemyDirector.ResetCombatState();
        }

        public void HandleTurnBasedModeStateChanged(bool enabled) => ResetTactics();

        public void UpdateMandatoryTurnBasedModeState() => ResetTactics();
    }
}
