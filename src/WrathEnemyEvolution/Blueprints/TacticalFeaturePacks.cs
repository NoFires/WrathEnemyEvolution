using System;
using System.Collections.Generic;
using Kingmaker.AI;
using Kingmaker.AI.Blueprints;
using Kingmaker.Blueprints;
using Kingmaker.Blueprints.Classes;
using Kingmaker.Blueprints.Classes.Spells;
using Kingmaker.Blueprints.JsonSystem;
using Kingmaker.EntitySystem.Entities;
using Kingmaker.UnitLogic;
using Kingmaker.UnitLogic.Abilities;
using Kingmaker.UnitLogic.Abilities.Blueprints;
using Kingmaker.UnitLogic.Buffs.Blueprints;
using Kingmaker.UnitLogic.Commands.Base;
using Kingmaker.UnitLogic.Parts;
using Kingmaker.Utility;
using WrathEnemyEvolution.Core;
using WrathEnemyEvolution.Perception;

namespace WrathEnemyEvolution.Blueprints
{
    // Use the native AI command and cooldowns without granting permanent facts to a shared unit blueprint.
    [TypeId("99c1bae59a0e40f885c705aace6731da")]
    internal sealed class TacticalCastSpell : BlueprintAiCastSpell
    {
        internal bool Quickened;

        public override void InitContext(DecisionContext context)
        {
            var data = context.Action.GetOrCreateData<Data>();
            var unit = context.Unit;
            var fact = unit.Abilities.GetAbility(Ability);
            if (fact?.Active != true || fact.Data.TemporarilyDisabled)
            {
                data.Dispose();
                context.Ability = null;
                return;
            }

            var settings = Main.Settings;
            int? level = null;
            int? modifier = null;
            if (settings.SelectedTier == DifficultyPresetTier.Custom && Ability.IsSpell)
            {
                int clBonus = Math.Min(5, Math.Max(0, settings.CustomClBonus));
                int dcBonus = Math.Min(5, Math.Max(0, settings.CustomDcBonus));
                if (clBonus > 0)
                    level = Math.Max(1, unit.Progression.CharacterLevel) + clBonus;
                if (dcBonus > 0)
                    modifier = unit.Stats.Charisma.Bonus + dcBonus;
            }

            Metamagic magic = 0;
            if (settings.EnableTacticalMetamagic && PartyPowerSampler.CurrentSafetyGate.AllowHighTierMetamagic)
            {
                if (Quickened)
                    magic = Metamagic.Quicken;
                else if (Ability.AssetGuid == TacticalFeaturePacks.ChainLightning && unit.Blueprint.CR >= 13)
                    magic = unit.Blueprint.CR >= 20 && settings.SelectedTier == DifficultyPresetTier.HighPowerMultiMod
                        ? Metamagic.Maximize : Metamagic.Empower;
                magic &= Ability.AvailableMetamagic;
            }
            if (fact.SourceItem != null)
                magic |= fact.Data.MetamagicData?.MetamagicMask ?? 0;

            // An in-flight command may still own the previous AbilityData.
            var spell = data.AbilityData;
            if (spell == null || !ReferenceEquals(spell.Fact, fact) || spell.OverrideCasterLevel != level
                || spell.OverrideCasterModifier != modifier || (spell.MetamagicData?.MetamagicMask ?? 0) != magic)
            {
                spell = new AbilityData(fact) { OverrideCasterLevel = level, OverrideCasterModifier = modifier };
                if (magic != 0)
                {
                    spell.MetamagicData ??= new MetamagicData();
                    spell.MetamagicData.Add(magic);
                }
                data.AbilityData = spell;
            }
            // Share the DC across targets of this decision only. Buffs can change between decisions.
            data.Params = null;
            context.Ability = spell;
        }

        public override bool IsAvailable(DecisionContext context)
        {
            // A missing fact is temporary. IsExpended would remove the action for the rest of combat.
            if (context.Ability == null || !LazyUnitInjectorPatch.CanUseAction(context.Unit, this))
                return false;
            var usage = LazyUnitInjectorPatch.GetUsage(context.Unit, context.Action);
            return usage.Left > 0 && usage.Cooldown == 0 && (!Quickened || (context.Ability.HasMetamagic(Metamagic.Quicken)
                && context.Ability.RuntimeActionType == UnitCommand.CommandType.Swift)) && base.IsAvailable(context);
        }

        public override bool IsTargetValid(DecisionContext context)
        {
            var target = context.Target?.Unit;
            if (target == null || context.Ability == null || !LazyUnitInjectorPatch.CanUseAction(context.Unit, this)
                || !base.IsTargetValid(context)
                || !context.Ability.CanTarget(TargetPointUnderTarget ? new TargetWrapper(target.Position) : (TargetWrapper)target))
                return false;
            if (Ability.AssetGuid != TacticalFeaturePacks.RemoveParalysis)
                return true;

            if (!EnemyScope.IsEnemy(target) || !target.IsInCombat || !context.Unit.IsAlly(target)
                || !target.State.HasCondition(UnitCondition.Paralyzed))
                return false;
            foreach (var buff in target.Buffs)
                if (buff.IsActive && !buff.IsNotDispelable && (buff.Blueprint.SpellDescriptor & SpellDescriptor.Paralysis) != 0)
                    return true;
            return false;
        }
    }

    public static class TacticalFeaturePacks
    {
        internal static readonly BlueprintGuid ChainLightning = BlueprintGuid.Parse(VanillaGuids.SpellChainLightning);
        internal static readonly BlueprintGuid RemoveParalysis = BlueprintGuid.Parse(VanillaGuids.SpellRemoveParalysis);
        private static readonly BlueprintGuid s_MirrorImage = BlueprintGuid.Parse(VanillaGuids.SpellMirrorImage);
        private static readonly BlueprintGuid s_Haste = BlueprintGuid.Parse(VanillaGuids.SpellHaste);
        private static BlueprintBuff s_MirrorImageBuff;
        private static BlueprintBuff s_HasteBuff;
        private static readonly BlueprintGuid s_TrueStrike = BlueprintGuid.Parse(VanillaGuids.SpellTrueStrike);
        private static readonly BlueprintGuid s_SenseVitals = BlueprintGuid.Parse(VanillaGuids.SpellSenseVitals);
        private static BlueprintBuff s_TrueStrikeBuff;
        private static BlueprintBuff s_SenseVitalsBuff;
        private static readonly Dictionary<(RoleArchetype, CrBand), BlueprintAiCastSpell[]> s_Packs =
            new Dictionary<(RoleArchetype, CrBand), BlueprintAiCastSpell[]>();

        public static void EnsureCreated()
        {
            s_MirrorImageBuff = ResourcesLibrary.TryGetBlueprint<BlueprintBuff>(VanillaGuids.BuffMirrorImage);
            s_HasteBuff = ResourcesLibrary.TryGetBlueprint<BlueprintBuff>(VanillaGuids.BuffHaste);
            s_TrueStrikeBuff = ResourcesLibrary.TryGetBlueprint<BlueprintBuff>(VanillaGuids.BuffTrueStrike);
            s_SenseVitalsBuff = ResourcesLibrary.TryGetBlueprint<BlueprintBuff>(VanillaGuids.BuffSenseVitals);
            foreach (RoleArchetype role in Enum.GetValues(typeof(RoleArchetype)))
            {
                foreach (CrBand band in Enum.GetValues(typeof(CrBand)))
                {
                    var actions = new List<BlueprintAiCastSpell>();
                    foreach (var tactic in TacticalLoadout.Get(role, band))
                    {
                        var action = WorldCrawlPortedActions.Get(tactic);
                        if (action != null)
                            actions.Add(action);
                    }
                    s_Packs[(role, band)] = actions.ToArray();
                }
            }

            // Old saves can reference these feature IDs. Leave them inert, especially the old AutoMetamagic.
            foreach (string role in new[] { "Arcane", "Divine", "Vanguard", "Commander" })
            foreach (string band in new[] { "Mid", "High", "Mythic" })
            {
                string name = $"WEE_Pack_{role}_{band}";
                var legacy = new BlueprintFeature
                {
                    name = name,
                    AssetGuid = BlueprintRegistry.MakeDeterministicGuid(name),
                    HideInUI = true,
                    HideInCharacterSheetAndLevelUp = true,
                    Ranks = 1,
                    ComponentsArray = Array.Empty<BlueprintComponent>()
                };
                legacy.OnEnable();
                BlueprintRegistry.RegisterBlueprint(legacy);
            }
        }

        public static bool CanUse(UnitEntityData unit, BlueprintAbility ability, bool swift)
        {
            if (ability == null || !unit.IsInCombat || !LazyUnitInjectorPatch.IsActive(unit))
                return false;
            if (swift && (!PartyPowerSampler.CurrentSafetyGate.AllowHighTierMetamagic || !Main.Settings.EnableTacticalMetamagic))
                return false;
            if (ability.AssetGuid == s_TrueStrike)
                return s_TrueStrikeBuff != null && !unit.HasFact(s_TrueStrikeBuff);
            if (ability.AssetGuid == s_SenseVitals)
                return s_SenseVitalsBuff != null && !unit.HasFact(s_SenseVitalsBuff);
            if (ability.AssetGuid == s_MirrorImage)
                return unit.CombatState.EngagedBy.Count > 0 && s_MirrorImageBuff != null
                    && !unit.HasFact(s_MirrorImageBuff) && (unit.Get<UnitPartMirrorImage>()?.MechanicsImages.Count ?? 0) == 0;
            if (ability.AssetGuid == s_Haste)
                return HasRallyTargets(unit);
            return true;
        }

        private static bool HasRallyTargets(UnitEntityData unit)
        {
            if (s_HasteBuff == null || unit.CombatState.EngagedBy.Count > 0)
                return false;
            int targets = 0;
            for (int i = 0; i < unit.Group.Count; i++)
            {
                var ally = unit.Group[i];
                if (ally == unit || !EnemyScope.IsEnemy(ally) || !ally.IsInCombat || ally.State.IsDead
                    || !unit.IsAlly(ally) || ally.HasFact(s_HasteBuff) || (ally.Position - unit.Position).sqrMagnitude > 9.144f * 9.144f)
                    continue;
                if (++targets >= 2)
                    return true;
            }
            return false;
        }

        public static IReadOnlyList<BlueprintAiCastSpell> Get(RoleArchetype role, CrBand band) => s_Packs[(role, band)];
    }
}
