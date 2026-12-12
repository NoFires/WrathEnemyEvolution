using System.Collections.Generic;
using Kingmaker.EntitySystem.Entities;
using Kingmaker.EntitySystem.Stats;
using Kingmaker.Enums.Damage;
using Kingmaker.UnitLogic.Abilities.Blueprints;
using WrathEnemyEvolution.Core;

namespace WrathEnemyEvolution.Perception
{
    public sealed class ObservedTargetKnowledge : CombatObservations
    {
        private readonly HashSet<DamageEnergyType> m_Immune = new HashSet<DamageEnergyType>();
        private HashSet<BlueprintAbility> m_ImmuneSpells;
        private readonly Dictionary<SavingThrowType, (int bonus, int count)> m_Saves = new();

        public void RecordEnergy(DamageEnergyType type, bool immune)
        {
            if (immune)
                m_Immune.Add(type);
            else
                m_Immune.Remove(type);
            TotalObservations++;
        }

        public bool Resists(DamageEnergyType type) => m_Immune.Contains(type);

        public void RecordSpellImmunity(BlueprintAbility ability, bool immune)
        {
            if (ability == null)
                return;
            if (immune)
            {
                (m_ImmuneSpells ??= new HashSet<BlueprintAbility>()).Add(ability);
                TotalObservations++;
            }
            else
                m_ImmuneSpells?.Remove(ability);
        }

        public bool Resists(BlueprintAbility ability) => m_ImmuneSpells?.Contains(ability) == true;

        public void RecordSave(SavingThrowType save, int bonus)
        {
            m_Saves.TryGetValue(save, out var previous);
            m_Saves[save] = (bonus, previous.count + 1);
            TotalObservations++;
        }

        public int? LearnedSave(SavingThrowType save, UnitEntityData actor, UnitEntityData target)
        {
            if (!m_Saves.TryGetValue(save, out var sample))
                return null;
            float chance = RiskAndLearningPolicy.ComputeLearnChance(actor.Stats.Intelligence.ModifiedValue, sample.count);
            if (Main.Settings.EnableSquadBlackboard)
                chance *= SquadBlackboard.GetDirectives(actor, Main.CombatSeconds)?.IntelShareBonus ?? 1f;
            return RiskAndLearningPolicy.HasLearned(actor.UniqueId, target.UniqueId, chance) ? sample.bonus : null;
        }
    }

    // Rulebook callbacks and AI decisions run synchronously on the Unity thread.
    public static class EnemyKnowledgeStore
    {
        private static readonly Dictionary<(object observer, UnitEntityData target), ObservedTargetKnowledge> s_Knowledge =
            new Dictionary<(object, UnitEntityData), ObservedTargetKnowledge>();

        public static void Clear() => s_Knowledge.Clear();

        private static object Observer(UnitEntityData actor)
        {
            var group = actor.Group;
            if (Main.Settings.EnableSquadBlackboard && group != null && !group.IsFake && !group.IsPlayerParty)
                return group;
            return actor;
        }

        public static ObservedTargetKnowledge Observe(UnitEntityData actor, UnitEntityData target)
        {
            var key = (Observer(actor), target);
            if (!s_Knowledge.TryGetValue(key, out var knowledge))
                s_Knowledge[key] = knowledge = new ObservedTargetKnowledge();
            return knowledge;
        }

        public static ObservedTargetKnowledge Recall(UnitEntityData actor, UnitEntityData target)
        {
            s_Knowledge.TryGetValue((Observer(actor), target), out var knowledge);
            return knowledge;
        }
    }
}
