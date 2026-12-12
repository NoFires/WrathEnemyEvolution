using System;
using System.Diagnostics;
using System.Linq;
using HarmonyLib;
using Kingmaker.AI;
using Kingmaker.AI.Blueprints;
using Kingmaker.Blueprints;
using Kingmaker.Blueprints.Classes.Spells;
using Kingmaker.Controllers.Combat;
using Kingmaker.EntitySystem.Entities;
using Kingmaker.Enums;
using Kingmaker.Enums.Damage;
using Kingmaker.UnitLogic;
using Kingmaker.UnitLogic.Abilities.Blueprints;
using Kingmaker.UnitLogic.Parts;
using TurnBased.Controllers;
using WrathEnemyEvolution.Blueprints;
using WrathEnemyEvolution.Core;
using WrathEnemyEvolution.Mechanics;
using WrathEnemyEvolution.Perception;

namespace WrathEnemyEvolution.AI
{
    [HarmonyPatch(typeof(AiAction), nameof(AiAction.ScoreTarget))]
    internal static class NativeScoreAugmentPatch
    {
        private static readonly BlueprintGuid s_Dispel = BlueprintGuid.Parse(VanillaGuids.SpellDispelMagicTarget);
        private static readonly BlueprintGuid s_GreaterDispel = BlueprintGuid.Parse(VanillaGuids.SpellDispelMagicGreaterTarget);
        private static readonly BlueprintGuid s_GreaterDispelParent = BlueprintGuid.Parse(VanillaGuids.SpellDispelMagicGreater);

        [HarmonyPostfix]
        private static void Postfix(AiAction __instance, DecisionContext context)
        {
            var settings = Main.Settings;
            if (!Main.IsEnabled || (!settings.EnableT3AiTargeting && !settings.EnableSquadBlackboard && !settings.EnableSmartScoring)
                || context?.Target?.Unit?.IsPlayerFaction != true || context.CurrentScore <= context.BestScore
                || CombatController.IsInTurnBasedCombat() || !EnemyScope.CanChooseActions(context.Unit)
                || !RtwpEnemyDirector.ShouldScore(context.Unit))
                return;

            var gate = PartyPowerSampler.CurrentSafetyGate;
            if (!gate.AllowT3Targeting)
                return;

            long started = Stopwatch.GetTimestamp();
            try
            {
                var target = context.Target.Unit;
                bool summon = target.Get<UnitPartSummonedMonster>() != null;
                if (gate.Phase == SafetyGatePhase.EarlyGentle)
                {
                    if (summon && settings.EnableT3AiTargeting)
                        context.CurrentScore *= 0.65m;
                    return;
                }

                if (RtwpEnemyDirector.HasPendingSpell(context.Unit, target, context.Ability?.Blueprint))
                {
                    context.CurrentScore *= __instance.Blueprint is TacticalCastSpell ? 0m : 0.05m;
                    return;
                }

                // Vanilla prunes considerations as soon as CurrentScore <= BestScore.
                // Never raise a pruned score, or override a zero or tiny native score.
                float weight = settings.EnableT3AiTargeting || settings.EnableSquadBlackboard
                    ? Score(__instance, context, target, summon, gate) : 1f;
                if (settings.EnableSmartScoring && __instance.Blueprint is BlueprintAiCastSpell cast
                    && !(cast is TacticalCastSpell) && BlueprintRegistry.Initialized)
                    weight *= NativeSpellWeight(context);
                context.CurrentScore *= (decimal)RiskAndLearningPolicy.Clamp(weight, 0f, 1f);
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

        private static float Score(AiAction action, DecisionContext context, UnitEntityData target, bool summon, SafetyGateDecision gate)
        {
            var actor = context.Unit;
            float now = Main.CombatSeconds;
            bool attack = action.Blueprint is BlueprintAiAttack || context.Ability?.Blueprint?.Range == AbilityRange.Weapon;
            bool melee = attack && actor.Body.PrimaryHand.MaybeWeapon?.Blueprint.IsRanged != true;
            var directives = Main.Settings.EnableSquadBlackboard ? SquadBlackboard.GetDirectives(actor, now) : null;
            float weight = 1f;
            if (directives != null)
            {
                if (target.UniqueId == directives.HighBuffTargetId && IsDispel(context.Ability?.Blueprint))
                {
                    var report = PartyPowerSampler.CurrentReport;
                    float buffPremium = report.BuffedCombatCr - report.UnbuffedPowerCr;
                    weight *= 1.25f + RiskAndLearningPolicy.Clamp(buffPremium * 0.05f, 0f, 0.35f);
                }
                else if (melee && target.UniqueId == directives.InterceptTargetId)
                    weight *= 1.5f;
                else if (target.UniqueId == directives.ExecuteTargetId || SquadBlackboard.IsBreachTarget(actor, target, now))
                    weight *= 1.15f * directives.IntelShareBonus;
            }

            float distance = context.Target.Distance;
            bool diving = melee && RtwpEnemyDirector.IsBacklineDive(actor, target, distance);
            if (diving && directives != null && !RtwpEnemyDirector.CanDive(actor, target, gate.MaxBacklineDivers))
            {
                // A lone surviving caster is no longer a backline. Keep that encounter playable.
                foreach (var other in context.Enemies)
                {
                    if (other?.Unit != null && other.Unit != target && other.Weight > TargetInfo.InvalidWeight
                        && other.Distance < distance && !other.Unit.State.IsUnconscious
                        && !actor.CombatState.AIData.UnreachableUnits.Contains(other.Unit))
                        return 0f;
                }
                weight *= 0.05f;
            }

            if (!Main.Settings.EnableT3AiTargeting)
                return directives == null ? 1f : weight / 1.5f;

            var memory = EnemyKnowledgeStore.Recall(actor, target);
            float confidence = RiskAndLearningPolicy.ComputeLearnChance(
                actor.Stats.Intelligence.ModifiedValue, memory?.TotalObservations ?? 0);
            confidence = Math.Min(1f, confidence * (directives?.IntelShareBonus ?? 1f));
            if (memory != null)
            {
                weight *= 1f + memory.RecentThreat(now);
                if (!RiskAndLearningPolicy.HasLearned(actor.UniqueId, target.UniqueId, confidence))
                    confidence = 0f;
                if (!attack && context.Ability?.Blueprint?.SpellResistance == true)
                    weight *= memory.ResistanceWeight(confidence);
            }

            if (melee && distance > context.ActionRangeWithCorpulence)
            {
                int opportunities = CountOpportunityAttacks(context, target, diving);
                weight *= RiskAndLearningPolicy.ApproachWeight(distance - context.ActionRangeWithCorpulence, opportunities);
            }

            var evidence = new TargetCombatEvidence
            {
                KnownImmune = confidence > 0f && memory != null && (attack ? memory.PhysicalBlocked : IsResisted(context, memory)),
                UncounteredConcealment = attack && UnitPartConcealment.Calculate(actor, target, true) != Concealment.None,
                MirrorImagesRemaining = attack && !actor.State.HasConditionAndItWorksOnTarget(UnitCondition.TrueSeeing, target)
                    ? (target.Get<UnitPartMirrorImage>()?.MechanicsImages.Count ?? 0) : 0,
                HpRatio = (float)target.Descriptor.HPLeft / Math.Max(1, target.Stats.HitPoints.ModifiedValue),
                ObservedAcKnown = attack && memory?.HasAttackSample == true,
                ObservedHitChance = 0.5f + ((memory?.ExpectedHitChance ?? 0.5f) - 0.5f) * confidence,
                LowAcSquishyCaster = diving
            };
            weight *= RiskAndLearningPolicy.EvaluateTargetMultiplier(evidence, summon);

            var locked = RtwpEnemyDirector.GetLock(actor.UniqueId);
            if (locked != null && locked.TargetId != target.UniqueId)
            {
                var enemies = context.Enemies;
                for (int i = 0; i < enemies.Count; i++)
                {
                    var info = enemies[i];
                    if (info?.Unit?.UniqueId != locked.TargetId || info.Unit.State.IsDead || info.Unit.State.IsUnconscious)
                        continue;
                    weight *= TargetHysteresisPolicy.CandidateWeight(locked, target.UniqueId, info.Distance,
                        distance, now, Main.Settings.TargetLockSeconds, summon);
                    break;
                }
            }

            return Math.Min(1f, weight / 1.65f) * BossPhaseController.HuntWeight(actor, target, now);
        }

        private static int CountOpportunityAttacks(DecisionContext context, UnitEntityData target, bool diving)
        {
            var actor = context.Unit;
            var start = actor.Position;
            var end = UnityEngine.Vector3.MoveTowards(target.Position, start, context.ActionRangeWithCorpulence);
            int count = 0;
            foreach (var enemy in context.Enemies)
            {
                var defender = enemy?.Unit;
                if (defender == null || defender == target || !defender.CombatState.CanAttackOfOpportunity)
                    continue;
                bool adjacent = actor.CombatState.EngagedBy.Contains(defender);
                if (!adjacent && !diving)
                    continue;
                var hand = defender.GetThreatHand();
                if (hand == null || defender.IsReach(actor, hand, end))
                    continue;
                if (!adjacent)
                {
                    // A straight approach is an estimate. Do not run pathfinding for every target.
                    var pos = defender.Position;
                    float t = FleeGeometry.ClosestFraction((start.x, start.z), (end.x, end.z), (pos.x, pos.z));
                    if (!defender.IsReach(actor, hand, UnityEngine.Vector3.Lerp(start, end, t))
                        || UnitPartConcealment.Calculate(defender, actor) == Concealment.Total)
                        continue;
                }
                if (defender.CombatState.AttackOfOpportunity(actor, simulate: true, disengaging: true))
                    count++;
            }
            return count;
        }

        private static float NativeSpellWeight(DecisionContext context)
        {
            var ability = context.Ability?.Blueprint;
            if (ability == null)
                return 1f;
            if (IsDispel(ability))
                return CustomConsiderations.TargetHeavilyBuffed.Score(context);

            const SpellDescriptor control = SpellDescriptor.Stun | SpellDescriptor.Sleep | SpellDescriptor.Paralysis | SpellDescriptor.Petrified;
            if (context.ActionRadius <= 0f && (ability.SpellDescriptor & control) != 0)
                return CustomConsiderations.AntiRedundantCc.Score(context);
            return 1f;
        }

        internal static bool IsDispel(BlueprintAbility ability)
        {
            var guid = ability?.AssetGuid;
            return guid == s_Dispel || guid == s_GreaterDispel || guid == s_GreaterDispelParent;
        }

        private static bool IsResisted(DecisionContext context, ObservedTargetKnowledge memory)
        {
            var ability = context.Ability?.Blueprint;
            if (ability == null)
                return false;

            if (memory.Resists(context.Ability.GetDeliverBlueprint()))
                return true;

            var desc = ability.SpellDescriptor;
            return ((desc & SpellDescriptor.Fire) != 0 && memory.Resists(DamageEnergyType.Fire))
                || ((desc & SpellDescriptor.Cold) != 0 && memory.Resists(DamageEnergyType.Cold))
                || ((desc & SpellDescriptor.Electricity) != 0 && memory.Resists(DamageEnergyType.Electricity))
                || ((desc & SpellDescriptor.Acid) != 0 && memory.Resists(DamageEnergyType.Acid))
                || ((desc & SpellDescriptor.Sonic) != 0 && memory.Resists(DamageEnergyType.Sonic));
        }
    }
}
