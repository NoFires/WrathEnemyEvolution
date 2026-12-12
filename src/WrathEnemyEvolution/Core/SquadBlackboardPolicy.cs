using System;
using System.Collections.Generic;

namespace WrathEnemyEvolution.Core
{
    public sealed class SquadMemberSnapshot
    {
        public string UnitId { get; set; }
        public bool IsAlive { get; set; }
        public RoleArchetype Archetype { get; set; }
        public bool IsCommander { get; set; }
    }

    public sealed class HostileTargetSnapshot
    {
        public string UnitId { get; set; }
        public bool IsAlive { get; set; }
        public bool IsSummonFodder { get; set; }
        public float HpRatio { get; set; } = 1.0f;
        public int ActiveBuffCount { get; set; }
        public bool IsSquishyCaster { get; set; }
        public bool IsControlled { get; set; }
        public float DistanceToWoundedCommander { get; set; } = float.MaxValue;
    }

    public sealed class SquadDirectives
    {
        public SquadDirectives(
            bool commanderAlive,
            string highBuffTargetId,
            string executeTargetId,
            float intelShareBonus,
            string interceptTargetId = null)
        {
            CommanderAlive = commanderAlive;
            HighBuffTargetId = highBuffTargetId;
            ExecuteTargetId = executeTargetId;
            IntelShareBonus = intelShareBonus;
            InterceptTargetId = interceptTargetId;
        }

        public bool CommanderAlive { get; }
        public string HighBuffTargetId { get; }
        public string ExecuteTargetId { get; }
        public float IntelShareBonus { get; }
        public string InterceptTargetId { get; }
    }

    /// <summary>
    /// Computes per-CombatGroup shared tactical directives (Commander decapitation check,
    /// primary high-buff dispel target, and sub-35% HP execute target).
    /// </summary>
    public static class SquadBlackboardPolicy
    {
        public static SquadDirectives ComputeDirectives(
            IReadOnlyList<SquadMemberSnapshot> squad,
            IReadOnlyList<HostileTargetSnapshot> hostiles,
            int minBuffsForDispel = 5)
        {
            bool commanderAlive = false;
            if (squad != null)
            {
                for (int i = 0; i < squad.Count; i++)
                {
                    var m = squad[i];
                    if (m != null && m.IsAlive && (m.IsCommander || m.Archetype == RoleArchetype.CommanderBoss))
                    {
                        commanderAlive = true;
                        break;
                    }
                }
            }

            HostileTargetSnapshot dispel = null;
            HostileTargetSnapshot execute = null;
            string interceptTargetId = null;
            float nearest = 4.5f;

            if (hostiles != null)
            {
                for (int i = 0; i < hostiles.Count; i++)
                {
                    var h = hostiles[i];
                    if (h == null || !h.IsAlive || h.IsSummonFodder || string.IsNullOrEmpty(h.UnitId))
                        continue;

                    if (h.ActiveBuffCount >= minBuffsForDispel && (dispel == null
                        || h.ActiveBuffCount > dispel.ActiveBuffCount
                        || (h.ActiveBuffCount == dispel.ActiveBuffCount && h.IsSquishyCaster && !dispel.IsSquishyCaster)))
                        dispel = h;

                    if ((h.HpRatio < 0.35f || (h.IsControlled && h.IsSquishyCaster)) && (execute == null
                        || h.HpRatio < execute.HpRatio || (h.HpRatio == execute.HpRatio && h.IsSquishyCaster && !execute.IsSquishyCaster)))
                        execute = h;
                    if (commanderAlive && h.DistanceToWoundedCommander < nearest)
                    {
                        nearest = h.DistanceToWoundedCommander;
                        interceptTargetId = h.UnitId;
                    }
                }
            }

            float intelShareBonus = commanderAlive ? 1.25f : 1.0f;
            return new SquadDirectives(commanderAlive, dispel?.UnitId, execute?.UnitId, intelShareBonus, interceptTargetId);
        }
    }
}
