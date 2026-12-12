using System;
using System.Collections.Generic;
using Kingmaker.Blueprints;
using Kingmaker.Blueprints.Classes.Experience;
using Kingmaker.EntitySystem.Entities;
using Kingmaker.UnitLogic;
using Kingmaker.UnitLogic.Parts;
using WrathEnemyEvolution.Core;
using WrathEnemyEvolution.Feedback;
using WrathEnemyEvolution.Mechanics;

namespace WrathEnemyEvolution.Perception
{
    /// <summary>
    /// 0.5s-throttled per-CombatGroup shared tactical blackboard for enemy squads.
    /// Tracks Commander status, primary high-buff dispel target, and sub-35% HP execute target.
    /// </summary>
    public static class SquadBlackboard
    {
        private sealed class GroupBoardEntry
        {
            public float LastRefreshSeconds = -999f;
            public SquadDirectives Directives;
            public string BreachTarget;
            public float BreachUntil;
        }

        private const float RefreshIntervalSeconds = 0.5f;
        private static readonly Dictionary<Kingmaker.UnitLogic.Groups.UnitGroup, GroupBoardEntry> s_Boards =
            new Dictionary<Kingmaker.UnitLogic.Groups.UnitGroup, GroupBoardEntry>();

        public static int ActiveBlackboardCount => s_Boards.Count;

        public static void Clear()
        {
            s_Boards.Clear();
        }

        public static SquadDirectives GetDirectives(UnitEntityData actor, float nowSeconds)
        {
            if (actor?.Group == null || actor.Group.IsPlayerParty || actor.Group.IsFake)
                return null;

            if (s_Boards.TryGetValue(actor.Group, out var entry) && Math.Abs(nowSeconds - entry.LastRefreshSeconds) < RefreshIntervalSeconds)
                return entry.Directives;

            var directives = ComputeForGroup(actor.Group);
            if (entry == null)
            {
                entry = new GroupBoardEntry();
                s_Boards[actor.Group] = entry;
            }
            entry.LastRefreshSeconds = nowSeconds;
            entry.Directives = directives;
            return directives;
        }

        public static void MarkDispelled(UnitEntityData actor, UnitEntityData target, float now)
        {
            if (GetDirectives(actor, now) == null)
                return;
            var entry = s_Boards[actor.Group];
            if (now >= entry.BreachUntil)
                CombatFeedback.LogBriefing($"[协同] {target.CharacterName} 的防护出现缺口，敌军将集火 4 秒。",
                    $"[Squad] Defenses breached! Enemies focus {target.CharacterName} for 4s.");
            entry.BreachTarget = target.UniqueId;
            entry.BreachUntil = now + 4f;
        }

        public static bool IsBreachTarget(UnitEntityData actor, UnitEntityData target, float now)
        {
            return actor.Group != null && s_Boards.TryGetValue(actor.Group, out var entry)
                && entry.BreachUntil > now && entry.BreachTarget == target.UniqueId;
        }

        internal static bool IsCommander(UnitEntityData unit)
        {
            string name = unit.Blueprint?.name ?? string.Empty;
            return unit.Blueprint?.GetComponent<Experience>()?.Encounter == EncounterType.Boss
                || name.IndexOf("Commander", StringComparison.OrdinalIgnoreCase) >= 0
                || name.IndexOf("Leader", StringComparison.OrdinalIgnoreCase) >= 0
                || name.IndexOf("Boss", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        internal static int CountDispellableBuffs(UnitEntityData target)
        {
            int count = 0;
            foreach (var buff in target.Buffs)
            {
                if (TempBuffSuppressionService.CanSuppress(buff))
                    count++;
            }
            return count;
        }

        private static SquadDirectives ComputeForGroup(Kingmaker.UnitLogic.Groups.UnitGroup group)
        {
            var squad = new List<SquadMemberSnapshot>(group.Count);
            UnitEntityData woundedCommander = null;
            for (int i = 0; i < group.Count; i++)
            {
                var u = group[i];
                if (u?.Descriptor == null || !u.IsInCombat || !EnemyScope.IsEnemy(u)
                    || u.State.IsDead || u.State.IsUnconscious)
                    continue;

                bool isCommander = IsCommander(u);
                if (!isCommander)
                    continue;
                if (u.Descriptor.HPLeft < u.Stats.HitPoints.ModifiedValue * 0.45f
                    && (woundedCommander == null || (float)u.Descriptor.HPLeft / Math.Max(1, u.Stats.HitPoints.ModifiedValue)
                        < (float)woundedCommander.Descriptor.HPLeft / Math.Max(1, woundedCommander.Stats.HitPoints.ModifiedValue)))
                    woundedCommander = u;

                squad.Add(new SquadMemberSnapshot
                {
                    UnitId = u.UniqueId,
                    IsAlive = true,
                    IsCommander = true
                });
            }

            var hostiles = new List<HostileTargetSnapshot>();
            var enemies = group.Memory?.Enemies;
            if (enemies != null)
            {
                foreach (var info in enemies)
                {
                    var target = info.Unit;
                    if (target?.Descriptor == null || !target.IsPlayerFaction || target.State.IsDead || target.State.IsUnconscious)
                        continue;

                    int maxHp = Math.Max(1, target.Stats.HitPoints.ModifiedValue);
                    float hpRatio = (float)Math.Max(0, target.Descriptor.HPLeft) / maxHp;

                    hostiles.Add(new HostileTargetSnapshot
                    {
                        UnitId = target.UniqueId,
                        IsAlive = true,
                        IsSummonFodder = target.Get<UnitPartSummonedMonster>() != null,
                        IsSquishyCaster = target.Descriptor.Progression.GetMaxClass()?.Spellbook != null,
                        IsControlled = target.State.IsHelpless || target.State.HasCondition(UnitCondition.Stunned)
                            || target.State.HasCondition(UnitCondition.Paralyzed),
                        HpRatio = hpRatio,
                        ActiveBuffCount = CountDispellableBuffs(target),
                        DistanceToWoundedCommander = woundedCommander?.DistanceTo(target) ?? float.MaxValue
                    });
                }
            }

            return SquadBlackboardPolicy.ComputeDirectives(squad, hostiles);
        }
    }
}
