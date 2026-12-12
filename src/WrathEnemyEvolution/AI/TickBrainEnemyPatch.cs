using System;
using System.Diagnostics;
using HarmonyLib;
using Kingmaker.AI;
using Kingmaker.EntitySystem.Entities;
using TurnBased.Controllers;
using WrathEnemyEvolution.Core;
using WrathEnemyEvolution.Perception;

namespace WrathEnemyEvolution.AI
{
    [HarmonyPatch(typeof(AiBrainController), nameof(AiBrainController.TickBrain))]
    internal static class TickBrainEnemyPatch
    {
        private static float s_LastErrorLogTime = -999f;

        [HarmonyPrefix]
        private static bool Prefix(UnitEntityData unit)
        {
            if (!Main.IsEnabled || CombatController.IsInTurnBasedCombat() || !EnemyScope.CanChooseActions(unit)
                || unit.Brain == null)
                return true;

            var settings = Main.Settings;
            var gate = PartyPowerSampler.CurrentSafetyGate;
            if (gate.Phase != SafetyGatePhase.ActiveFull || (!settings.EnableT3AiTargeting
                && !settings.EnableSquadBlackboard && !settings.EnableCasterTacticalFlee && !settings.EnableSmartScoring))
                return true;

            long started = Stopwatch.GetTimestamp();
            try
            {
                if (!RtwpEnemyDirector.ShouldAllowTickNow(unit))
                    return false;
                if (RtwpEnemyDirector.BudgetExhausted || unit.CombatState.AIData.NextCommandTime >= UnityEngine.Time.time)
                    return true;

                if (settings.EnableCasterTacticalFlee && RtwpTacticalOverrides.TryExecuteCasterFlee(unit))
                    return false;
                return true;
            }
            catch (Exception ex)
            {
                LogFailure(ex);
                return true;
            }
            finally
            {
                RtwpEnemyDirector.ChargeTime(started);
            }
        }

        internal static void LogFailure(Exception ex)
        {
            float now = Main.CombatSeconds;
            if (Math.Abs(now - s_LastErrorLogTime) > 10f)
            {
                s_LastErrorLogTime = now;
                Main.LogError("RTwP tactics fell back to vanilla AI", ex);
            }
        }
    }
}
