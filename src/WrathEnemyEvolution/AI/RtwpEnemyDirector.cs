using System;
using System.Collections.Generic;
using System.Diagnostics;
using Kingmaker.Blueprints;
using Kingmaker.Blueprints.Classes.Spells;
using Kingmaker.EntitySystem.Entities;
using Kingmaker.UnitLogic;
using Kingmaker.UnitLogic.Abilities.Blueprints;
using Kingmaker.UnitLogic.Commands;
using Kingmaker.UnitLogic.Commands.Base;
using Kingmaker.UnitLogic.Parts;
using WrathEnemyEvolution.Blueprints;
using WrathEnemyEvolution.Core;
using WrathEnemyEvolution.Feedback;
using WrathEnemyEvolution.Perception;

namespace WrathEnemyEvolution.AI
{
    public static class RtwpEnemyDirector
    {
        private enum Order { None, Dive, Dispel, Control, Heal }
        private static readonly BlueprintGuid s_Cure = BlueprintGuid.Parse(VanillaGuids.SpellCureSeriousWoundsCast);
        private static readonly BlueprintGuid s_Heal = BlueprintGuid.Parse(VanillaGuids.SpellHealCast);
        private static readonly BlueprintGuid s_Haste = BlueprintGuid.Parse(VanillaGuids.SpellHaste);
        private static readonly Dictionary<UnitCommand, Order> s_Orders = new Dictionary<UnitCommand, Order>();
        private static RtwpTickSchedule s_Schedule = new RtwpTickSchedule();
        private static double s_CurrentFrameWorkMs;
        private static UnitEntityData s_CurrentActor;
        private static bool s_ScoreActor;
        private static bool s_SharedKnowledge;

        private static readonly Dictionary<string, LockedTargetState> s_TargetLocks =
            new Dictionary<string, LockedTargetState>(StringComparer.Ordinal);

        public static bool BudgetExhausted => s_CurrentFrameWorkMs >= Main.Settings.FrameBudgetMs;

        public static void BeginFrame()
        {
            s_CurrentActor = null;
            var settings = Main.Settings;
            if (!settings.EnableSquadBlackboard)
            {
                s_Orders.Clear();
                SquadBlackboard.Clear();
            }
            if (!settings.EnableT3AiTargeting)
                s_TargetLocks.Clear();
            if (!settings.EnableT3AiTargeting || settings.EnableSquadBlackboard != s_SharedKnowledge)
                EnemyKnowledgeStore.Clear();
            s_SharedKnowledge = settings.EnableSquadBlackboard;
            if (!settings.EnableCasterTacticalFlee)
                RtwpTacticalOverrides.Clear();
            if (s_CurrentFrameWorkMs > 0.0)
                PerfDiagnostics.RecordFrameDurationMs(s_CurrentFrameWorkMs);
            s_CurrentFrameWorkMs = 0.0;
            s_Schedule.Advance();
            PerfDiagnostics.DeferredUnitCount = s_Schedule.DeferredCount;
            PerfDiagnostics.ActiveEnemyCount = s_Schedule.ActiveCount;
        }

        public static void ResetCombatState()
        {
            s_CurrentActor = null;
            s_TargetLocks.Clear();
            s_Orders.Clear();
            s_Schedule = new RtwpTickSchedule();
            s_CurrentFrameWorkMs = 0;
            PerfDiagnostics.DeferredUnitCount = 0;
            PerfDiagnostics.ActiveEnemyCount = 0;
        }

        public static void ChargeTime(long startTimestamp)
        {
            s_CurrentFrameWorkMs += (Stopwatch.GetTimestamp() - startTimestamp) * 1000.0 / Stopwatch.Frequency;
        }

        public static bool ShouldScore(UnitEntityData actor)
        {
            // Decide once per actor so crossing the budget mid-search cannot bias
            // untouched candidates toward higher unadjusted vanilla scores.
            if (actor != s_CurrentActor)
            {
                s_CurrentActor = actor;
                s_ScoreActor = !BudgetExhausted;
            }
            return s_ScoreActor;
        }

        public static bool ShouldAllowTickNow(UnitEntityData unit)
        {
            return s_Schedule.Allow(unit.UniqueId, unit.Commands.HasAiCommand(), BudgetExhausted);
        }

        public static LockedTargetState GetLock(string actorId)
        {
            return !string.IsNullOrEmpty(actorId) && s_TargetLocks.TryGetValue(actorId, out var state) ? state : null;
        }

        public static bool IsBacklineDive(UnitEntityData actor, UnitEntityData target, float distance)
        {
            return distance > 4f && actor.Body.PrimaryHand.MaybeWeapon?.Blueprint.IsRanged != true
                && target.Get<UnitPartSummonedMonster>() == null
                && target.Descriptor.Progression.GetMaxClass()?.Spellbook != null
                && target.Stats.AC.ModifiedValue <= actor.Stats.BaseAttackBonus.ModifiedValue + 14;
        }

        public static bool CanDive(UnitEntityData actor, UnitEntityData target, int cap)
        {
            int divers = 0;
            foreach (var entry in s_Orders)
            {
                if (entry.Value == Order.Dive && IsAnotherAllyCommitted(entry.Key, actor, target))
                    divers++;
            }
            return TargetHysteresisPolicy.CanAssignBacklineDiver(divers, cap, false);
        }

        private static bool IsAnotherAllyCommitted(UnitCommand command, UnitEntityData actor, UnitEntityData target)
        {
            var ally = command.Executor;
            return ally != null && ally != actor && command.Target?.Unit == target && !command.IsFinished && !command.IsActed
                && actor.Group != null && !actor.Group.IsFake && !actor.Group.IsPlayerParty
                && ally.Group == actor.Group && ally.IsInCombat && ally.State.CanAct && EnemyScope.IsEnemy(ally)
                && ally.Commands.Contains(command);
        }

        private static Order SpellOrder(BlueprintAbility ability)
        {
            if (ability == null || ability.AssetGuid == s_Haste || ability.AssetGuid == TacticalFeaturePacks.RemoveParalysis)
                return Order.None;
            if (ability.AssetGuid == s_Cure || ability.AssetGuid == s_Heal)
                return Order.Heal;
            if (ability.AoERadius.Value > 0 || ability.CanTargetPoint)
                return Order.None;
            if (NativeScoreAugmentPatch.IsDispel(ability))
                return Order.Dispel;
            const SpellDescriptor control = SpellDescriptor.Stun | SpellDescriptor.Sleep | SpellDescriptor.Paralysis | SpellDescriptor.Petrified;
            if ((ability.SpellDescriptor & control) != 0)
                return Order.Control;
            if ((ability.SpellDescriptor & (SpellDescriptor.Cure | SpellDescriptor.RestoreHP)) != 0)
                return Order.Heal;
            return Order.None;
        }

        internal static bool HasPendingSpell(UnitEntityData actor, UnitEntityData target, BlueprintAbility ability)
        {
            if (!Main.Settings.EnableSquadBlackboard || s_Orders.Count == 0 || ability == null || !ShouldScore(actor))
                return false;
            var order = SpellOrder(ability);
            if (order != Order.None)
                foreach (var entry in s_Orders)
                    if (entry.Value == order && IsAnotherAllyCommitted(entry.Key, actor, target))
                        return true;
            return false;
        }

        private static bool IsWeaponAttack(UnitCommand command)
        {
            return command is UnitAttack || (command is UnitUseAbility cast && cast.Ability?.Blueprint?.Range == AbilityRange.Weapon);
        }

        public static void ReleaseCommand(UnitCommand command)
        {
            if (command != null && s_Orders.Count > 0)
                s_Orders.Remove(command);
        }

        public static void ObserveCommand(UnitCommand command)
        {
            var actor = command.Executor;
            var target = command.Target?.Unit;
            if (target == null)
                return;

            if (Main.Settings.EnableSquadBlackboard && command is UnitUseAbility cast)
            {
                var order = SpellOrder(cast.Ability?.Blueprint);
                if (order != Order.None)
                    s_Orders[command] = order;
            }
            if (!target.IsPlayerFaction)
                return;

            float distance = actor.DistanceTo(target);
            bool diving = IsWeaponAttack(command) && IsBacklineDive(actor, target, distance);
            if (diving && Main.Settings.EnableSquadBlackboard)
                s_Orders[command] = Order.Dive;
            if (!Main.Settings.EnableT3AiTargeting)
                return;

            float now = Main.CombatSeconds;
            var previous = GetLock(actor.UniqueId);
            if (previous?.TargetId == target.UniqueId && now >= previous.LockedAtSeconds
                && now - previous.LockedAtSeconds < Main.Settings.TargetLockSeconds)
                return;
            s_TargetLocks[actor.UniqueId] = new LockedTargetState(target.UniqueId,
                now, TargetHysteresisPolicy.ClassifyDistanceBand(distance));
            if (diving)
            {
                CombatFeedback.ShowBark(actor, $"绕后！目标是{target.CharacterName}", $"Flank {target.CharacterName}!", 2f);
                CombatFeedback.LogBriefing($"[绕后] {actor.CharacterName} 正冲向 {target.CharacterName}。",
                    $"[Flank] {actor.CharacterName} is closing on {target.CharacterName}.");
            }
        }
    }
}
