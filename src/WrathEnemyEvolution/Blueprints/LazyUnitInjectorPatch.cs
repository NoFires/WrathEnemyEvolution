using System;
using System.Collections.Generic;
using HarmonyLib;
using Kingmaker;
using Kingmaker.AI.Blueprints;
using Kingmaker.Blueprints;
using Kingmaker.Blueprints.Classes;
using Kingmaker.Blueprints.Classes.Experience;
using Kingmaker.Blueprints.Classes.Spells;
using Kingmaker.Blueprints.Items.Weapons;
using Kingmaker.AI;
using Kingmaker.EntitySystem.Entities;
using Kingmaker.PubSubSystem;
using Kingmaker.UnitLogic;
using Kingmaker.UnitLogic.Abilities;
using Kingmaker.UnitLogic.Buffs;
using Kingmaker.UnitLogic.Commands.Base;
using Kingmaker.Utility;
using WrathEnemyEvolution.Perception;
using WrathEnemyEvolution.Core;
using WrathEnemyEvolution.Feedback;
using WrathEnemyEvolution.Mechanics;

namespace WrathEnemyEvolution.Blueprints
{
    /// <summary>Attach actions only to a hostile instance. Never replace a shared unit or scripted brain.</summary>
    [HarmonyPatch(typeof(UnitBrain), nameof(UnitBrain.RestoreAvailableActions))]
    internal sealed class LazyUnitInjectorPatch : IUnitCombatHandler, IUnitFactionHandler, IAreaHandler, IUnitCommandEndHandler
    {
        private sealed class ActivePack
        {
            public readonly List<AiAction> Actions = new List<AiAction>(7);
            public Buff Marker;
            public RoleArchetype Role;
            public CrBand Band;
            public BlueprintAiCastSpell Bonus;
            public UnitCommand LastSpentCommand;
        }

        private static readonly Dictionary<UnitEntityData, ActivePack> s_Active = new();
        private static readonly Dictionary<(string Unit, BlueprintGuid Action), TacticalUsage> s_Usage = new();
        private static readonly HashSet<UnitEntityData> s_FactionChanges = new();
        private static readonly int[] s_Roles = new int[Enum.GetValues(typeof(RoleArchetype)).Length];
        internal static int SuccessfulOrders { get; private set; }
        internal static int InterruptedOrders { get; private set; }
        internal static int FailedOrders { get; private set; }
        internal static int Count(RoleArchetype role) => s_Roles[(int)role];

        internal static bool IsActive(UnitEntityData unit) => s_Active.ContainsKey(unit);
        internal static int ActiveCount => s_Active.Count;

        internal static IEnumerable<(UnitEntityData Unit, RoleArchetype Role, IReadOnlyList<AiAction> Actions)> VisiblePacks()
        {
            foreach (var pair in s_Active)
            {
                var unit = pair.Key;
                if (!unit.IsDisposed && unit.IsInGame && unit.IsInCombat && !unit.State.IsDead
                    && unit.IsVisibleForPlayer && EnemyScope.IsEnemy(unit))
                    yield return (unit, pair.Value.Role, pair.Value.Actions);
            }
        }

        public void HandleUnitJoinCombat(UnitEntityData unit)
        {
            if (!BlueprintRegistry.Initialized || !Main.IsEnabled
                || !EnemyScope.IsEnemy(unit) || unit.Brain == null || IsActive(unit))
                return;

            try
            {
                var brain = unit.Brain;
                // 0.3 saves may reference a removed WEE_Brain clone. Never replace a working brain.
                if (brain.Blueprint == null && brain.Actions.Exists(a => a?.Blueprint is TacticalCastSpell)
                    && unit.Blueprint.DefaultBrain != null)
                {
                    brain.SetBrain(unit.Blueprint.DefaultBrain);
                    brain.RestoreAvailableActions();
                }
                if (!Main.Settings.EnableT2ActionPacks || brain.Blueprint == null || brain.Actions.Count == 0)
                    return;

                PartyPowerSampler.RefreshIfNeeded();
                if (!PartyPowerSampler.CurrentSafetyGate.AllowT2ActionPacks)
                    return;
                if (IconicEncounterRegistry.TryGetBossDefinition(unit, out var boss)
                    && (boss.AllowInPrologueWithToggle || boss.StorySensitive))
                    return;

                int cr = unit.Blueprint.CR;
                if (cr <= 0)
                    cr = unit.Progression.CharacterLevel + unit.Progression.MythicLevel / 2;
                if (cr < 3)
                    return;

                var role = ResolveRole(unit, cr);
                var band = TacticalLoadout.ResolveBand(PartyPowerSampler.CachedPartyMaxLevel, cr);
                var pack = TacticalFeaturePacks.Get(role, band);
                if (pack.Count == 0)
                    return;

                // Reserve overlapping role actions even for small parties. Check live party size at unlock and use.
                var reserved = Main.Settings.EnableBossPhaseSystem
                    ? TacticalLoadout.ReserveBonus(boss, band, smallParty: false)
                    : null;
                var delayed = reserved.HasValue ? WorldCrawlPortedActions.Get(reserved.Value) : null;
                var marker = unit.Buffs.AddBuff(EliteAffixBlueprints.BuffTacticalActions, unit, duration: null);
                if (marker == null)
                    return;
                var active = new ActivePack { Marker = marker, Role = role, Band = band };
                s_Active.Add(unit, active);
                s_Roles[(int)role]++;
                foreach (var action in pack)
                    if (action != delayed)
                        AddAction(unit, active, action);
                if (active.Actions.Count == 0)
                {
                    Detach(unit);
                    return;
                }
                AppendActions(brain, active.Actions);
                PerfDiagnostics.InjectedBlueprintCount++;
                if (Main.Settings.EnableDebugLogging)
                    Main.LogDebug($"Pack {unit.Blueprint.name} CR{cr} {role}/{band} ({active.Actions.Count} actions)");
            }
            catch (Exception ex)
            {
                Detach(unit);
                Main.LogError("Could not attach tactical actions", ex);
            }
        }

        public void HandleUnitLeaveCombat(UnitEntityData unit) => Detach(unit);

        private static bool AddAction(UnitEntityData unit, ActivePack pack, BlueprintAiCastSpell action)
        {
            var fact = unit.Abilities.GetAbility(action.Ability);
            if (fact == null)
            {
                fact = unit.Facts.Add(new Ability(action.Ability, unit.Descriptor));
                if (fact == null)
                    return false;
                pack.Marker.StoreFact(fact);
                fact.Hide();
            }
            if (!fact.Active || fact.Data.TemporarilyDisabled)
                return false;
            pack.Actions.Add(new AiActionSimple(action));
            return true;
        }

        internal static void UnlockPhaseTactic(UnitEntityData unit)
        {
            if (!s_Active.TryGetValue(unit, out var pack) || pack.Bonus != null || !pack.Marker.IsAttached
                || !(BossPhaseController.AvailableBonus(unit) is Tactic tactic)
                || !TacticalLoadout.CanUnlockBonus(tactic, pack.Band, smallParty: false))
                return;
            try
            {
                var action = WorldCrawlPortedActions.Get(tactic);
                if (action == null || pack.Actions.Exists(a => a.Blueprint == action)
                    || !AddAction(unit, pack, action))
                    return;
                pack.Bonus = action;
                AppendActions(unit.Brain, pack.Actions);
                CombatFeedback.LogBriefing($"[阶段战术] {unit.CharacterName} 可使用「{action.Ability.Name}」。",
                    $"[Phase tactic] {unit.CharacterName} can now use {action.Ability.Name}.");
            }
            catch (Exception ex)
            {
                Main.LogError("Failed to unlock a phase tactic", ex);
            }
        }

        // AIData.Clear runs before the leave event. Record only actual native expenditures,
        // including concentration failures, and keep them until the party leaves combat.
        [HarmonyPatch(typeof(CombatAiData), nameof(CombatAiData.UseAction))]
        internal static class TacticalUsagePatch
        {
            [HarmonyPrefix, HarmonyPriority(Priority.Last)]
            private static bool Prefix(AiAction action, UnitCommand cmd)
            {
                if (s_Active.Count == 0 || !(action?.Blueprint is TacticalCastSpell spell)
                    || cmd?.Executor == null || !s_Active.TryGetValue(cmd.Executor, out var pack))
                    return true;

                // A failed late concentration check can call UseAction again inside OnAction.
                if (ReferenceEquals(pack.LastSpentCommand, cmd))
                    return false;
                pack.LastSpentCommand = cmd;
                var key = (cmd.Executor.UniqueId, spell.AssetGuid);
                s_Usage.TryGetValue(key, out var usage);
                s_Usage[key] = usage.Spend(Game.Instance.TimeController.GameTime + action.CooldownRounds.Rounds().Seconds);
                return true;
            }
        }

        internal static (int Left, int Cooldown) GetUsage(UnitEntityData unit, AiAction action)
        {
            s_Usage.TryGetValue((unit.UniqueId, action.Blueprint.AssetGuid), out var usage);
            return (usage.Remaining(action.CombatCount, unit.CombatState.AIData.GetCount(action)),
                usage.CooldownSeconds(Game.Instance.TimeController.GameTime));
        }

        internal static bool CanUseAction(UnitEntityData unit, BlueprintAiCastSpell action) =>
            s_Active.TryGetValue(unit, out var pack) && (action != pack.Bonus || BossPhaseController.AvailableBonus(unit).HasValue);

        public void HandleUnitCommandDidEnd(UnitCommand command)
        {
            if (s_Active.Count == 0 || command?.Executor == null || !IsActive(command.Executor)
                || !(command.AiAction?.Blueprint is TacticalCastSpell action))
                return;

            switch (command.Result)
            {
                case UnitCommand.ResultType.Success: SuccessfulOrders++; break;
                case UnitCommand.ResultType.Interrupt: InterruptedOrders++; break;
                case UnitCommand.ResultType.Fail: FailedOrders++; break;
            }
            if (Main.Settings.EnableDebugLogging)
                Main.LogDebug($"Tactic {command.Executor.Blueprint.name} {action.name} {command.Result} acted={command.IsActed}");
        }

        public void HandleFactionChanged(UnitEntityData unit)
        {
            if (unit == null || !Main.IsEnabled)
                return;
            if (!unit.IsInCombat || !EnemyScope.IsEnemy(unit))
                Detach(unit);
            if (unit.IsInCombat)
                s_FactionChanges.Add(unit);
        }

        // UnitDescriptor raises the event before refreshing the group's hostility cache.
        internal void ApplyFactionChanges(BossPhaseController bosses)
        {
            if (s_FactionChanges.Count == 0)
                return;
            var pending = new List<UnitEntityData>(s_FactionChanges);
            s_FactionChanges.Clear();
            foreach (var unit in pending)
            {
                if (EnemyScope.IsEnemy(unit) && unit.IsInCombat && !unit.State.IsDead)
                {
                    HandleUnitJoinCombat(unit);
                    bosses.HandleUnitJoinCombat(unit);
                }
                else
                {
                    Detach(unit);
                    bosses.HandleUnitLeaveCombat(unit);
                }
            }
        }

        public void OnAreaBeginUnloading() => Main.ResetCombat();
        public void OnAreaDidLoad()
        {
            EliteAffixBlueprints.RefreshLocalizedStrings();
            if (Main.IsEnabled)
                PartyPowerSampler.RefreshIfNeeded(true);
        }

        [HarmonyPostfix]
        private static void Postfix(UnitBrain __instance)
        {
            if (__instance.Owner != null && s_Active.TryGetValue(__instance.Owner, out var pack))
                AppendActions(__instance, pack.Actions);
        }

        private static void AppendActions(UnitBrain brain, List<AiAction> actions)
        {
            if (brain.Blueprint == null || brain.Actions.Count == 0)
                return;
            var available = brain.AvailableActions;
            // The engine stops searching once the sorted base score cannot beat its current choice.
            available.RemoveAll(a => a?.Blueprint is TacticalCastSpell);
            foreach (var action in actions)
            {
                int index = available.Count;
                while (index > 0 && available[index - 1].BaseScore < action.BaseScore)
                    index--;
                available.Insert(index, action);
            }
        }

        private static void Detach(UnitEntityData unit)
        {
            if (unit == null || !s_Active.TryGetValue(unit, out var pack))
                return;
            s_Active.Remove(unit);
            s_Roles[(int)pack.Role]--;
            unit.Brain?.AvailableActions.RemoveAll(a => a?.Blueprint is TacticalCastSpell);
            if (pack.Marker != null && pack.Marker.IsAttached && !pack.Marker.IsDisposed && !unit.IsDisposed)
                pack.Marker.Remove();
        }

        internal static void ResetCombat()
        {
            s_FactionChanges.Clear();
            s_Usage.Clear();
            SuccessfulOrders = InterruptedOrders = FailedOrders = 0;
            DetachAll();
        }

        internal static void DetachAll()
        {
            foreach (var unit in new List<UnitEntityData>(s_Active.Keys))
                Detach(unit);
        }

        internal static RoleArchetype ResolveRole(UnitEntityData unit, int cr)
        {
            var blueprint = unit.Blueprint;
            string name = blueprint.name ?? string.Empty;
            bool Named(string token) => name.IndexOf(token, StringComparison.OrdinalIgnoreCase) >= 0;
            var weapon = unit.Body?.PrimaryHand?.MaybeWeapon?.Blueprint ?? blueprint.Body?.PrimaryHand as BlueprintItemWeapon;
            var input = new UnitClassificationInput
            {
                Cr = cr,
                MaxHp = blueprint.MaxHP,
                PrimaryRanged = weapon?.IsRanged == true,
                IsBossOrUnique = Named("_Boss") || blueprint.GetComponent<Experience>()?.Encounter == EncounterType.Boss,
                HasLeadershipOrCommanderTag = Named("Leader") || Named("Commander"),
                HasSneakOrHighMobility = Named("Assassin") || Named("Rogue") || Named("Slayer"),
                IsMythicDemonCommon = Named("Mythic")
            };

            void Observe(BlueprintSpellbook book)
            {
                if (book != null)
                    input.ObserveSpellbook(book.SpellsPerDay?.Levels?.Length > 0 ? book.MaxSpellLevel : -1,
                        book.IsArcane, book.IsAlchemist);
            }

            bool hasRuntimeBooks = false;
            foreach (var book in unit.Descriptor.Spellbooks)
            {
                if (book?.Blueprint == null)
                    continue;
                Observe(book.Blueprint);
                hasRuntimeBooks = true;
            }

            foreach (var levels in blueprint.GetComponents<AddClassLevels>())
            {
                var cls = levels.CharacterClass;
                if (cls == null)
                    continue;
                if (cls.IsMythic)
                {
                    input.IsMythicDemonCommon = true;
                    continue;
                }
                if (!hasRuntimeBooks)
                    Observe(cls.Spellbook);
                var className = cls.name ?? string.Empty;
                input.HasSneakOrHighMobility |= className.IndexOf("Rogue", StringComparison.OrdinalIgnoreCase) >= 0
                    || className.IndexOf("Slayer", StringComparison.OrdinalIgnoreCase) >= 0
                    || className.IndexOf("Assassin", StringComparison.OrdinalIgnoreCase) >= 0;
            }

            if (!input.HasArcaneSpellbook && !input.HasDivineSpellbook)
            {
                input.HasArcaneSpellbook = Named("Wizard") || Named("Sorcerer") || Named("Mage") || Named("Arcanist") || Named("Caster");
                input.HasDivineSpellbook = !input.HasArcaneSpellbook
                    && (Named("Cleric") || Named("Priest") || Named("Shaman") || Named("Oracle") || Named("Inquisitor"));
            }
            if (input.IsBossOrUnique && !input.HasArcaneSpellbook && !input.HasDivineSpellbook)
                input.HasLeadershipOrCommanderTag = true;
            return ClassificationPolicy.Classify(input).Archetype;
        }
    }
}
