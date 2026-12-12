using System;
using System.Collections.Generic;
using System.Linq;
using Kingmaker;
using Kingmaker.AI;
using Kingmaker.AI.Blueprints;
using Kingmaker.Blueprints;
using Kingmaker.EntitySystem.Entities;
using Kingmaker.UnitLogic;
using Kingmaker.UnitLogic.Abilities.Blueprints;
using Kingmaker.UnitLogic.Commands;
using Kingmaker.UnitLogic.Commands.Base;
using Kingmaker.UnitLogic.Parts;
using Kingmaker.View;
using UnityEngine;
using WrathEnemyEvolution.Blueprints;
using WrathEnemyEvolution.Core;
using WrathEnemyEvolution.Perception;

namespace WrathEnemyEvolution.AI
{
    /// <summary>
    /// T3-D Caster tactical retreat with P1-1 AoO Death-Risk Gate (blocks walking flee when
    /// >=2 threatening melee enemies are adjacent without concealment/invisibility/mirror images)
    /// and anti-aggro filtering so fleeing units do not run into unengaged nearby allies.
    /// </summary>
    public static class RtwpTacticalOverrides
    {
        private const float StepLengthMeters = 7.0f;
        private const float UnengagedSearchRadiusMeters = 26.0f;
        private static readonly BlueprintGuid s_MirrorImage = BlueprintGuid.Parse(VanillaGuids.SpellMirrorImage);

        private static readonly Dictionary<string, float> s_NextAttempt =
            new Dictionary<string, float>(StringComparer.Ordinal);

        public static void Clear()
        {
            s_NextAttempt.Clear();
        }

        public static bool TryExecuteCasterFlee(UnitEntityData unit)
        {
            if (!Main.IsEnabled || !Main.Settings.EnableCasterTacticalFlee || !EnemyScope.IsEnemy(unit)
                || Game.Instance.IsPaused || !unit.CombatState.CanActInCombat || unit.CombatState.EngagedBy.Count == 0)
                return false;

            var gate = PartyPowerSampler.CurrentSafetyGate;
            if (gate == null || gate.Phase != SafetyGatePhase.ActiveFull)
                return false;

            if (!IsCasterOrRanged(unit))
                return false;

            if (!RtwpCommandSafety.IsUnitSafeForOverride(unit))
                return false;

            float now = Main.CombatSeconds;
            if (s_NextAttempt.TryGetValue(unit.UniqueId, out float next) && now < next)
                return false;

            if (RtwpCommandSafety.CheckConflict(unit, ActionSlot.Move, requestedIsAnimated: false) != SlotConflict.None
                || unit.Commands.Swift != null || unit.Commands.Free != null || unit.Commands.GroupCommand != null)
                return false;

            // A blocked route should not request nine navmesh traces every frame.
            s_NextAttempt[unit.UniqueId] = now + 0.75f;
            var threats = new List<(float x, float z)>();
            int opportunities = 0;
            foreach (var enemy in unit.CombatState.EngagedBy)
            {
                if (enemy?.IsPlayerFaction != true || !enemy.State.CanAct)
                    continue;
                threats.Add((enemy.Position.x, enemy.Position.z));
                if (enemy.CombatState.AttackOfOpportunity(unit, simulate: true, disengaging: true))
                    opportunities++;
            }

            if (threats.Count == 0)
                return false;

            if (TrySwiftProtection(unit))
                return true;

            if (!unit.State.CanMove || unit.CombatState.HasCooldownForCommand(UnitCommand.CommandType.Move))
                return false;

            bool hasHighDefense =
                unit.Descriptor.State.HasCondition(UnitCondition.Invisible)
                || unit.Descriptor.State.HasCondition(UnitCondition.GreaterInvisibility)
                || (unit.Get<UnitPartMirrorImage>()?.MechanicsImages.Count ?? 0) >= 2;

            // P1-1: Forbid walking flee when surrounded by >=2 melee threats (prevents Outflank crit chains)
            if (FleeGeometry.EvaluateAoOFleeRisk(opportunities, hasHighDefense))
                return false;

            var anchor = FleeGeometry.ComputeCentroid(threats);
            var selfXZ = (unit.Position.x, unit.Position.z);
            var facingXZ = (unit.OrientationDirection.x, unit.OrientationDirection.z);
            float currentDist = float.MaxValue;
            foreach (var threat in threats)
                currentDist = Math.Min(currentDist, DistanceXZ(selfXZ, threat));

            var away = FleeGeometry.ComputeAwayDirection(selfXZ, anchor, facingXZ);
            var rawCandidates = FleeGeometry.GenerateCandidates(selfXZ, away, StepLengthMeters);
            var clampedXZ = new List<(float x, float z)>(rawCandidates.Count);
            var clamped3 = new List<Vector3>(rawCandidates.Count);

            for (int i = 0; i < rawCandidates.Count; i++)
            {
                var c = rawCandidates[i];
                var end = new Vector3(c.x, unit.Position.y, c.z);
                Vector3 hit = ObstacleAnalyzer.TraceAlongNavmesh(unit.Position, end);
                if (float.IsNaN(hit.y) || float.IsInfinity(hit.y) || (hit - unit.Position).sqrMagnitude > 81f)
                    continue;
                clampedXZ.Add((hit.x, hit.z));
                clamped3.Add(hit);
            }

            var unengagedAllies = CollectUnengagedAllyPositions(unit);
            int picked = FleeGeometry.PickSafestDestination(anchor, clampedXZ, unengagedAllies, currentDist, threats: threats, origin: selfXZ);
            if (picked < 0)
                return false;

            var moveCmd = new UnitMoveTo(clamped3[picked], 1.0f);
            if (RtwpCommandSafety.RunVerified(unit, moveCmd))
            {
                s_NextAttempt[unit.UniqueId] = now + Math.Max(6f, Math.Min(10f, Main.Settings.FleeCooldownSeconds));
                Main.LogDebug($"Caster flee executed for {unit.CharacterName} (threats={threats.Count}, dist={currentDist:F1}m)");
                return true;
            }

            return false;
        }

        private static bool TrySwiftProtection(UnitEntityData unit)
        {
            if (unit.CombatState.HasCooldownForCommand(UnitCommand.CommandType.Swift))
                return false;

            foreach (var action in unit.Brain.AvailableActions)
            {
                if (!(action.Blueprint is BlueprintAiCastSpell spell) || !action.UseCommand
                    || spell.Ability == null
                    || (spell.Ability.AssetGuid != s_MirrorImage && spell.Ability.EffectOnAlly != AbilityEffectOnUnit.Helpful)
                    || !spell.Ability.CanTargetSelf || spell.Ability.CanTargetPoint || spell.ForceTargetEnemy)
                    continue;

                // Keep native charge, cooldown, targeting and per-action restrictions.
                var context = new DecisionContext();
                try
                {
                    context.InitUnit(unit);
                    context.InitAction(action);
                    if (context.Ability?.RuntimeActionType != UnitCommand.CommandType.Swift
                        || (context.Ability.Fact?.Active != true && context.Ability.Spellbook == null && !context.Ability.WasSubstituted)
                        || context.Ability.TemporarilyDisabled
                        || !context.Ability.CanTarget(unit))
                        continue;
                    action.ScoreActor(context, null);
                    if (context.CurrentScore <= 0m)
                        continue;
                    context.Target = context.Self[0];
                    action.ScoreTarget(context, null);
                    if (context.CurrentScore < 0.1m || !(action.CreateCommand(context, unit) is UnitUseAbility cast)
                        || cast.Type != UnitCommand.CommandType.Swift)
                        continue;
                    cast.AiAction = action;
                    action.ApplyAction();
                    return RtwpCommandSafety.RunVerified(unit, cast);
                }
                finally
                {
                    context.ReleaseUnit();
                    context.ReleaseGroup();
                }
            }
            return false;
        }

        private static bool IsCasterOrRanged(UnitEntityData unit)
        {
            if (unit.Descriptor.Spellbooks.Any())
                return true;

            var primary = unit.Body?.PrimaryHand?.MaybeWeapon;
            return primary != null && primary.Blueprint.IsRanged;
        }

        private static List<(float x, float z)> CollectUnengagedAllyPositions(UnitEntityData self)
        {
            var list = new List<(float x, float z)>();
            var allUnits = Game.Instance?.State?.Units;
            if (allUnits == null)
                return list;

            float maxSqr = UnengagedSearchRadiusMeters * UnengagedSearchRadiusMeters;
            foreach (var other in allUnits)
            {
                if (other == null || other == self || other.IsPlayerFaction || other.IsInCombat || other.Descriptor.State.IsDead || !self.IsAlly(other))
                    continue;
                if ((other.Position - self.Position).sqrMagnitude <= maxSqr)
                    list.Add((other.Position.x, other.Position.z));
            }
            return list;
        }

        private static float DistanceXZ((float x, float z) a, (float x, float z) b)
        {
            float dx = a.x - b.x;
            float dz = a.z - b.z;
            return (float)Math.Sqrt(dx * dx + dz * dz);
        }
    }
}
