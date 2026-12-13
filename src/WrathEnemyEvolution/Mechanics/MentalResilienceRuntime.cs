using System.Collections.Generic;
using Kingmaker.Blueprints.Classes.Spells;
using Kingmaker;
using Kingmaker.EntitySystem.Entities;
using Kingmaker.GameModes;
using Kingmaker.RuleSystem;
using Kingmaker.RuleSystem.Rules;
using Kingmaker.RuleSystem.Rules.Damage;
using Kingmaker.UnitLogic.Abilities;
using Kingmaker.UnitLogic.Buffs;
using Kingmaker.UnitLogic.Mechanics.Actions;
using Kingmaker.Utility;
using WrathEnemyEvolution.Blueprints;
using WrathEnemyEvolution.Core;
using WrathEnemyEvolution.Feedback;

namespace WrathEnemyEvolution.Mechanics
{
    /// <summary>
    /// Implements P0-1 High-Power Tier Mental Resilience:
    /// Elites/Bosses in high-power configs get 1 consumable stack that downgrades the FIRST
    /// lethal instant-death or hard-CC save failure into heavy psychic damage + 1-round Staggered.
    /// Subsequent instant-death/CC spells land normally.
    /// </summary>
    public static class MentalResilienceRuntime
    {
        private const SpellDescriptor HardControlMask =
            SpellDescriptor.Paralysis
            | SpellDescriptor.Stun
            | SpellDescriptor.Petrified
            | SpellDescriptor.Fear
            | SpellDescriptor.Frightened
            | SpellDescriptor.Compulsion
            | SpellDescriptor.Charm
            | SpellDescriptor.Sleep
            | SpellDescriptor.Confusion;

        private static readonly Dictionary<UnitEntityData, Buff> s_Charges = new Dictionary<UnitEntityData, Buff>();
        private static readonly PersistentSaveGuard s_Rerolls = new PersistentSaveGuard();

        private static bool IsRemovable(Buff buff) =>
            buff != null && buff.IsAttached && !buff.IsDisposed && buff.Owner?.Unit?.IsDisposed == false;

        public static void Clear()
        {
            s_Rerolls.Clear();
            foreach (var charge in s_Charges.Values)
                if (IsRemovable(charge))
                    charge.Remove();
            s_Charges.Clear();
        }

        public static void Remove(UnitEntityData unit)
        {
            if (!s_Charges.TryGetValue(unit, out var charge))
                return;
            s_Charges.Remove(unit);
            if (IsRemovable(charge))
                charge.Remove();
        }

        public static void GrantStack(UnitEntityData unit, int stacks = 1)
        {
            if (!EnemyScope.IsEnemy(unit) || stacks <= 0 || EliteAffixBlueprints.BuffMentalResilience == null
                || BossPhaseController.IsManagedNoScalingBoss(unit) || GetRemainingStacks(unit) != 0)
                return;

            var charge = unit.Buffs?.AddBuff(EliteAffixBlueprints.BuffMentalResilience, unit, duration: null);
            if (charge != null)
                s_Charges[unit] = charge;
        }

        public static int GetRemainingStacks(UnitEntityData unit)
        {
            return unit != null && !unit.IsDisposed && s_Charges.TryGetValue(unit, out var charge)
                && !charge.IsDisposed && charge.IsActive ? 1 : 0;
        }

        internal static bool IsProtectedSave(RuleSavingThrow evt, bool includeDeath)
        {
            var context = evt.Reason?.Context;
            var desc = context?.SpellDescriptor ?? SpellDescriptor.None;
            return MentalResiliencePolicy.ResistsSave((desc & HardControlMask) != 0,
                (desc & SpellDescriptor.Death) != 0, context?.SourceAbility?.AssetGuid.ToString(), includeDeath);
        }

        public static bool TryConsumeOnFailedSave(RuleSavingThrow evt)
        {
            if (!Main.IsEnabled || evt == null || evt.WasAlreadyDead)
                return false;

            var defender = evt.Initiator;
            var context = evt.Reason?.Context;
            // Persistent spells reroll a successful save, including a forced success. Even a natural pass ends the pair.
            bool protectedReroll = s_Rerolls.TryTake(context, defender, (int)evt.Type, evt.DifficultyClassBase, evt.PersistentSpell);
            if (evt.IsPassed || (!protectedReroll && GetRemainingStacks(defender) == 0)
                || !EnemyScope.IsEnemy(defender) || !defender.IsInCombat
                || defender.CutsceneControlledUnit?.GetCurrentlyActive() != null || defender.State.MarkedForDeath
                || defender.State.IsDead || defender.State.ForceKill || defender.State.Features.IsIgnoredByCombat)
                return false;

            var caster = evt.Reason?.Caster ?? context?.MaybeCaster;
            if (caster == null || !caster.IsPlayerFaction || !IsProtectedSave(evt, includeDeath: false))
                return false;

            evt.AutoPass = true;
            if (protectedReroll)
                return true;
            Consume(caster, defender);
            if (!evt.PersistentSpell && context.HasMetamagic(Metamagic.Persistent))
                s_Rerolls.Remember(context, defender, (int)evt.Type, evt.DifficultyClassBase);
            return true;
        }

        // Resolve actual kills here. A death descriptor alone also covers damage-only spells.
        internal static bool TryConsumeKill(ContextActionKill action)
        {
            if (s_Charges.Count == 0 || Game.Instance?.CurrentMode != GameModeType.Default)
                return false;
            var defender = action.Target?.Unit;
            var caster = action.Context?.MaybeCaster;
            if (GetRemainingStacks(defender) == 0 || caster?.IsPlayerFaction != true
                || action.Context.SourceAbility?.IsSpell != true || !EnemyScope.IsEnemy(defender)
                || !defender.IsInCombat || defender.State.IsDead || defender.State.MarkedForDeath || defender.State.ForceKill
                || defender.State.Features.Immortality || defender.State.Features.IsUntargetable || defender.State.Features.IsIgnoredByCombat
                || defender.CutsceneControlledUnit?.GetCurrentlyActive() != null
                || IconicEncounterRegistry.IsKnownBossBlueprint(defender))
                return false;
            return Consume(caster, defender);
        }

        private static bool Consume(UnitEntityData caster, UnitEntityData defender)
        {
            Remove(defender);

            int safeDamage = MentalResiliencePolicy.Backlash(defender.Stats.HitPoints.ModifiedValue, defender.Descriptor.HPLeft);
            if (safeDamage > 0)
            {
                BossPhaseController.ApplyDamage(caster, defender, new DirectDamage(DiceFormula.Zero, safeDamage), safeDamage);
            }

            if (EliteAffixBlueprints.BuffStaggeredBrief != null)
            {
                defender.Buffs?.AddBuff(EliteAffixBlueprints.BuffStaggeredBrief, caster, new Rounds(1).Seconds);
            }

            CombatFeedback.ShowBark(
                defender,
                $"【心智韧性】抵消致命效果 (-{safeDamage} HP + 踉跄)",
                $"Mental Resilience shattered (-{safeDamage} HP + Staggered)",
                3.0f);

            CombatFeedback.LogBriefing(
                $"[心智韧性] {defender.CharacterName} 消耗 1 层心智韧性：免疫本次即死/硬控，转受 {safeDamage} 点精神反噬并陷入 1 轮踉跄！",
                $"[Mental Resilience] {defender.CharacterName} consumed 1 stack: resisted lethal CC/death, took {safeDamage} psychic backlash & Staggered (1r).");

            return true;
        }
    }
}
