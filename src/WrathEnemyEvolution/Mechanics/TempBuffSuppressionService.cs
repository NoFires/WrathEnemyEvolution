using System;
using System.Collections.Generic;
using HarmonyLib;
using Kingmaker;
using Kingmaker.EntitySystem.Entities;
using Kingmaker.EntitySystem.Persistence;
using Kingmaker.RuleSystem.Rules;
using Kingmaker.UnitLogic;
using Kingmaker.UnitLogic.Buffs;
using Kingmaker.UnitLogic.Buffs.Blueprints;
using Kingmaker.UnitLogic.Parts;
using WrathEnemyEvolution.Blueprints;
using WrathEnemyEvolution.Core;
using WrathEnemyEvolution.Feedback;
using WrathEnemyEvolution.Perception;

namespace WrathEnemyEvolution.Mechanics
{
    /// <summary>
    /// Implements P0-3 temporary buff suppression via WOTR 2.7.0x native UnitPartBuffSuppress.
    /// Regular mobs/elites and Spellbreaker Focus temporarily suppress buffs for 2-3 rounds (15s)
    /// and automatically restore 24h buffs on expiry or combat end. Bosses keep permanent dispels.
    /// </summary>
    public static class TempBuffSuppressionService
    {
        private sealed class SuppressedEntry
        {
            public SuppressedEntry(UnitEntityData unit, Buff buff, double expireSeconds)
            {
                Unit = unit;
                Original = buff;
                BuffBlueprint = buff.Blueprint;
                ExpireSeconds = expireSeconds;
            }

            public UnitEntityData Unit { get; }
            public Buff Original { get; }
            public BlueprintBuff BuffBlueprint { get; }
            public double ExpireSeconds { get; set; }
        }

        private static readonly List<SuppressedEntry> s_ActiveEntries = new List<SuppressedEntry>();

        private static bool IsProtectedSpell(Buff buff)
        {
            return buff?.Blueprint != null && buff.IsFromSpell && !buff.IsNotDispelable
                && !buff.Blueprint.IsHiddenInUI && !buff.Blueprint.Harmful;
        }

        public static bool CanSuppress(Buff buff) => IsProtectedSpell(buff) && buff.IsActive
            && !buff.IsSuppressed && !buff.HiddenInInspector;

        public static int ActiveCount => s_ActiveEntries.Count;

        internal static IEnumerable<(string Unit, string Buff, int Seconds)> ActiveSuppressions()
        {
            double now = GetGameSeconds();
            foreach (var entry in s_ActiveEntries)
            {
                if (!entry.Original.IsAttached || !entry.Original.IsSuppressed || entry.Unit.IsDisposed || !entry.Unit.IsPlayerFaction)
                    continue;
                int seconds = DispelPolicy.RemainingSeconds(entry.ExpireSeconds - now, entry.Original.TimeLeft.TotalSeconds);
                if (seconds > 0)
                    yield return (entry.Unit.CharacterName, entry.Original.Name, seconds);
            }
        }

        private static SuppressedEntry FindEntry(UnitEntityData target, BlueprintBuff blueprint)
        {
            foreach (var entry in s_ActiveEntries)
                if (ReferenceEquals(entry.Unit, target) && ReferenceEquals(entry.BuffBlueprint, blueprint))
                    return entry;
            return null;
        }

        private static bool SuppressBuffTemporarily(UnitEntityData target, Buff buff, float durationSeconds = 15f)
        {
            if (target?.Descriptor == null || buff?.Blueprint == null || !buff.IsAttached)
                return false;

            try
            {
                var buffBlueprint = buff.Blueprint;
                double expireAt = GetGameSeconds() + Math.Max(3f, durationSeconds);

                var existing = FindEntry(target, buffBlueprint);
                if (existing != null)
                {
                    if (!ReferenceEquals(existing.Original, buff))
                        return false;
                    existing.ExpireSeconds = Math.Max(existing.ExpireSeconds, expireAt);
                    return true;
                }

                var part = target.Ensure<UnitPartBuffSuppress>();
                part.PrepareForSuppression(buffBlueprint);
                var entry = new SuppressedEntry(target, buff, expireAt);
                try
                {
                    part.ApplyChanges();
                    if (!buff.IsAttached || !buff.IsSuppressed)
                    {
                        ReleaseEntry(entry);
                        return false;
                    }
                    s_ActiveEntries.Add(entry);
                }
                catch
                {
                    ReleaseEntry(entry);
                    throw;
                }
                return true;
            }
            catch (Exception ex)
            {
                Main.LogDebug($"SuppressBuffTemporarily error: {ex.Message}");
                return false;
            }
        }

        public static bool TrySuppressOneVisibleBuff(UnitEntityData source, UnitEntityData target, float durationSeconds = 15f)
        {
            if (!Main.IsEnabled || !Main.Settings.EnableTempBuffSuppression || !EnemyScope.IsEnemy(source)
                || !source.IsInCombat || target?.Buffs == null || !target.IsPlayerFaction || !target.IsInCombat
                || PartyPowerSampler.CurrentSafetyGate.Phase != SafetyGatePhase.ActiveFull)
                return false;

            Tick();
            Buff chosen = null;
            double bestRemaining = 0;
            foreach (var buff in target.Buffs)
            {
                if (!CanSuppress(buff))
                    continue;
                double remaining = buff.TimeLeft.TotalSeconds;
                if (!DispelPolicy.PreferBuff(remaining, bestRemaining, durationSeconds))
                    continue;
                bestRemaining = remaining;
                chosen = buff;
            }

            if (chosen == null)
                return false;

            if (!SuppressBuffTemporarily(target, chosen, durationSeconds))
                return false;

            int seconds = DispelPolicy.RemainingSeconds(durationSeconds, bestRemaining);
            string buffName = !string.IsNullOrEmpty(chosen.Name) ? chosen.Name : chosen.Blueprint.name;
            CombatFeedback.LogBriefing(
                $"[破法压制] {source.CharacterName} 压制了 {target.CharacterName} 的「{buffName}」，最多 {seconds} 秒。",
                $"[Buff Suppress] {source.CharacterName} suppressed {buffName} on {target.CharacterName} for up to {seconds}s.");
            return true;
        }

        public static void Tick()
        {
            if (s_ActiveEntries.Count == 0)
                return;
            if (!Main.Settings.EnableTempBuffSuppression)
            {
                ReleaseAll();
                return;
            }

            // Native suppression is keyed by blueprint. Drop stale ownership before a recast
            // of the same spell can be mistaken for a refresh of the original instance.
            double now = GetGameSeconds();
            for (int i = 0; i < s_ActiveEntries.Count;)
            {
                var entry = s_ActiveEntries[i];
                if (entry.Unit.IsDisposed || entry.Unit.Descriptor == null || !entry.Unit.IsPlayerFaction || !entry.Unit.IsInCombat
                    || !entry.Original.IsAttached || entry.Original.IsDisposed || !entry.Original.IsSuppressed || now >= entry.ExpireSeconds)
                    ReleaseAt(i);
                else
                    i++;
            }
        }

        public static void ReleaseAll()
        {
            while (s_ActiveEntries.Count > 0)
                ReleaseAt(s_ActiveEntries.Count - 1);
        }

        private static void ReleaseAt(int index)
        {
            var entry = s_ActiveEntries[index];
            s_ActiveEntries.RemoveAt(index);
            ReleaseEntry(entry);
        }

        private static void ReleaseEntry(SuppressedEntry entry)
        {
            try
            {
                if (entry.Unit.IsDisposed || entry.Unit.Descriptor == null || entry.BuffBlueprint == null)
                    return;

                var part = entry.Unit.Get<UnitPartBuffSuppress>();
                if (part != null)
                {
                    part.PrepareForRelease(entry.BuffBlueprint);
                    part.ApplyChanges();
                }
            }
            catch (Exception ex)
            {
                Main.LogDebug($"ReleaseEntry error: {ex.Message}");
            }
        }

        private static double GetGameSeconds()
        {
            var game = Game.Instance;
            return game?.Player != null ? game.Player.GameTime.TotalSeconds : 0;
        }

        // The native suppression multiset is serialized, but our short-lived timer list is not.
        [HarmonyPatch(typeof(SaveManager), nameof(SaveManager.SaveRoutine))]
        internal static class BeforeSavePatch
        {
            [HarmonyPrefix]
            private static void Prefix()
            {
                if (s_ActiveEntries.Count > 0)
                    ReleaseAll();
            }
        }

        [HarmonyPatch(typeof(RuleDispelMagic), "RemoveBuff")]
        internal static class RuleDispelMagicSuppressPatch
        {
            [HarmonyPrefix]
            private static bool Prefix(RuleDispelMagic __instance)
            {
                var settings = Main.Settings;
                if (!Main.IsEnabled || !settings.EnableTempBuffSuppression
                    || PartyPowerSampler.CurrentSafetyGate.Phase != SafetyGatePhase.ActiveFull)
                    return true;

                if (__instance?.Buff?.Blueprint == null || __instance.TargetForCloneBuff != null)
                    return true;

                var initiator = __instance.Initiator;
                var target = __instance.Target;
                if (!EnemyScope.IsEnemy(initiator) || !initiator.IsInCombat || target?.IsPlayerFaction != true || !target.IsInCombat)
                    return true;

                Tick();
                // Several curated Blackwater elites also have "_Boss" in their internal names.
                var response = DispelPolicy.Resolve(IconicEncounterRegistry.TryGetBossDefinition(initiator, out _),
                    IsProtectedSpell(__instance.Buff), __instance.Buff.IsSuppressed,
                    ReferenceEquals(FindEntry(target, __instance.Buff.Blueprint)?.Original, __instance.Buff));
                if (response == DispelResponse.Native)
                    return true;
                if (response == DispelResponse.LeaveSuppressed)
                    return false;

                if (SuppressBuffTemporarily(target, __instance.Buff, 15f))
                {
                    int seconds = DispelPolicy.RemainingSeconds(15, __instance.Buff.TimeLeft.TotalSeconds);
                    string buffName = !string.IsNullOrEmpty(__instance.Buff.Name) ? __instance.Buff.Name : __instance.Buff.Blueprint.name;
                    CombatFeedback.LogBriefing(
                        $"[增益压制] {initiator.CharacterName} 压制了 {target.CharacterName} 的「{buffName}」，最多 {seconds} 秒。",
                        $"[Buff Suppress] {initiator.CharacterName} suppressed {buffName} on {target.CharacterName} for up to {seconds}s.");
                    return false;
                }

                // A suppression failure must never turn a temporary effect into permanent removal.
                return false;
            }
        }
    }
}
