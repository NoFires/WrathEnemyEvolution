using System;
using Kingmaker.AI;
using Kingmaker.AI.Blueprints.Considerations;
using Kingmaker.Blueprints;
using Kingmaker.Blueprints.Classes;
using Kingmaker.Blueprints.JsonSystem;
using Kingmaker.Designers;
using Kingmaker.EntitySystem.Entities;
using Kingmaker.EntitySystem.Stats;
using Kingmaker.UnitLogic;
using Kingmaker.UnitLogic.Abilities;
using Kingmaker.UnitLogic.Abilities.Components;
using Kingmaker.Utility;
using TurnBased.Controllers;
using UnityEngine;
using WrathEnemyEvolution.Blueprints;
using WrathEnemyEvolution.Core;
using WrathEnemyEvolution.Perception;

namespace WrathEnemyEvolution.AI
{
    [TypeId("7b6e14c8f29a4d519a01b3c2d4e5f001")]
    public sealed class TacticalPackGateConsideration : Consideration
    {
        public bool RequireHighTierMetamagic;

        public override float Score(DecisionContext context)
        {
            var settings = Main.Settings;
            if (!Main.IsEnabled || !settings.EnableT2ActionPacks || !EnemyScope.CanChooseActions(context?.Unit))
                return 0f;

            var gate = PartyPowerSampler.CurrentSafetyGate;
            if (gate == null || !gate.AllowT2ActionPacks)
                return 0f;

            if (RequireHighTierMetamagic && (!gate.AllowHighTierMetamagic || !settings.EnableTacticalMetamagic))
                return 0f;

            return TacticalFeaturePacks.CanUse(context.Unit, context.Ability?.Blueprint, RequireHighTierMetamagic) ? 1f : 0f;
        }
    }

    [TypeId("7b6e14c8f29a4d519a01b3c2d4e5f002")]
    public sealed class TargetBuffCountConsideration : Consideration
    {
        public int MinBuffs = 2;
        public int OptimalBuffs = 8;

        public override float Score(DecisionContext context)
        {
            var target = context?.Target?.Unit;
            if (target?.Buffs == null)
                return 0f;

            int activeBuffs = SquadBlackboard.CountDispellableBuffs(target);
            if (activeBuffs == 0)
                return 0f;
            if (!CustomConsiderations.SmartScoring(context))
                return 1f;

            if (activeBuffs < MinBuffs)
                return 0.05f;

            if (OptimalBuffs <= MinBuffs)
                return 1f;

            float ratio = (float)(activeBuffs - MinBuffs) / (OptimalBuffs - MinBuffs);
            if (ratio > 1f) ratio = 1f;
            return 0.55f + 0.45f * ratio;
        }
    }

    [TypeId("7b6e14c8f29a4d519a01b3c2d4e5f003")]
    public sealed class TargetWeakSaveConsideration : Consideration
    {
        public SavingThrowType SaveType = SavingThrowType.Will;

        public override float Score(DecisionContext context)
        {
            var target = context?.Target?.Unit;
            if (!CustomConsiderations.SmartScoring(context) || target?.Descriptor == null)
                return 1f;

            int intelligence = context.Unit.Stats.Intelligence.ModifiedValue;
            if (Main.Settings.EnableT3AiTargeting)
            {
                var memory = EnemyKnowledgeStore.Recall(context.Unit, target);
                if (memory?.LearnedSave(SaveType, context.Unit, target) is int bonus
                    && context.Action.GetAbilityParams(context)?.DC is int dc && dc > 0)
                    return RiskAndLearningPolicy.SaveScore(dc, bonus);
            }
            if (intelligence < 10)
                return 1f;

            BlueprintCharacterClass maxClass = target.Descriptor.Progression.GetMaxClass();
            if (maxClass == null)
                return 1f;

            BlueprintStatProgression saveProg = null;
            switch (SaveType)
            {
                case SavingThrowType.Fortitude:
                    saveProg = maxClass.FortitudeSave;
                    break;
                case SavingThrowType.Reflex:
                    saveProg = maxClass.ReflexSave;
                    break;
                case SavingThrowType.Will:
                    saveProg = maxClass.WillSave;
                    break;
            }

            if (saveProg == null)
                return 1f;

            // Low save progression at level 1 == 0 bonus -> target is weak on this save.
            return saveProg.GetBonus(1) == 0 ? RiskAndLearningPolicy.WeakSaveEstimate : RiskAndLearningPolicy.StrongSaveEstimate;
        }
    }

    [TypeId("7b6e14c8f29a4d519a01b3c2d4e5f004")]
    public sealed class AoEClusterDensityConsideration : Consideration
    {
        public float RadiusMeters = 6.5f;
        public int MinTargets = 2;
        public bool AvoidFriendlyFire = true;

        public override float Score(DecisionContext context)
        {
            var actor = context?.Unit;
            var anchor = context?.Target?.Unit;
            if (actor == null || anchor == null)
                return 0f;

            if (!CustomConsiderations.SmartScoring(context))
                return 1f;
            var ability = context.Ability;
            var projectile = ability?.Blueprint.GetComponent<AbilityDeliverProjectile>();
            var area = ability?.Blueprint.GetComponent<AbilityTargetsAround>();
            float radius = context.ActionRadius > 0f ? context.ActionRadius : RadiusMeters;
            var launch = actor.EyePosition;
            var direction = Vector2.zero;
            if (projectile?.IsPierceOrCone == true)
            {
                var aim = (anchor.Position - actor.Position).normalized;
                launch += aim * actor.Corpulence;
                direction = new Vector2(aim.x, aim.z);
                if (direction.sqrMagnitude < 0.0001f)
                    return 0f;
                radius = ability.GetDeliverBlueprint().GetRange(ability.HasMetamagic(Metamagic.Reach), ability).Meters;
            }

            // Use the game's projectile footprint without allocating an execution context per target.
            bool Hits(UnitEntityData unit)
            {
                if (unit == null || unit.State.IsDead)
                    return false;
                if (projectile?.IsPierceOrCone != true)
                    return unit.IsUnitInRange(anchor.Position, radius);
                if (unit == actor)
                    return false;
                return projectile.Type == AbilityProjectileType.Line
                    ? projectile.WouldTargetPointLine(unit.EyePosition, unit.Corpulence, launch, direction, radius)
                    : projectile.WouldTargetPointCone(launch, unit.EyePosition, unit.Corpulence, direction, radius);
            }

            bool friendlyFire = false;
            if (AvoidFriendlyFire && area?.Targets != Kingmaker.UnitLogic.Abilities.Components.TargetType.Enemy)
            {
                foreach (var ally in context.Group)
                    if (Hits(ally?.Unit))
                    {
                        friendlyFire = true;
                        break;
                    }
            }
            int targets = 0;
            if (!friendlyFire)
                foreach (var enemy in context.Enemies)
                    if (Hits(enemy?.Unit))
                        targets++;

            return RiskAndLearningPolicy.AreaScore(targets, MinTargets, friendlyFire);
        }
    }

    [TypeId("7b6e14c8f29a4d519a01b3c2d4e5f005")]
    public sealed class AntiRedundantCcConsideration : Consideration
    {
        public override float Score(DecisionContext context)
        {
            var target = context?.Target?.Unit;
            if (!CustomConsiderations.SmartScoring(context) || target?.Descriptor?.State == null)
                return 1f;

            var state = target.Descriptor.State;
            if (state.IsHelpless
                || state.HasCondition(UnitCondition.Paralyzed)
                || state.HasCondition(UnitCondition.Stunned)
                || state.HasCondition(UnitCondition.Sleeping)
                || state.HasCondition(UnitCondition.Petrified)
                || state.Prone.Active)
            {
                return 0f;
            }

            return 1f;
        }
    }

    [TypeId("7b6e14c8f29a4d519a01b3c2d4e5f006")]
    public sealed class InjuredAllyConsideration : Consideration
    {
        public override float Score(DecisionContext context)
        {
            var ally = context?.Target?.Unit;
            if (!EnemyScope.IsEnemy(ally) || ally.Descriptor.IsUndead || !context.Unit.IsAlly(ally) || ally.State.IsDead)
                return 0f;
            if (!CombatController.IsInTurnBasedCombat() && RtwpEnemyDirector.HasPendingSpell(context.Unit, ally, context.Ability?.Blueprint))
                return 0f;
            float hp = (float)ally.Descriptor.HPLeft / Math.Max(1, ally.Stats.HitPoints.ModifiedValue);
            if (hp >= 0.75f)
                return 0f;
            if (!CustomConsiderations.SmartScoring(context))
                return hp < 0.5f ? 1f : 0f;
            return Math.Min(1f, 1f - hp + (SquadBlackboard.IsCommander(ally) ? 0.3f : 0.1f));
        }
    }

    public static class CustomConsiderations
    {
        internal static bool SmartScoring(DecisionContext context) => Main.IsEnabled && Main.Settings.EnableSmartScoring
            && context?.Unit != null && !CombatController.IsInTurnBasedCombat()
            && PartyPowerSampler.CurrentSafetyGate.Phase == SafetyGatePhase.ActiveFull
            && RtwpEnemyDirector.ShouldScore(context.Unit);
        public static TacticalPackGateConsideration PackGateStandard { get; private set; }
        public static TacticalPackGateConsideration PackGateHighTierSwift { get; private set; }
        public static TargetBuffCountConsideration TargetHeavilyBuffed { get; private set; }
        public static TargetWeakSaveConsideration TargetWeakFort { get; private set; }
        public static TargetWeakSaveConsideration TargetWeakRef { get; private set; }
        public static TargetWeakSaveConsideration TargetWeakWill { get; private set; }
        public static AoEClusterDensityConsideration AoEClusterEnemy { get; private set; }
        public static AoEClusterDensityConsideration AoEClusterEnemySafe { get; private set; }
        public static InjuredAllyConsideration InjuredAlly { get; private set; }
        public static AntiRedundantCcConsideration AntiRedundantCc { get; private set; }

        public static void EnsureCreated()
        {
            if (PackGateStandard != null)
                return;

            PackGateStandard = Create<TacticalPackGateConsideration>("WEE_Cons_PackGateStd", c => c.RequireHighTierMetamagic = false);
            PackGateHighTierSwift = Create<TacticalPackGateConsideration>("WEE_Cons_PackGateSwift", c => c.RequireHighTierMetamagic = true);
            TargetHeavilyBuffed = Create<TargetBuffCountConsideration>("WEE_Cons_BuffCount", c =>
            {
                c.MinBuffs = 2;
                c.OptimalBuffs = 8;
            });
            TargetWeakFort = Create<TargetWeakSaveConsideration>("WEE_Cons_WeakFort", c => c.SaveType = SavingThrowType.Fortitude);
            TargetWeakRef = Create<TargetWeakSaveConsideration>("WEE_Cons_WeakRef", c => c.SaveType = SavingThrowType.Reflex);
            TargetWeakWill = Create<TargetWeakSaveConsideration>("WEE_Cons_WeakWill", c => c.SaveType = SavingThrowType.Will);
            AoEClusterEnemy = Create<AoEClusterDensityConsideration>("WEE_Cons_AoECluster", c =>
            {
                c.RadiusMeters = 6.5f;
                c.MinTargets = 2;
                c.AvoidFriendlyFire = true;
            });
            AntiRedundantCc = Create<AntiRedundantCcConsideration>("WEE_Cons_AntiRedundantCc");
            AoEClusterEnemySafe = Create<AoEClusterDensityConsideration>("WEE_Cons_AoEEnemySafe", c => c.AvoidFriendlyFire = false);
            InjuredAlly = Create<InjuredAllyConsideration>("WEE_Cons_InjuredAlly");
        }

        private static T Create<T>(string name, Action<T> configure = null) where T : Consideration, new()
        {
            var instance = new T
            {
                name = name,
                AssetGuid = BlueprintRegistry.MakeDeterministicGuid(name)
            };
            configure?.Invoke(instance);
            instance.OnEnable();
            BlueprintRegistry.RegisterBlueprint(instance);
            return instance;
        }
    }
}
