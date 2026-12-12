using System;
using System.Collections.Generic;
using System.Text;
using HarmonyLib;
using Kingmaker;
using Kingmaker.Blueprints;
using Kingmaker.Blueprints.Classes.Spells;
using Kingmaker.Controllers.Units;
using Kingmaker.EntitySystem.Entities;
using Kingmaker.Enums.Damage;
using Kingmaker.GameModes;
using Kingmaker.PubSubSystem;
using Kingmaker.RuleSystem;
using Kingmaker.RuleSystem.Rules;
using Kingmaker.RuleSystem.Rules.Damage;
using Kingmaker.UnitLogic;
using Kingmaker.UnitLogic.Buffs;
using Kingmaker.UnitLogic.Buffs.Blueprints;
using Kingmaker.UnitLogic.Commands;
using Kingmaker.UnitLogic.Mechanics.Actions;
using Kingmaker.UnitLogic.Parts;
using Kingmaker.Utility;
using Kingmaker.View;
using TurnBased.Controllers;
using UnityEngine;
using WrathEnemyEvolution.Blueprints;
using WrathEnemyEvolution.Core;
using WrathEnemyEvolution.Feedback;
using WrathEnemyEvolution.Perception;
using static WrathEnemyEvolution.Core.BossActionEffectKind;

namespace WrathEnemyEvolution.Mechanics
{
    public sealed class BossPhaseController :
        IUnitCombatHandler,
        IGlobalRulebookHandler<RuleDealDamage>,
        IUnitLifeStateChanged
    {
        private sealed class ActiveBoss
        {
            public UnitEntityData Unit;
            public BossEncounterDefinition Def;
            public BossRuntimeState State;
            public readonly BossTelegraphQueue Pending = new BossTelegraphQueue();
            public readonly List<Buff> Effects = new List<Buff>();
            public readonly List<Buff> Guards = new List<Buff>();
            public bool Breaking;
            public UnitEntityData HuntTarget;
            public float HuntStartedAt;
            public Buff Pursuit;
        }

        private sealed class Zone
        {
            public ActiveBoss Owner;
            public BossPhaseDefinition Phase;
            public Vector3 Center;
            public Vector3? Direction;
            public float TriggerAt;
            public GroundTelegraph Marker;
            public DamageEnergyType Energy;
            public UnitEntityData Target;
            public string WarningCn, WarningEn;
        }

        private static readonly Dictionary<UnitEntityData, ActiveBoss> s_Bosses = new Dictionary<UnitEntityData, ActiveBoss>();
        private static readonly Dictionary<BossId, BossRuntimeState> s_States = new Dictionary<BossId, BossRuntimeState>();
        private static Zone s_Zone;
        private static float s_LastTick = -999f;
        private static bool Enabled => Main.IsEnabled && Main.Settings.EnableBossPhaseSystem;
        private static float Now => Main.CombatSeconds;
        public static bool HasActiveTelegraph => s_Zone != null;
        public static int ActiveBossCount => s_Bosses.Count;

        internal static void AppendBattleReport(StringBuilder text, bool zh)
        {
            foreach (var boss in s_Bosses.Values)
            {
                if (!TryGetActive(boss.Unit, out _) || !boss.Unit.IsVisibleForPlayer)
                    continue;

                var def = boss.Def;
                var state = boss.State;
                var next = BossPhaseMachine.NextPhase(def, state);
                float now = Now;
                text.Append(zh ? "<color=#FFAD72>首领 · " : "<color=#FFAD72>Boss · ").Append(boss.Unit.CharacterName).Append("</color>   ");
                text.Append(zh ? "已过血线 " : "Thresholds ").Append(state.TriggeredPhaseIds.Count).Append('/').Append(def.Phases.Count);
                if (next == null)
                    text.Append(zh ? " · 最终阶段" : " · Final phase");
                else if (def.PartnerBossId != BossId.None)
                    text.Append(zh ? $" · 搭档 {next.ThresholdPercent}% 或阵亡" : $" · Partner at {next.ThresholdPercent}% or dead");
                else
                    text.Append(zh ? $" · 自身 {next.ThresholdPercent}%" : $" · Self at {next.ThresholdPercent}%");
                if (state.DeathBreakerCount > 0)
                {
                    text.Append(zh ? $" · 命匣破阶 ×{state.DeathBreakerCount}" : $" · Phases shattered ×{state.DeathBreakerCount}");
                    float cooldown = BossPhaseMachine.PhaseBreakIcdSeconds - (now - state.LastDeathBreakerSeconds);
                    if (next != null && cooldown > 0f && Main.Settings.BossDeathProtectionMode == BossDeathProtectionMode.PhaseDeathBreaker)
                        text.Append(zh ? $"（冷却 {cooldown:F1} 秒）" : $" ({cooldown:F1}s cooldown)");
                }
                text.AppendLine();

                if (s_Zone?.Owner == boss)
                {
                    var zone = s_Zone;
                    float left = Math.Max(0f, zone.TriggerAt - now);
                    text.Append(zh ? zone.WarningCn : zone.WarningEn);
                    if (zone.Target != boss.Unit && IsValidTarget(zone.Target) && zone.Target.IsVisibleForPlayer)
                        text.Append(" · ").Append(zone.Target.CharacterName);
                    text.Append(zone.Direction.HasValue ? " · 90° " : " · ").Append($"{zone.Phase.TelegraphRadiusMeters:0.#} m · {left:F1} s");
                    if (def.BossId == BossId.Xanthir && state.SwarmEnergy.HasValue)
                        text.Append(zh ? " · 1/2 换元素" : " · 1/2 Switch elements");
                    text.AppendLine();
                }
                else if (IsValidTarget(boss.HuntTarget) && boss.HuntTarget.IsVisibleForPlayer)
                {
                    bool chasing = boss.Pursuit?.IsActive == true;
                    float left = chasing ? Math.Max(0f, boss.HuntStartedAt + BossPhaseMachine.HuntDuration - now) : boss.Pending.SecondsUntilCast(now);
                    text.Append(chasing ? (zh ? "追猎 " : "Pursuing ") : (zh ? "点名 " : "Marked ")).Append(boss.HuntTarget.CharacterName);
                    text.AppendLine(zh ? $" · {left:F1} 秒 · 3 米内护卫或脱离视野" : $" · {left:F1}s · Guard within 3 m or break sight");
                }
                else if (BossPhaseMachine.IsCounterplayActive(def, state, now))
                {
                    float left = def.CounterplayIcdSeconds - (now - state.LastCounterplaySeconds);
                    bool fire = def.CounterplayKind == BossCounterplayKind.SteamArmorMeltOnFire;
                    text.Append(fire ? (zh ? "蒸汽融甲" : "Steam Armor Melt") : (zh ? "核心过载" : "Core Overload")).AppendLine($" · {left:F1} s");
                }
                else if (next != null)
                    text.AppendLine(zh ? next.BarkCn : next.BarkEn);
            }
        }

        internal static float HuntWeight(UnitEntityData actor, UnitEntityData target, float now)
        {
            if (s_Bosses.Count == 0 || !s_Bosses.TryGetValue(actor, out var boss) || boss.Pursuit?.IsActive != true
                || !Enabled || !IsValidTarget(boss.HuntTarget))
                return 1f;
            return BossPhaseMachine.HuntWeight(now, boss.HuntStartedAt, target == boss.HuntTarget);
        }

        public static void ResetCombatState()
        {
            ClearZone();
            s_States.Clear();
            s_LastTick = -999f;
            if (s_Bosses.Count == 0)
                return;

            var active = new List<ActiveBoss>(s_Bosses.Values);
            s_Bosses.Clear();
            foreach (var boss in active)
                ReleaseEffects(boss);
        }

        private static void RemoveIfAttached(Buff buff)
        {
            if (buff?.IsAttached == true && buff.Owner?.Unit?.IsDisposed == false)
                buff.Remove();
        }

        private static void ReleaseEffects(ActiveBoss boss)
        {
            if (s_Zone?.Owner == boss)
                ClearZone();
            foreach (var effect in boss.Effects)
                RemoveIfAttached(effect);
            foreach (var guard in boss.Guards)
                RemoveIfAttached(guard);
        }

        private static void ClearZone()
        {
            s_Zone?.Marker?.Dispose();
            s_Zone = null;
        }

        public static bool IsManagedNoScalingBoss(UnitEntityData unit)
        {
            return IconicEncounterRegistry.IsKnownBossBlueprint(unit)
                && (!IconicEncounterRegistry.TryGetBossDefinition(unit, out var def) || !def.AllowDifficultyStatScaling);
        }

        private static bool Allowed(BossEncounterDefinition def)
        {
            return BossPhaseMachine.IsEncounterEnabled(def, PartyPowerSampler.CurrentSafetyGate.Phase,
                Main.Settings.EnablePrologueWaterElementalTrial, Main.Settings.EnableStoryBossPhases);
        }

        private static bool OnBattlefield(UnitEntityData unit)
        {
            return unit != null && !unit.IsDisposed && unit.IsInGame && unit.IsInCombat
                && !unit.State.IsDead && !unit.State.MarkedForDeath && !unit.State.ForceKill
                && !unit.State.Features.IsUntargetable && !unit.State.Features.IsIgnoredByCombat
                && unit.Descriptor.HPLeft > 0 && unit.CutsceneControlledUnit?.GetCurrentlyActive() == null;
        }

        internal static bool IsFighting(UnitEntityData unit) =>
            OnBattlefield(unit) && EnemyScope.IsEnemy(unit) && Game.Instance?.CurrentMode == GameModeType.Default;

        private static bool TryGetActive(UnitEntityData unit, out ActiveBoss boss)
        {
            boss = null;
            return Enabled && unit != null && s_Bosses.TryGetValue(unit, out boss) && Allowed(boss.Def)
                && IsFighting(unit) && (!boss.Def.StorySensitive || unit.Descriptor.HPLeft > 1);
        }

        public void HandleUnitJoinCombat(UnitEntityData unit)
        {
            if (!Enabled || !EnemyScope.IsEnemy(unit) || s_Bosses.ContainsKey(unit)
                || !IconicEncounterRegistry.TryGetBossDefinition(unit, out var def) || !Allowed(def))
                return;

            // Fight variants (e.g. Areelu's demonic form) share progress across actor swaps.
            bool first = !s_States.TryGetValue(def.BossId, out var state);
            if (first)
            {
                state = new BossRuntimeState { UnitId = unit.UniqueId, BossId = def.BossId };
                s_States.Add(def.BossId, state);
            }
            var boss = new ActiveBoss { Unit = unit, Def = def, State = state };
            s_Bosses.Add(unit, boss);
            var briefing = EliteAffixBlueprints.GetBossBriefing(def.BossId);
            if (briefing != null && unit.Buffs?.AddBuff(briefing, unit, duration: null) is Buff marker)
                boss.Effects.Add(marker);
            if (first)
            {
                var phase = def.Phases[0];
                string cn = def.BossId == BossId.WaterElemental ? "，火焰可融甲并打断潮汐" : string.Empty;
                string en = def.BossId == BossId.WaterElemental ? ", fire melts armor and stops the tide" : string.Empty;
                string triggerCn = def.PartnerBossId == BossId.None ? "自身" : "搭档";
                string triggerEn = def.PartnerBossId == BossId.None ? "self" : "partner";
                CombatFeedback.LogBriefing(
                    $"[首领] {unit.CharacterName} 在{triggerCn}降至 {phase.ThresholdPercent}% 生命时触发「{phase.BarkCn}」{cn}。",
                    $"[Boss] {unit.CharacterName} ({triggerEn} at {phase.ThresholdPercent}% HP) — {phase.BarkEn}{en}.");
            }
        }

        public void HandleUnitLeaveCombat(UnitEntityData unit)
        {
            if (unit == null || !s_Bosses.TryGetValue(unit, out var boss))
                return;

            s_Bosses.Remove(unit);
            ReleaseEffects(boss);
            if (!unit.IsDisposed && unit.Descriptor.State.IsDead)
                TriggerPartner(boss, 0f);
        }

        public void HandleUnitLifeStateChanged(UnitEntityData unit, UnitLifeState prevLifeState)
        {
            if (unit?.Descriptor?.State.IsDead == true)
                HandleUnitLeaveCombat(unit);
        }

        public void OnEventAboutToTrigger(RuleDealDamage evt) { }

        public void OnEventDidTrigger(RuleDealDamage evt)
        {
            if (evt == null || evt.IsFake || evt.Result <= 0 || !TryGetActive(evt.Target, out var boss) || boss.Breaking)
                return;

            int maxHp = Math.Max(1, boss.Unit.Stats.HitPoints.ModifiedValue);
            float ratio = (float)boss.Unit.Descriptor.HPLeft / maxHp;
            if (boss.Def.PartnerBossId != BossId.None)
            {
                TriggerPartner(boss, ratio);
                return;
            }
            while (BossPhaseMachine.EvaluateHpTransition(boss.Def, boss.State, ratio) is BossPhaseDefinition phase)
            {
                Transition(boss, phase);
                if (!TryGetActive(evt.Target, out var current) || current != boss)
                    return;
            }

            // A hit that crosses the threshold must also be able to break the newly raised shield.
            if (evt.Initiator?.IsPlayerFaction != true)
                return;
            if (boss.Def.CounterplayKind != BossCounterplayKind.None)
                HandleCounterplay(boss, evt);
            else if (boss.Def.BossId == BossId.Xanthir && s_Zone?.Owner == boss && evt.ResultList != null)
            {
                foreach (var hit in evt.ResultList)
                {
                    if (hit.FinalValue <= 0 || !(hit.Source is EnergyDamage energy))
                        continue;
                    bool first = !boss.State.SwarmEnergy.HasValue;
                    if (!BossPhaseMachine.TryScatterSwarm(boss.State, (int)energy.EnergyType))
                    {
                        if (first)
                        {
                            CombatFeedback.ShowBark(boss.Unit, "虫群松动 1/2，换元素！", "Swarm weakened 1/2, switch elements!");
                            CombatFeedback.LogBriefing("[虫群] 再用另一种元素伤害命中即可打断。", "[Swarm] Hit with a different element to interrupt.");
                        }
                        continue;
                    }
                    ClearZone();
                    CombatFeedback.ShowBark(boss.Unit, "虫群已驱散！", "Swarm dispersed!");
                    CombatFeedback.LogBriefing("[虫群] 两种元素驱散了虫群。", "[Swarm] Two elements dispersed the swarm.");
                    break;
                }
            }
        }

        public static void ApplyProgressiveSaveBonus(RuleSavingThrow evt)
        {
            if (!TryGetActive(evt?.Initiator, out var boss)
                || Main.Settings.BossDeathProtectionMode != BossDeathProtectionMode.PhaseDeathBreaker
                || (evt.Reason?.Caster ?? evt.Reason?.Context?.MaybeCaster)?.IsPlayerFaction != true)
                return;

            if (MentalResilienceRuntime.IsProtectedSave(evt, includeDeath: true))
                evt.SuccessBonus += BossPhaseMachine.GetProgressiveDeathCcSaveBonus(boss.State);
        }

        public static bool ShouldSkipMentalResilience(RuleSavingThrow evt)
        {
            if (!IconicEncounterRegistry.IsKnownBossBlueprint(evt?.Initiator))
                return false;
            if (!IconicEncounterRegistry.TryGetBossDefinition(evt.Initiator, out var def)
                || def.StorySensitive || def.PartnerBossId != BossId.None)
                return true;

            var context = evt.Reason?.Context;
            var desc = context?.SpellDescriptor ?? SpellDescriptor.None;
            var ability = context?.SourceAbility;
            return (desc & SpellDescriptor.Death) != 0 || (ability != null &&
                (ability.AssetGuid.ToString() == VanillaGuids.SpellPhantasmalKiller || ability.AssetGuid.ToString() == VanillaGuids.SpellWeird));
        }

        // Weird and Phantasmal Killer both roll Will then Fortitude and lack the Death descriptor.
        // Intercept the actual spell kill action, never a preliminary save or a scripted death.
        [HarmonyPatch(typeof(ContextActionKill), nameof(ContextActionKill.RunAction))]
        internal static class PhaseDeathBreakerPatch
        {
            [HarmonyPrefix]
            private static bool Prefix(ContextActionKill __instance)
            {
                try
                {
                    if (Main.IsEnabled && MentalResilienceRuntime.TryConsumeKill(__instance))
                        return false;
                    if (!Enabled || s_Bosses.Count == 0 || Main.Settings.BossDeathProtectionMode != BossDeathProtectionMode.PhaseDeathBreaker)
                        return true;
                    var context = __instance.Context;
                    if (context?.SourceAbility?.IsSpell != true || context.MaybeCaster?.IsPlayerFaction != true
                        || !TryGetActive(__instance.Target?.Unit, out var boss) || boss.Def.PartnerBossId != BossId.None
                        || boss.Def.StorySensitive || boss.Breaking || boss.Unit.State.Features.Immortality)
                        return true;

                    return !BreakPhase(boss, context.MaybeCaster);
                }
                catch (Exception ex)
                {
                    Main.LogError("Boss death-breaker skipped", ex);
                    return true;
                }
            }
        }

        private static bool BreakPhase(ActiveBoss boss, UnitEntityData caster)
        {
            var unit = boss.Unit;
            var result = BossPhaseMachine.EvaluateDeathBreaker(boss.Def, boss.State,
                Main.Settings.BossDeathProtectionMode, Now, unit.Descriptor.HPLeft, unit.Stats.HitPoints.ModifiedValue);
            if (!result.Intercepted)
                return false;

            boss.Breaking = true;
            try
            {
                if (result.BacklashDamage > 0)
                    ApplyDamage(caster, unit, new DirectDamage(DiceFormula.Zero, result.BacklashDamage), result.BacklashDamage);

                // Damage can synchronously start a cutscene or remove the actor.
                if (!TryGetActive(unit, out var current) || current != boss)
                    return true;

                if (result.BlockedByIcdOnly)
                {
                    ApplyBuff(unit, caster, EliteAffixBlueprints.BuffStaggeredBrief, 6f);
                    CombatFeedback.ShowBark(unit, "命匣冷却，踉跄 1 轮", "Phase cooldown, staggered for 1 round");
                    return true;
                }
                Transition(boss, result.ForcedPhase);
                RemoveShield(boss);
                ApplyBuff(unit, caster, EliteAffixBlueprints.BuffPhaseBreakerExposed, result.AcPenaltyDurationSeconds);
                unit.Commands?.InterruptAll(cmd => cmd is UnitUseAbility cast && !cast.IsActed);
                CombatFeedback.LogBriefing(
                    $"[命匣破阶] {unit.CharacterName} 护盾破碎，12 秒内 AC -4、物理减伤失效。后续即死及硬控豁免 +{result.NextProgressiveSaveBonus}。",
                    $"[Phase shattered] {unit.CharacterName} loses shield and physical DR, AC -4 for 12s. Death/CC saves +{result.NextProgressiveSaveBonus}.");
                return true;
            }
            finally
            {
                boss.Breaking = false;
            }
        }

        internal static void ApplyDamage(UnitEntityData source, UnitEntityData target, BaseDamage damage, int amount)
        {
            int cap = Math.Min(amount, target.Descriptor.HPLeft - 1);
            if (cap <= 0)
                return;
            damage.SetMaximum(cap);
            Rulebook.Trigger(new RuleDealDamage(source, target, damage)
            {
                DisableSneakDamage = true,
                DisablePrecisionDamage = true,
                IgnoreGrowthByDifficulty = true,
                MinHPAfterDamage = 1
            });
        }

        private static void HandleCounterplay(ActiveBoss boss, RuleDealDamage evt)
        {
            if (evt.ResultList == null)
                return;
            bool fire = boss.Def.CounterplayKind == BossCounterplayKind.SteamArmorMeltOnFire;
            var expected = fire ? DamageEnergyType.Fire : DamageEnergyType.Electricity;
            foreach (var hit in evt.ResultList)
            {
                if (hit.FinalValue <= 0 || !(hit.Source is EnergyDamage energy) || energy.EnergyType != expected)
                    continue;

                RemoveShield(boss);
                boss.Pending.Clear();
                if (s_Zone?.Owner == boss)
                    ClearZone();
                if (!fire)
                    foreach (var effect in boss.Effects)
                        if (effect.Blueprint == EliteAffixBlueprints.BuffWarCry)
                            RemoveIfAttached(effect);
                if (!BossPhaseMachine.TryTriggerCounterplay(boss.Def, boss.State, boss.Def.CounterplayKind, Now))
                    break;

                ApplyBuff(boss.Unit, evt.Initiator,
                    fire ? EliteAffixBlueprints.BuffSteamArmorMelt : EliteAffixBlueprints.BuffOverloadedCircuit, 12f);
                if (!fire)
                    ApplyBuff(boss.Unit, evt.Initiator, EliteAffixBlueprints.BuffStaggeredBrief, 6f);

                CombatFeedback.ShowBark(boss.Unit, fire ? "蒸汽融甲，AC -4" : "核心过载，AC -6、踉跄",
                    fire ? "Steam Armor Melt, AC -4" : "Core Overload, AC -6 and staggered");
                break;
            }
        }

        private static void RemoveShield(ActiveBoss boss)
        {
            foreach (var effect in boss.Effects)
                if (effect.Blueprint == EliteAffixBlueprints.BuffBossPhaseShield
                    || effect.Blueprint == EliteAffixBlueprints.BuffAbyssalDespair)
                    RemoveIfAttached(effect);
        }

        internal static Tactic? AvailableBonus(UnitEntityData unit)
        {
            if (!Main.Settings.EnableT2ActionPacks || !TryGetActive(unit, out var boss))
                return null;
            return BossPhaseMachine.AvailableBonus(boss.Def, boss.State, Now,
                Main.Settings.EnableSmallPartyProtection && PartyPowerSampler.CurrentReport.ActivePartyCount < 4);
        }

        private static void Transition(ActiveBoss boss, BossPhaseDefinition phase)
        {
            var unit = boss.Unit;
            if (!IsFighting(unit))
                return;

            if (BossPhaseMachine.IsCounterplayActive(boss.Def, boss.State, Now))
            {
                CombatFeedback.LogBriefing($"[反制] {unit.CharacterName} 的蓄力已被提前打断。",
                    $"[Counterplay] {unit.CharacterName}'s charge was interrupted in advance.");
                return;
            }

            if (phase.CleansesSoftCc)
                CleanseSoftSpellCc(unit);
            if (Main.Settings.EnablePhaseShields && phase.ShieldDurationSeconds > 0f)
                ApplyBuff(unit, unit, EliteAffixBlueprints.BuffBossPhaseShield, phase.ShieldDurationSeconds);

            var effect = phase.EffectKind;
            switch (effect)
            {
                case ShadowHuntPounce:
                    if (!CombatController.IsInTurnBasedCombat())
                        MarkHuntTarget(boss, phase);
                    break;
                case FallenOathSurge:
                    ApplyBuff(unit, unit, EliteAffixBlueprints.BuffFallenOath, 18f);
                    break;
                case AbyssalDespairSurge:
                    if (Main.Settings.EnablePhaseShields)
                        ApplyBuff(unit, unit, EliteAffixBlueprints.BuffAbyssalDespair, 12f);
                    break;
                case WarCry:
                case Hellfire:
                case ArcaneCoreChargeShield:
                    RallyGuards(unit);
                    break;
                case Mirage:
                case Mischief:
                    if (Main.Settings.EnablePhaseShields)
                        ApplyBuff(unit, unit, EliteAffixBlueprints.BuffAbyssalDespair, 6f);
                    break;
            }

            if (phase.TelegraphRadiusMeters > 0 && !CombatController.IsInTurnBasedCombat())
            {
                boss.Pending.Enqueue(phase, Now);
            }
            else if (effect != ShadowHuntPounce)
                CombatFeedback.ShowBark(unit, phase.BarkCn, phase.BarkEn);

            CombatFeedback.LogBriefing($"[阶段转换] {unit.CharacterName} · {phase.BarkCn}",
                $"[Boss Phase] {unit.CharacterName} · {phase.BarkEn}");
        }

        private static void TriggerPartner(ActiveBoss source, float partnerHpRatio)
        {
            if (source.Def.PartnerBossId == BossId.None)
                return;
            foreach (var partner in s_Bosses.Values)
            {
                if (partner.Def.BossId != source.Def.PartnerBossId || !TryGetActive(partner.Unit, out _))
                    continue;

                var phase = BossPhaseMachine.EvaluatePartnerTrigger(partner.Def, partner.State, partnerHpRatio);
                if (phase != null)
                    Transition(partner, phase);
                break;
            }
        }

        private static void RallyGuards(UnitEntityData source)
        {
            int guards = 0;
            for (int i = 0; i < source.Group.Count && guards < 2; i++)
            {
                var ally = source.Group[i];
                if (ally == source || !IsFighting(ally) || Vector3.Distance(ally.Position, source.Position) > 12f
                    || !source.HasLOS(ally))
                    continue;
                ApplyBuff(ally, source, EliteAffixBlueprints.BuffWarCry, 12f);
                guards++;
            }
        }

        public static void Tick()
        {
            if (!Enabled)
            {
                if (s_States.Count != 0)
                    ResetCombatState();
                return;
            }
            if (s_Bosses.Count == 0)
                return;
            var mode = Game.Instance.CurrentMode;
            bool cancelActions = CombatController.IsInTurnBasedCombat() || mode == GameModeType.Cutscene
                || mode == GameModeType.Dialog || mode == GameModeType.GameOver;
            if (cancelActions)
                ClearZone();
            foreach (var boss in s_Bosses.Values)
            {
                var actor = boss.Unit;
                if (actor.IsDisposed || !actor.IsInGame || !EnemyScope.IsEnemy(actor) || !Allowed(boss.Def))
                {
                    s_Bosses.Remove(actor);
                    ReleaseEffects(boss);
                    return;
                }
                // Wait until damage and counterplay have both resolved, including on re-entry.
                if (boss.State.TriggeredPhaseIds.Count > 0)
                    LazyUnitInjectorPatch.UnlockPhaseTactic(actor);
                if (cancelActions || actor.CutsceneControlledUnit?.GetCurrentlyActive() != null)
                {
                    if (s_Zone?.Owner == boss)
                        ClearZone();
                    boss.Pending.Clear();
                    StopHunt(boss);
                }
            }
            if (cancelActions || mode != GameModeType.Default || Game.Instance.IsPaused)
                return;

            float now = Now;
            if (Math.Abs(now - s_LastTick) < 0.15f)
                return;
            s_LastTick = now;

            var zone = s_Zone;
            if (zone != null)
            {
                if (!TryGetActive(zone.Owner.Unit, out _) ||
                    !zone.Marker.UpdateWarning(zone.TriggerAt - now, zone.Phase.TelegraphDelaySeconds))
                {
                    ClearZone();
                    zone.Owner.Pending.Clear();
                }
                else if (!zone.Owner.Unit.State.CanAct || now >= zone.TriggerAt)
                {
                    bool interrupted = !zone.Owner.Unit.State.CanAct;
                    ClearZone();
                    zone.Owner.Pending.FinishPulse(zone.Phase, now, interrupted);
                    if (interrupted)
                        CombatFeedback.LogBriefing($"[首领] {zone.Owner.Unit.CharacterName} 的蓄力已被打断，剩余连招取消。",
                            $"[Boss] {zone.Owner.Unit.CharacterName} was interrupted. Remaining pulses cancelled.");
                    else
                        Pulse(zone);
                }
            }

            foreach (var boss in s_Bosses.Values)
            {
                if (boss.Pursuit != null && (!boss.Pursuit.IsActive || !CanContinueHunt(boss)))
                    StopHunt(boss);
                var phase = boss.Pending.Ready(now);
                if (phase == null)
                    continue;
                if (!TryGetActive(boss.Unit, out _) || !boss.Unit.State.CanAct)
                {
                    boss.Pending.Clear();
                    StopHunt(boss);
                    continue;
                }
                if (phase.EffectKind == ShadowHuntPounce)
                {
                    boss.Pending.Advance(now);
                    if (CanContinueHunt(boss))
                    {
                        boss.HuntStartedAt = now;
                        boss.Pursuit = ApplyBuff(boss.Unit, boss.Unit, EliteAffixBlueprints.BuffShadowPursuit, BossPhaseMachine.HuntDuration);
                    }
                    else
                    {
                        StopHunt(boss);
                        CombatFeedback.ShowBark(boss.Unit, "暗影狩猎失败", "Shadow Hunt foiled");
                    }
                    break;
                }
                if (HasActiveTelegraph || EliteAffixRuntime.HasActiveTelegraph)
                    continue;

                string targetId = StartTelegraph(boss, phase, now);
                boss.Pending.Advance(now, targetId);
                break;
            }
        }

        private static void MarkHuntTarget(ActiveBoss boss, BossPhaseDefinition phase)
        {
            if (!Main.Settings.EnableBarks && !Main.Settings.EnableCombatLog)
                return;
            var target = ChooseTarget(boss, phase);
            if (target == null)
                return;
            boss.HuntTarget = target;
            boss.Pending.Enqueue(phase, Now);
            CombatFeedback.ShowBark(boss.Unit, $"猎物是 {target.CharacterName}！2 秒后追击",
                $"Hunting {target.CharacterName} in 2s!", 2f);
            CombatFeedback.ShowBark(target, "被锁定！靠近队友或躲避视线", "Marked! Find an ally or break sight", 2f);
            CombatFeedback.LogBriefing($"[暗影狩猎] 目标为 {target.CharacterName}，2 秒内躲避视线或让队友靠近至 3 米。",
                $"[Shadow Hunt] {target.CharacterName} is marked. Break sight or bring an ally within 3 m in 2s.");
        }

        private static bool CanContinueHunt(ActiveBoss boss)
        {
            var mark = boss.HuntTarget;
            if (!IsFighting(boss.Unit) || !boss.Unit.State.CanAct || !CanTarget(boss.Unit, mark))
                return false;

            foreach (var ally in Game.Instance.Player.PartyAndPets)
            {
                if (ally == mark || !IsValidTarget(ally) || !ally.State.CanAct)
                    continue;
                float distance = Vector3.Distance(ally.Position, mark.Position);
                if (BossPhaseMachine.CanGuardHunt(distance, ally.HasLOS(mark), ally.Get<UnitPartSummonedMonster>() != null))
                    return false;
            }
            return true;
        }

        private static void StopHunt(ActiveBoss boss)
        {
            boss.HuntTarget = null;
            RemoveIfAttached(boss.Pursuit);
            boss.Pursuit = null;
        }

        private static string StartTelegraph(ActiveBoss boss, BossPhaseDefinition phase, float now)
        {
            var source = boss.Unit;
            var effect = phase.EffectKind;
            if (effect == RuneSeal && !Main.Settings.EnableTempBuffSuppression)
                return null;

            var center = source.Position;
            var target = source;
            Vector3? direction = null;
            if (effect != FrostTideTelegraph && effect != SoulDrain && effect != Labyrinth && effect != ArcaneCoreChargeShield)
            {
                target = ChooseTarget(boss, phase);
                if (target == null)
                    return null;
                if (effect == ShadowBreath)
                {
                    var offset = target.Position - source.Position;
                    offset.y = 0;
                    direction = offset.sqrMagnitude > 0.01f ? offset.normalized : Vector3.forward;
                }
                else
                    center = target.Position;
            }

            var marker = GroundTelegraph.Show(center, phase.TelegraphRadiusMeters, direction);
            if (marker == null)
                return null;

            float delay = Math.Max(2.5f, phase.TelegraphDelaySeconds);
            s_Zone = new Zone
            {
                Owner = boss, Phase = phase, Center = center, Direction = direction,
                Marker = marker, TriggerAt = now + delay, Target = target
            };
            string cn = phase.BarkCn, en = phase.BarkEn;
            if (effect == FinalTide)
            {
                (s_Zone.Energy, cn, en) = boss.Pending.PulseIndex switch
                {
                    0 => (DamageEnergyType.Cold, "终焉之潮 · 冰霜", "Final Tide · Frost"),
                    1 => (DamageEnergyType.Fire, "终焉之潮 · 烈焰", "Final Tide · Fire"),
                    _ => (DamageEnergyType.Electricity, "终焉之潮 · 雷电", "Final Tide · Lightning")
                };
            }
            int count = BossTelegraphQueue.PulseCount(effect);
            string wave = count > 1 ? $" {boss.Pending.PulseIndex + 1}/{count}" : string.Empty;
            s_Zone.WarningCn = cn + wave;
            s_Zone.WarningEn = en + wave;
            CombatFeedback.ShowBark(source, $"【{cn}】{wave} {delay:F1} 秒", $"{en}{wave} ({delay:F1}s)", delay);
            CombatFeedback.LogBriefing($"[首领预警{wave}] {source.CharacterName} · {cn}。目标 {target.CharacterName}，{delay:F1} 秒后生效。",
                $"[Boss warning{wave}] {source.CharacterName} · {en}. Target {target.CharacterName}, resolves in {delay:F1}s.");
            return target.UniqueId;
        }

        private static bool CanTarget(UnitEntityData source, UnitEntityData unit)
        {
            return IsValidTarget(unit) && unit.Get<UnitPartSummonedMonster>() == null
                && Vector3.Distance(source.Position, unit.Position) <= 18f
                && source.CanAttack(unit) && source.HasLOS(unit) && !unit.InStealthFor(source.Group)
                && (!unit.State.HasCondition(UnitCondition.Invisible) || source.Descriptor.IsSeeInvisibility);
        }

        private static UnitEntityData ChooseTarget(ActiveBoss boss, BossPhaseDefinition phase)
        {
            var source = boss.Unit;
            var effect = phase.EffectKind;
            bool preferBuffs = effect == RuneSeal || (effect == Rift && boss.Def.BossId == BossId.Areelu);
            UnitEntityData best = null;
            float bestScore = float.NegativeInfinity;
            foreach (var unit in Game.Instance.Player.Party)
            {
                if (!CanTarget(source, unit))
                    continue;

                float distance = Vector3.Distance(unit.Position, source.Position);
                if (effect == ShadowBreath && distance > phase.TelegraphRadiusMeters)
                    continue;
                float score = boss.Pending.TargetScore(unit.UniqueId, distance);
                if (effect == ShadowHuntPounce)
                    score = BossPhaseMachine.HuntScore(distance, (float)unit.Descriptor.HPLeft / Math.Max(1, unit.Stats.HitPoints.ModifiedValue));
                else if (preferBuffs)
                    score += 20f * SquadBlackboard.CountDispellableBuffs(unit);
                if (score > bestScore)
                {
                    best = unit;
                    bestScore = score;
                }
            }
            return best;
        }

        internal static bool IsValidTarget(UnitEntityData unit)
        {
            return OnBattlefield(unit) && unit.IsPlayerFaction && !unit.State.IsUnconscious;
        }

        private static void CallGuards(ActiveBoss boss)
        {
            int count = BossPhaseMachine.GuardCount(boss.Def.BossId, Main.Settings.EnableBossGuards,
                Main.Settings.EnableSmallPartyProtection && PartyPowerSampler.CurrentReport.ActivePartyCount < 4);
            if (count == 0 || boss.Guards.Count > 0 || !IsFighting(boss.Unit))
                return;

            var summon = ResourcesLibrary.TryGetBlueprint<BlueprintUnit>(VanillaGuids.UnitHellhoundSummoned);
            if (summon == null)
                return;
            try
            {
                var center = boss.Unit.Position;
                FreePlaceSelector.PlaceSpawnPlaces(count, 1f, center);
                // Spawning can recursively reuse FreePlaceSelector's shared array.
                var spots = new Vector3[count];
                for (int i = 0; i < count; i++)
                    spots[i] = FreePlaceSelector.GetRelaxedPosition(i, true);
                foreach (var spot in spots)
                {
                    if (!TryGetActive(boss.Unit, out var current) || current != boss)
                        return;
                    if ((spot - center).sqrMagnitude > 36f || Math.Abs(spot.y - center.y) > 2f
                        || (ObstacleAnalyzer.TraceAlongNavmesh(center, spot) - spot).sqrMagnitude > 0.25f)
                        continue;
                    var rule = Rulebook.Trigger(new RuleSummonUnit(boss.Unit, summon, spot, new Rounds(3), 1));
                    if (rule.SummonedUnit?.Buffs?.GetBuff(Game.Instance.BlueprintRoot.SystemMechanics.SummonedUnitBuff) is Buff summonBuff)
                    {
                        if (s_Bosses.TryGetValue(boss.Unit, out var owner) && owner == boss)
                            boss.Guards.Add(summonBuff);
                        else
                            RemoveIfAttached(summonBuff);
                    }
                }
                if (boss.Guards.Count > 0)
                    CombatFeedback.LogBriefing($"[援军] {boss.Unit.CharacterName} 召来 {boss.Guards.Count} 只地狱犬，至多持续 3 轮。",
                        $"[Reinforcements] {boss.Unit.CharacterName} called {boss.Guards.Count} hellhounds for up to 3 rounds.");
            }
            catch (Exception ex)
            {
                Main.LogError("Skipped guard summon", ex);
            }
        }

        private static void Pulse(Zone zone)
        {
            var source = zone.Owner.Unit;
            CallGuards(zone.Owner);
            var effect = zone.Phase.EffectKind;
            var party = Game.Instance.Player.PartyAndPets;
            int amount = Math.Max(2, Math.Min(30, source.Blueprint.CR));
            for (int i = 0; i < party.Count; i++)
            {
                if (!TryGetActive(source, out var owner) || owner != zone.Owner)
                    break;
                var unit = party[i];
                if (!IsValidTarget(unit) || !source.CanAttack(unit))
                    continue;
                var offset = unit.Position - zone.Center;
                if (!BossPhaseMachine.InsideTelegraph(offset.x, offset.y, offset.z, zone.Phase.TelegraphRadiusMeters,
                    zone.Direction?.x, zone.Direction?.z))
                    continue;
                source.CheckLOS(unit.EyePosition, zone.Center, out _, out bool visible);
                if (!visible)
                    continue;

                DamageEnergyType energy;
                switch (effect)
                {
                    case FrostTideTelegraph:
                    case Labyrinth:
                    case Mirage:
                        ApplyBuff(unit, source, EliteAffixBlueprints.BuffStaggeredBrief, effect == FrostTideTelegraph ? 3f : 6f);
                        continue;
                    case RuneSeal:
                        if (Main.Settings.EnableTempBuffSuppression)
                            TempBuffSuppressionService.TrySuppressOneVisibleBuff(source, unit, 12f);
                        continue;
                    case Swarm:
                        energy = DamageEnergyType.Acid;
                        break;
                    case Storm:
                    case ArcaneCoreChargeShield:
                        energy = DamageEnergyType.Electricity;
                        break;
                    case Hellfire:
                        energy = DamageEnergyType.Fire;
                        break;
                    case Rift:
                    case Mischief:
                        energy = DamageEnergyType.Sonic;
                        break;
                    case FinalTide:
                        energy = zone.Energy;
                        break;
                    default:
                        energy = DamageEnergyType.NegativeEnergy;
                        break;
                }

                ApplyDamage(source, unit, new EnergyDamage(DiceFormula.Zero, amount, energy), amount);
            }
        }

        private static void CleanseSoftSpellCc(UnitEntityData unit)
        {
            const SpellDescriptor softCc = SpellDescriptor.Staggered | SpellDescriptor.Shaken | SpellDescriptor.MovementImpairing;
            var toRemove = new List<Buff>();
            foreach (var buff in unit.Buffs)
            {
                if (buff.IsFromSpell && !buff.IsNotDispelable && buff.Blueprint.Harmful
                    && ((buff.Context?.SpellDescriptor ?? SpellDescriptor.None) & softCc) != 0)
                    toRemove.Add(buff);
            }
            foreach (var buff in toRemove)
                buff.Remove();
        }

        private static Buff ApplyBuff(UnitEntityData target, UnitEntityData caster, BlueprintBuff bp, float durationSeconds)
        {
            if (target?.Buffs == null || bp == null || (!s_Bosses.TryGetValue(caster, out var boss)
                && !s_Bosses.TryGetValue(target, out boss)))
                return null;
            var buff = target.Buffs.AddBuff(bp, caster, TimeSpan.FromSeconds(durationSeconds));
            if (buff != null)
                boss.Effects.Add(buff);
            return buff;
        }
    }
}
