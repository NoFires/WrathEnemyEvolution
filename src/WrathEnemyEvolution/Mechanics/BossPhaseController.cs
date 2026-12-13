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
        IUnitLifeStateChanged,
        ITurnBasedModeHandler,
        ITurnBasedModeEnabledHandler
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
            public bool TbHuntPending;
            public TurnController TbHuntArmedTurn;
            public TurnBasedPrepTicket TbHuntTicket;
            public Buff TbPrepBuff;
            public string MischiefSeed;
            public bool BoastPunished;
            public bool PartnerDeathCalloutShown;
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
            public string RhythmHintCn, RhythmHintEn;
            public int WaveNumber;
            public int TotalWaves;
            public QuasitMischiefRoll? MischiefRoll;
            public bool IsTurnBased;
            public TurnController ArmedInTurn;
            public TurnBasedPrepTicket TbTicket;
            public TelegraphVisualStyle VisualStyle;
        }

        private static readonly Dictionary<UnitEntityData, ActiveBoss> s_Bosses = new Dictionary<UnitEntityData, ActiveBoss>();
        private static readonly Dictionary<BossId, BossRuntimeState> s_States = new Dictionary<BossId, BossRuntimeState>();
        private static Zone s_Zone;
        private static float s_LastTick = -999f;
        private static bool? s_LastTurnBasedMode;
        private static int s_CurrentTbRound;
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
                    float left = zone.IsTurnBased ? 0f : Math.Max(0f, zone.TriggerAt - now);
                    string timing = CombatHudPolicy.FormatTimingBadge(zone.IsTurnBased, false, left, zh);
                    text.Append(zh ? zone.WarningCn : zone.WarningEn);
                    if (zone.Target != boss.Unit && IsValidTarget(zone.Target) && zone.Target.IsVisibleForPlayer)
                        text.Append(" · ").Append(zone.Target.CharacterName);
                    text.Append(zone.Direction.HasValue ? " · 90° " : " · ").Append($"{zone.Phase.TelegraphRadiusMeters:0.#} m · {timing}");
                    if (def.BossId == BossId.Xanthir && state.SwarmEnergy.HasValue)
                    {
                        string elemName = BossFlavorPolicy.FormatEnergyName(state.SwarmEnergy.Value, zh);
                        text.Append(zh ? $" · 1/2 已记录{elemName} · 换元素" : $" · 1/2 {elemName} logged · Switch element");
                    }
                    text.AppendLine();
                    if (!string.IsNullOrEmpty(zone.RhythmHintCn))
                        text.AppendLine(zh ? zone.RhythmHintCn : zone.RhythmHintEn);
                }
                else if (IsValidTarget(boss.HuntTarget) && boss.HuntTarget.IsVisibleForPlayer)
                {
                    bool chasing = boss.Pursuit != null && !boss.Pursuit.IsDisposed && boss.Pursuit.IsActive;
                    bool isTbPending = !chasing && boss.TbHuntPending;
                    float left = chasing ? Math.Max(0f, boss.HuntStartedAt + BossPhaseMachine.HuntDuration - now) : boss.Pending.SecondsUntilCast(now);
                    string timing = CombatHudPolicy.FormatTimingBadge(isTbPending, false, left, zh);
                    text.Append(chasing ? (zh ? "追猎 " : "Pursuing ") : (zh ? "点名 " : "Marked ")).Append(boss.HuntTarget.CharacterName);
                    text.AppendLine(zh ? $" · {timing} · 3 米内护卫或脱离视野" : $" · {timing} · Guard within 3 m or break sight");
                }
                else if (boss.Pending.PeekNextPhase() is BossPhaseDefinition nextQueued
                    && nextQueued.EffectKind != ShadowHuntPounce
                    && (boss.Pending.SecondsUntilCast(now) > 0f
                        || TurnBasedCounterplayPolicy.ShouldUseTurnBasedFlow(
                            CombatController.IsInTurnBasedCombat(),
                            Main.Settings.EnableTurnBasedCounterplay)))
                {
                    bool tbPending = TurnBasedCounterplayPolicy.ShouldUseTurnBasedFlow(
                        CombatController.IsInTurnBasedCombat(),
                        Main.Settings.EnableTurnBasedCounterplay);
                    float waitSec = boss.Pending.SecondsUntilCast(now);
                    string timing = CombatHudPolicy.FormatTimingBadge(tbPending, false, waitSec, zh);
                    int totalWaves = BossTelegraphQueue.PulseCount(nextQueued.EffectKind);
                    var queuedLabel = BossFlavorPolicy.BuildWaveTelegraphLabel(nextQueued.EffectKind, boss.Pending.PulseIndex, totalWaves);
                    if (queuedLabel.IsMultiWave)
                    {
                        text.AppendLine(zh
                            ? $"下一波蓄力 · {queuedLabel.BadgeCn} · {timing}"
                            : $"Next wave charging · {queuedLabel.BadgeEn} · {timing}");
                    }
                    else
                    {
                        text.AppendLine(zh
                            ? $"蓄力准备中 · {nextQueued.BarkCn} · {timing}"
                            : $"Charging next attack · {nextQueued.BarkEn} · {timing}");
                    }
                }
                else if (next != null)
                    text.AppendLine(zh ? next.BarkCn : next.BarkEn);

                float mantleLeft = GetActiveBuffSeconds(boss.Unit, EliteAffixBlueprints.BuffShadowMantleDisrupted);
                if (mantleLeft > 0f)
                {
                    text.AppendLine(zh
                        ? $"<color=#74D7DA>猎手失势</color> · AC {BossFlavorPolicy.ShadowMantleDisruptedAcPenalty} · {mantleLeft:F1}s"
                        : $"<color=#74D7DA>Shadow Mantle Disrupted</color> · {BossFlavorPolicy.ShadowMantleDisruptedAcPenalty} AC · {mantleLeft:F1}s");
                }

                float boastLeft = GetActiveBuffSeconds(boss.Unit, EliteAffixBlueprints.BuffQuasitBoastExposed);
                if (boastLeft > 0f)
                {
                    text.AppendLine(zh
                        ? $"<color=#74D7DA>得意忘形破绽</color> · AC {BossFlavorPolicy.QuasitBoastAcPenalty} · {boastLeft:F1}s"
                        : $"<color=#74D7DA>Boastful Opening</color> · {BossFlavorPolicy.QuasitBoastAcPenalty} AC · {boastLeft:F1}s");
                }

                float swarmDispersedLeft = GetActiveBuffSeconds(boss.Unit, EliteAffixBlueprints.BuffXanthirSwarmDispersed);
                if (swarmDispersedLeft > 0f)
                {
                    text.AppendLine(zh
                        ? $"<color=#74D7DA>虫群溃散</color> · AC {BossFlavorPolicy.XanthirSwarmDispersedAcPenalty} · {swarmDispersedLeft:F1}s"
                        : $"<color=#74D7DA>Swarm Dispersed</color> · {BossFlavorPolicy.XanthirSwarmDispersedAcPenalty} AC · {swarmDispersedLeft:F1}s");
                }

                float fallenOathLeft = GetActiveBuffSeconds(boss.Unit, EliteAffixBlueprints.BuffFallenOath);
                if (fallenOathLeft > 0f)
                {
                    var duo = BossFlavorPolicy.BuildDrezenDuoReaction(BossId.StauntonVane, boss.PartnerDeathCalloutShown);
                    text.AppendLine(zh
                        ? $"{duo.BattleReportCn.TrimEnd('。')} · {fallenOathLeft:F1}s"
                        : $"{duo.BattleReportEn.TrimEnd('.')} · {fallenOathLeft:F1}s");
                }

                if (def.BossId == BossId.MinaghoDrezen)
                {
                    float despairLeft = GetActiveBuffSeconds(boss.Unit, EliteAffixBlueprints.BuffAbyssalDespair);
                    if (despairLeft > 0f)
                    {
                        var duo = BossFlavorPolicy.BuildDrezenDuoReaction(BossId.MinaghoDrezen, boss.PartnerDeathCalloutShown);
                        text.AppendLine(zh
                            ? $"{duo.BattleReportCn.TrimEnd('。')} · {despairLeft:F1}s"
                            : $"{duo.BattleReportEn.TrimEnd('.')} · {despairLeft:F1}s");
                    }
                }

                if (BossPhaseMachine.IsCounterplayActive(def, state, now))
                {
                    float left = Math.Max(0f, def.CounterplayIcdSeconds - (now - state.LastCounterplaySeconds));
                    if (def.BossId == BossId.WaterElemental)
                    {
                        text.AppendLine(zh
                            ? $"<color=#74D7DA>蒸汽融甲</color> · AC {BossFlavorPolicy.WaterElementalSteamMeltAcPenalty} · 潮汐压制 · {left:F1}s"
                            : $"<color=#74D7DA>Steam Armor Melt</color> · {BossFlavorPolicy.WaterElementalSteamMeltAcPenalty} AC · Tide suppressed · {left:F1}s");
                    }
                    else if (def.BossId == BossId.HundredFaces)
                    {
                        text.AppendLine(zh
                            ? $"<color=#74D7DA>核心过载</color> · AC {BossFlavorPolicy.HundredFaceOverloadAcPenalty} · 链状闪电锁死 · {left:F1}s"
                            : $"<color=#74D7DA>Core Overload</color> · {BossFlavorPolicy.HundredFaceOverloadAcPenalty} AC · Chain Lightning locked · {left:F1}s");
                    }
                    else
                    {
                        bool fire = def.CounterplayKind == BossCounterplayKind.SteamArmorMeltOnFire;
                        text.Append(fire ? (zh ? "蒸汽融甲" : "Steam Armor Melt") : (zh ? "核心过载" : "Core Overload")).AppendLine($" · {left:F1}s");
                    }
                }
            }
        }

        internal static void CollectHudEntries(List<CombatHudEntry> output, bool zh)
        {
            if (!Enabled || s_Bosses.Count == 0 || output == null)
                return;

            float now = Now;
            foreach (var boss in s_Bosses.Values)
            {
                if (!TryGetActive(boss.Unit, out _) || !boss.Unit.IsVisibleForPlayer)
                    continue;

                var def = boss.Def;
                var state = boss.State;

                // 1. Active boss telegraph
                if (s_Zone?.Owner == boss)
                {
                    var zone = s_Zone;
                    float left = zone.IsTurnBased ? 0f : Math.Max(0f, zone.TriggerAt - now);
                    string title = boss.Unit.CharacterName + " · " + (zh ? zone.WarningCn : zone.WarningEn);
                    string hint;
                    if (def.BossId == BossId.Xanthir && zone.Phase?.EffectKind == Swarm)
                    {
                        if (state.SwarmEnergy.HasValue)
                        {
                            string elem = BossFlavorPolicy.FormatEnergyName(state.SwarmEnergy.Value, zh);
                            hint = zh
                                ? $"1/2 已记录{elem} · 换另一种元素驱散虫群"
                                : $"1/2 {elem} -> switch element to disperse swarm";
                        }
                        else
                        {
                            hint = zh
                                ? "用两种不同元素伤害驱散虫群（本体破防 AC -4）"
                                : "Hit with 2 different elements to disperse swarm (-4 AC)";
                        }
                    }
                    else if (def.BossId == BossId.WaterElemental)
                    {
                        hint = zh
                            ? "火焰命中可融甲（AC -4）并打断极寒潮汐"
                            : "Fire hit melts armor (-4 AC) & stops Frost Tide";
                    }
                    else if (def.BossId == BossId.HundredFaces)
                    {
                        hint = zh
                            ? "闪电命中可过载核心（AC -6）并打断放电"
                            : "Electricity hit overloads core (-6 AC) & interrupts";
                    }
                    else if (!string.IsNullOrEmpty(zone.RhythmHintCn))
                    {
                        hint = zh ? zone.RhythmHintCn : zone.RhythmHintEn;
                    }
                    else
                    {
                        hint = zone.IsTurnBased
                            ? (zh
                                ? $"本回合撤出 {zone.Phase.TelegraphRadiusMeters:0.#}m 预警区或硬控打断"
                                : $"Evacuate {zone.Phase.TelegraphRadiusMeters:0.#}m zone or CC-interrupt this round")
                            : (zh
                                ? $"撤出 {zone.Phase.TelegraphRadiusMeters:0.#}m 预警区或硬控打断"
                                : $"Leave {zone.Phase.TelegraphRadiusMeters:0.#}m zone or CC-interrupt");
                    }

                    output.Add(new CombatHudEntry(
                        CombatHudCategory.BossTelegraph,
                        zone.VisualStyle,
                        title,
                        hint,
                        CombatHudPolicy.FormatTimingBadge(zone.IsTurnBased, false, left, zh),
                        zone.IsTurnBased ? 100f : Math.Max(0f, 30f - left)));
                }

                // 2. Active Playful Darkness mark or pursuit
                if (IsValidTarget(boss.HuntTarget) && boss.HuntTarget.IsVisibleForPlayer)
                {
                    bool chasing = boss.Pursuit != null && !boss.Pursuit.IsDisposed && boss.Pursuit.IsActive;
                    bool isTbPending = !chasing && boss.TbHuntPending;
                    float left = chasing
                        ? Math.Max(0f, boss.HuntStartedAt + BossPhaseMachine.HuntDuration - now)
                        : boss.Pending.SecondsUntilCast(now);
                    output.Add(new CombatHudEntry(
                        CombatHudCategory.PlayfulDarknessHunt,
                        TelegraphVisualStyle.Shadow,
                        (zh ? "暗影狩猎 → " : "Shadow Hunt -> ") + boss.HuntTarget.CharacterName,
                        zh ? "3m内非召唤队友护卫或脱离视野" : "Guard within 3m (non-summon) or break LOS",
                        CombatHudPolicy.FormatTimingBadge(isTbPending, false, left, zh),
                        isTbPending ? 90f : (chasing ? 85f : Math.Max(0f, 30f - left))));
                }

                // 3. Active boss vulnerability / counterplay windows
                float mantleLeft = GetActiveBuffSeconds(boss.Unit, EliteAffixBlueprints.BuffShadowMantleDisrupted);
                if (mantleLeft > 0f)
                {
                    output.Add(new CombatHudEntry(
                        CombatHudCategory.BossCounterWindow,
                        TelegraphVisualStyle.Shadow,
                        zh ? $"{boss.Unit.CharacterName} · 猎手失势" : $"{boss.Unit.CharacterName} · Mantle Disrupted",
                        zh ? $"暗影斗篷动摇 · AC {BossFlavorPolicy.ShadowMantleDisruptedAcPenalty} · 趁机集火"
                           : $"Shadow mantle shaken · {BossFlavorPolicy.ShadowMantleDisruptedAcPenalty} AC · Focus fire",
                        CombatHudPolicy.FormatTimingBadge(false, false, mantleLeft, zh),
                        mantleLeft,
                        "#74D7DA"));
                }

                float boastLeft = GetActiveBuffSeconds(boss.Unit, EliteAffixBlueprints.BuffQuasitBoastExposed);
                if (boastLeft > 0f)
                {
                    output.Add(new CombatHudEntry(
                        CombatHudCategory.BossCounterWindow,
                        TelegraphVisualStyle.Mischief,
                        zh ? $"{boss.Unit.CharacterName} · 炫耀破绽" : $"{boss.Unit.CharacterName} · Boastful Opening",
                        zh ? $"AC {BossFlavorPolicy.QuasitBoastAcPenalty} · 集火惩罚触发破局奖励"
                           : $"{BossFlavorPolicy.QuasitBoastAcPenalty} AC · Punish now for payoff",
                        CombatHudPolicy.FormatTimingBadge(false, false, boastLeft, zh),
                        boastLeft,
                        "#74D7DA"));
                }

                float swarmDispersedLeft = GetActiveBuffSeconds(boss.Unit, EliteAffixBlueprints.BuffXanthirSwarmDispersed);
                if (swarmDispersedLeft > 0f)
                {
                    output.Add(new CombatHudEntry(
                        CombatHudCategory.BossCounterWindow,
                        TelegraphVisualStyle.Acid,
                        zh ? $"{boss.Unit.CharacterName} · 虫群溃散" : $"{boss.Unit.CharacterName} · Swarm Dispersed",
                        zh ? $"本体暴露 · AC {BossFlavorPolicy.XanthirSwarmDispersedAcPenalty} · 趁机爆发"
                           : $"Host exposed · {BossFlavorPolicy.XanthirSwarmDispersedAcPenalty} AC · Burst now",
                        CombatHudPolicy.FormatTimingBadge(false, false, swarmDispersedLeft, zh),
                        swarmDispersedLeft,
                        "#74D7DA"));
                }

                if (BossPhaseMachine.IsCounterplayActive(def, state, now))
                {
                    float left = Math.Max(0f, def.CounterplayIcdSeconds - (now - state.LastCounterplaySeconds));
                    bool fire = def.CounterplayKind == BossCounterplayKind.SteamArmorMeltOnFire;
                    output.Add(new CombatHudEntry(
                        CombatHudCategory.BossCounterWindow,
                        fire ? TelegraphVisualStyle.Fire : TelegraphVisualStyle.Lightning,
                        fire
                            ? (zh ? $"{boss.Unit.CharacterName} · 蒸汽融甲" : $"{boss.Unit.CharacterName} · Steam Armor Melt")
                            : (zh ? $"{boss.Unit.CharacterName} · 核心过载" : $"{boss.Unit.CharacterName} · Core Overload"),
                        fire
                            ? (zh ? $"AC {BossFlavorPolicy.WaterElementalSteamMeltAcPenalty} · 极寒潮汐压制中"
                                  : $"{BossFlavorPolicy.WaterElementalSteamMeltAcPenalty} AC · Frost Tide suppressed")
                            : (zh ? $"AC {BossFlavorPolicy.HundredFaceOverloadAcPenalty} · 链状闪电封锁中"
                                  : $"{BossFlavorPolicy.HundredFaceOverloadAcPenalty} AC · Chain Lightning locked"),
                        CombatHudPolicy.FormatTimingBadge(false, false, left, zh),
                        left,
                        "#74D7DA"));
                }

                float fallenOathLeft = GetActiveBuffSeconds(boss.Unit, EliteAffixBlueprints.BuffFallenOath);
                if (fallenOathLeft > 0f)
                {
                    output.Add(new CombatHudEntry(
                        CombatHudCategory.BossCounterWindow,
                        TelegraphVisualStyle.Fire,
                        zh ? $"{boss.Unit.CharacterName} · 堕落圣誓" : $"{boss.Unit.CharacterName} · Fallen Oath",
                        zh ? $"舍防狂攻 · AC {BossFlavorPolicy.FallenOathRecklessAcPenalty} · 趁机转火"
                           : $"Reckless Opening · {BossFlavorPolicy.FallenOathRecklessAcPenalty} AC · Focus down",
                        CombatHudPolicy.FormatTimingBadge(false, false, fallenOathLeft, zh),
                        fallenOathLeft));
                }

                if (def.BossId == BossId.MinaghoDrezen)
                {
                    float despairLeft = GetActiveBuffSeconds(boss.Unit, EliteAffixBlueprints.BuffAbyssalDespair);
                    if (despairLeft > 0f)
                    {
                        output.Add(new CombatHudEntry(
                            CombatHudCategory.BossCounterWindow,
                            TelegraphVisualStyle.Arcane,
                            zh ? $"{boss.Unit.CharacterName} · 深渊绝望" : $"{boss.Unit.CharacterName} · Abyssal Despair",
                            zh ? $"+{BossFlavorPolicy.AbyssalDespairNaturalArmorBonus} 天生甲 · 接触攻击绕过并打断定身"
                               : $"+{BossFlavorPolicy.AbyssalDespairNaturalArmorBonus} Nat AC · Touch attacks bypass; interrupt Hold",
                            CombatHudPolicy.FormatTimingBadge(false, false, despairLeft, zh),
                            despairLeft));
                    }
                }
            }
        }

        internal static float HuntWeight(UnitEntityData actor, UnitEntityData target, float now)
        {
            if (s_Bosses.Count == 0 || !s_Bosses.TryGetValue(actor, out var boss)
                || boss.Pursuit == null || boss.Pursuit.IsDisposed || !boss.Pursuit.IsActive
                || !Enabled || !IsValidTarget(boss.HuntTarget))
                return 1f;
            return BossPhaseMachine.HuntWeight(now, boss.HuntStartedAt, target == boss.HuntTarget);
        }

        public static void ResetCombatState()
        {
            ClearZone();
            s_States.Clear();
            s_LastTick = -999f;
            s_LastTurnBasedMode = null;
            s_CurrentTbRound = 0;
            if (s_Bosses.Count == 0)
                return;

            var active = new List<ActiveBoss>(s_Bosses.Values);
            s_Bosses.Clear();
            foreach (var boss in active)
                ReleaseEffects(boss);
        }

        private static void RemoveIfAttached(Buff buff)
        {
            if (buff?.IsAttached == true && !buff.IsDisposed && buff.Owner?.Unit?.IsDisposed == false)
                buff.Remove();
        }

        private static void RemovePrepBuff(ActiveBoss boss)
        {
            if (boss == null)
                return;
            RemoveIfAttached(boss.TbPrepBuff);
            boss.TbPrepBuff = null;
        }

        private static void ReleaseEffects(ActiveBoss boss)
        {
            if (s_Zone?.Owner == boss)
                ClearZone();
            RemovePrepBuff(boss);
            boss.TbHuntPending = false;
            boss.TbHuntArmedTurn = null;
            boss.TbHuntTicket = default;
            foreach (var effect in boss.Effects)
                RemoveIfAttached(effect);
            foreach (var guard in boss.Guards)
                RemoveIfAttached(guard);
        }

        private static int GetCurrentTbRound()
        {
            int controllerRound = Game.Instance?.TurnBasedCombatController?.RoundNumber ?? 0;
            return Math.Max(s_CurrentTbRound, Math.Max(0, controllerRound));
        }

        private static void ReconcileTurnBasedTransition()
        {
            bool currentTb = CombatController.IsInTurnBasedCombat();
            var transition = TurnBasedCounterplayPolicy.ReconcileModeSwitch(s_LastTurnBasedMode, currentTb);
            s_LastTurnBasedMode = currentTb;
            if (transition == TurnBasedModeTransition.None)
                return;

            if (transition == TurnBasedModeTransition.EnteredTurnBased
                || transition == TurnBasedModeTransition.ExitedTurnBased)
            {
                s_CurrentTbRound = 0;
            }

            if (s_Zone != null && TurnBasedCounterplayPolicy.ShouldClearActiveZoneOnTransition(transition, s_Zone.IsTurnBased))
                ClearZone();

            foreach (var boss in s_Bosses.Values)
            {
                if (transition == TurnBasedModeTransition.EnteredTurnBased)
                {
                    if (s_Zone?.Owner != boss)
                        boss.Pending.Clear();
                    if (!boss.TbHuntPending)
                        StopHunt(boss);
                }
                else if (transition == TurnBasedModeTransition.ExitedTurnBased)
                {
                    boss.Pending.Clear();
                    RemovePrepBuff(boss);
                    if (boss.TbHuntPending)
                        StopHunt(boss);
                    else
                        boss.TbHuntArmedTurn = null;
                }
            }
        }

        internal static void CancelTurnBasedState()
        {
            if (s_Zone != null && s_Zone.IsTurnBased)
                ClearZone();
            bool inTb = CombatController.IsInTurnBasedCombat();
            foreach (var boss in s_Bosses.Values)
            {
                RemovePrepBuff(boss);
                if (boss.TbHuntPending)
                    StopHunt(boss);
                else
                    boss.TbHuntArmedTurn = null;
                if (inTb)
                    boss.Pending.Clear();
            }
        }

        public void HandleSurpriseRoundStarted()
        {
            ReconcileTurnBasedTransition();
            s_CurrentTbRound = 0;
        }

        public void HandleRoundStarted(int round)
        {
            ReconcileTurnBasedTransition();
            if (CombatController.IsInTurnBasedCombat())
                s_CurrentTbRound = Math.Max(0, round);
        }

        public void HandleTurnStarted(UnitEntityData unit)
        {
            if (!Enabled || !Main.Settings.EnableTurnBasedCounterplay || !CombatController.IsInTurnBasedCombat()
                || unit == null || unit.IsDisposed)
                return;

            ReconcileTurnBasedTransition();
            if (!s_Bosses.TryGetValue(unit, out var boss))
                return;

            float now = Now;
            TurnController currentTurn = Game.Instance?.TurnBasedCombatController?.CurrentTurn;
            // Step 1: Resolve or interrupt active TB telegraph owned by this boss.
            if (s_Zone != null && s_Zone.IsTurnBased && s_Zone.Owner == boss)
            {
                if (s_Zone.ArmedInTurn != null && ReferenceEquals(s_Zone.ArmedInTurn, currentTurn))
                    return;

                bool ownerFighting = TryGetActive(boss.Unit, out _);
                bool ownerCanAct = ownerFighting && boss.Unit.State.CanAct;
                var decision = TurnBasedCounterplayPolicy.EvaluateOwnerTurnStart(
                    s_Zone.TbTicket,
                    unit.UniqueId,
                    true,
                    ownerFighting,
                    ownerCanAct);

                if (decision.Action == TurnBasedResolutionAction.CancelSilently)
                {
                    ClearZone();
                    if (decision.CancelFollowUpWaves)
                        boss.Pending.Clear();
                }
                else if (decision.Action == TurnBasedResolutionAction.InterruptWithPayoff)
                {
                    InterruptBossTelegraph(s_Zone, now);
                }
                else if (decision.Action == TurnBasedResolutionAction.Resolve)
                {
                    var zone = s_Zone;
                    ClearZone();
                    zone.Owner.Pending.FinishPulse(zone.Phase, now, interrupted: false);
                    Pulse(zone);
                    if (boss.Pending.HasPending
                        && TryGetActive(boss.Unit, out _)
                        && boss.Unit.State.CanAct
                        && !HasActiveTelegraph
                        && !EliteAffixRuntime.HasActiveTelegraph)
                    {
                        TryArmNextTurnBasedTelegraph(boss);
                    }
                }
                return;
            }

            // Step 2: Evaluate pending TB Shadow Hunt on Playful Darkness's next turn.
            if (boss.TbHuntPending)
            {
                if (boss.TbHuntArmedTurn != null && ReferenceEquals(boss.TbHuntArmedTurn, currentTurn))
                    return;

                bool ownerFighting = TryGetActive(boss.Unit, out _);
                bool ownerCanAct = ownerFighting && boss.Unit.State.CanAct;
                var decision = TurnBasedCounterplayPolicy.EvaluateOwnerTurnStart(
                    boss.TbHuntTicket,
                    unit.UniqueId,
                    true,
                    ownerFighting,
                    ownerCanAct);

                if (decision.Action == TurnBasedResolutionAction.CancelSilently)
                {
                    StopHunt(boss);
                }
                else if (decision.Action == TurnBasedResolutionAction.Resolve)
                {
                    boss.TbHuntPending = false;
                    boss.TbHuntArmedTurn = null;
                    boss.TbHuntTicket = default;
                    RemovePrepBuff(boss);
                    if (!IsValidTarget(boss.HuntTarget))
                    {
                        StopHunt(boss);
                    }
                    else if (CanContinueHunt(boss))
                    {
                        boss.HuntStartedAt = now;
                        boss.Pursuit = ApplyBuff(boss.Unit, boss.Unit, EliteAffixBlueprints.BuffShadowPursuit, BossPhaseMachine.HuntDuration);
                        if (boss.Pursuit == null)
                            StopHunt(boss);
                        else
                            CombatFeedback.ShowBark(boss.Unit, "暗影追猎启动！", "Shadow Pursuit active!", 2.5f);
                    }
                    else
                    {
                        HandleShadowHuntFoiled(boss, ClassifyHuntFoilReason(boss));
                    }
                }
                return;
            }

            // Step 3: Arm any queued wave/phase deferred while another telegraph held the active slot.
            if (s_Zone == null && boss.Pending.HasPending
                && !EliteAffixRuntime.HasActiveTelegraph
                && TryGetActive(boss.Unit, out _)
                && boss.Unit.State.CanAct)
            {
                TryArmNextTurnBasedTelegraph(boss);
            }
        }

        public void HandleUnitControlChanged(UnitEntityData unit) { }
        public void HandleUnitNotSurprised(UnitEntityData unit, RuleSkillCheck perceptionCheck) { }
        public void HandleTurnBasedModeStateChanged(bool enabled) => ReconcileTurnBasedTransition();
        public void UpdateMandatoryTurnBasedModeState() => ReconcileTurnBasedTransition();

        private static float GetActiveBuffSeconds(UnitEntityData unit, BlueprintBuff bp)
        {
            if (unit == null || unit.IsDisposed || unit.Buffs == null || bp == null)
                return 0f;
            var buff = unit.Buffs.GetBuff(bp);
            if (buff == null || !buff.IsAttached || buff.IsDisposed || !buff.IsActive)
                return 0f;
            double left = buff.TimeLeft.TotalSeconds;
            return left > 0d ? (float)left : 0f;
        }

        private static bool IsBuffActive(UnitEntityData unit, BlueprintBuff bp) =>
            GetActiveBuffSeconds(unit, bp) > 0f;

        private static void ClearZone()
        {
            var zone = s_Zone;
            if (zone != null)
            {
                if (zone.Owner?.Def?.BossId == BossId.Xanthir && zone.Phase?.EffectKind == Swarm)
                    zone.Owner.State.SwarmEnergy = null;
                if (zone.IsTurnBased)
                    RemovePrepBuff(zone.Owner);
                zone.ArmedInTurn = null;
                zone.Marker?.Dispose();
            }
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

            ReconcileTurnBasedTransition();

            // Fight variants (e.g. Areelu's demonic form) share progress across actor swaps.
            bool first = !s_States.TryGetValue(def.BossId, out var state);
            if (first)
            {
                state = new BossRuntimeState { UnitId = unit.UniqueId, BossId = def.BossId };
                s_States.Add(def.BossId, state);
            }
            var boss = new ActiveBoss
            {
                Unit = unit,
                Def = def,
                State = state,
                MischiefSeed = FormattableString.Invariant($"{unit.UniqueId}:{Math.Round(Now, 1)}")
            };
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
            if (unit != null && !unit.IsDisposed && unit.Descriptor?.State.IsDead == true)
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
            if (boss.Def.BossId == BossId.PatheticQuasit && !boss.BoastPunished
                && IsBuffActive(boss.Unit, EliteAffixBlueprints.BuffQuasitBoastExposed))
            {
                boss.BoastPunished = true;
                var (barkCn, barkEn, detailCn, detailEn) = BossFlavorPolicy.GetQuasitBoastPunishFeedback();
                CounterplayPayoffRuntime.TryTrigger(
                    CounterplayTriggerKind.BossTelegraphInterrupted,
                    boss.Unit,
                    evt.Initiator,
                    detailCn: detailCn,
                    detailEn: detailEn);
                CombatFeedback.ShowBark(boss.Unit, barkCn, barkEn);
            }
            if (boss.Def.CounterplayKind != BossCounterplayKind.None)
                HandleCounterplay(boss, evt);
            else if (boss.Def.BossId == BossId.Xanthir && s_Zone?.Owner == boss && s_Zone.Phase?.EffectKind == Swarm && evt.ResultList != null)
            {
                foreach (var hit in evt.ResultList)
                {
                    if (hit.FinalValue <= 0 || !(hit.Source is EnergyDamage energy))
                        continue;
                    int energyType = (int)energy.EnergyType;
                    int? prevEnergy = boss.State.SwarmEnergy;
                    if (!BossPhaseMachine.TryScatterSwarm(boss.State, energyType))
                    {
                        if (!prevEnergy.HasValue)
                        {
                            var step = BossFlavorPolicy.BuildXanthirSwarmStepFeedback(energyType, null);
                            CombatFeedback.LogBriefing($"[虫群] {step.LogCn}", $"[Swarm] {step.LogEn}");
                            CombatFeedback.ShowBark(boss.Unit, step.BarkCn, step.BarkEn);
                        }
                        continue;
                    }

                    var dispersed = BossFlavorPolicy.BuildXanthirSwarmStepFeedback(prevEnergy ?? energyType, energyType);
                    ClearZone();
                    boss.State.SwarmEnergy = null;
                    ApplyBuff(boss.Unit, evt.Initiator, EliteAffixBlueprints.BuffXanthirSwarmDispersed, BossFlavorPolicy.XanthirSwarmDispersedSeconds);
                    CombatFeedback.LogBriefing($"[虫群] {dispersed.LogCn}", $"[Swarm] {dispersed.LogEn}");
                    CounterplayPayoffRuntime.TryTrigger(
                        CounterplayTriggerKind.XanthirSwarmDispersed,
                        boss.Unit,
                        evt.Initiator,
                        detailCn: dispersed.PayoffDetailCn,
                        detailEn: dispersed.PayoffDetailEn);
                    CombatFeedback.ShowBark(boss.Unit, dispersed.BarkCn, dispersed.BarkEn);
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

                bool hadActiveOrPending = s_Zone?.Owner == boss || boss.Pending.HasPending;
                RemoveShield(boss);
                boss.Pending.Clear();
                if (s_Zone?.Owner == boss)
                    ClearZone();
                RemovePrepBuff(boss);
                int disarmedGuards = 0;
                if (!fire)
                {
                    foreach (var effect in boss.Effects)
                    {
                        if (effect?.Blueprint == EliteAffixBlueprints.BuffWarCry
                            && effect.IsAttached && !effect.IsDisposed && effect.Owner?.Unit?.IsDisposed == false)
                        {
                            effect.Remove();
                            disarmedGuards++;
                        }
                    }
                }
                if (!BossPhaseMachine.TryTriggerCounterplay(boss.Def, boss.State, boss.Def.CounterplayKind, Now))
                    break;

                ApplyBuff(boss.Unit, evt.Initiator,
                    fire ? EliteAffixBlueprints.BuffSteamArmorMelt : EliteAffixBlueprints.BuffOverloadedCircuit, 12f);
                if (!fire)
                    ApplyBuff(boss.Unit, evt.Initiator, EliteAffixBlueprints.BuffStaggeredBrief, 6f);

                var fb = fire
                    ? BossFlavorPolicy.BuildWaterElementalSteamFeedback(hadActiveOrPending, boss.Def.CounterplayIcdSeconds)
                    : BossFlavorPolicy.BuildHundredFaceOverloadFeedback(hadActiveOrPending, disarmedGuards, boss.Def.CounterplayIcdSeconds);

                CombatFeedback.LogBriefing($"[元素反制] {fb.LogCn}", $"[Elemental Counterplay] {fb.LogEn}");
                if (evt.Initiator?.IsPlayerFaction == true)
                {
                    CounterplayPayoffRuntime.TryTrigger(
                        fire ? CounterplayTriggerKind.WaterElementalSteamMelt : CounterplayTriggerKind.HundredFaceCoreOverload,
                        boss.Unit,
                        evt.Initiator,
                        detailCn: fb.PayoffDetailCn,
                        detailEn: fb.PayoffDetailEn);
                }
                CombatFeedback.ShowBark(boss.Unit, fb.BarkCn, fb.BarkEn);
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

        private static void Transition(ActiveBoss boss, BossPhaseDefinition phase, bool partnerDefeated = false)
        {
            var unit = boss.Unit;
            if (!IsFighting(unit))
                return;

            ReconcileTurnBasedTransition();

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

            bool isTb = CombatController.IsInTurnBasedCombat();
            bool tbFlow = TurnBasedCounterplayPolicy.ShouldUseTurnBasedFlow(isTb, Main.Settings.EnableTurnBasedCounterplay);
            var effect = phase.EffectKind;
            DrezenDuoReaction? duoReaction = null;
            switch (effect)
            {
                case ShadowHuntPounce:
                    if (!isTb)
                        MarkHuntTarget(boss, phase, turnBased: false);
                    else if (tbFlow)
                        MarkHuntTarget(boss, phase, turnBased: true);
                    break;
                case FallenOathSurge:
                    ApplyBuff(unit, unit, EliteAffixBlueprints.BuffFallenOath, 18f);
                    duoReaction = BossFlavorPolicy.BuildDrezenDuoReaction(boss.Def.BossId, partnerDefeated);
                    break;
                case AbyssalDespairSurge:
                    if (Main.Settings.EnablePhaseShields)
                        ApplyBuff(unit, unit, EliteAffixBlueprints.BuffAbyssalDespair, 12f);
                    duoReaction = BossFlavorPolicy.BuildDrezenDuoReaction(boss.Def.BossId, partnerDefeated);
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

            string barkCn = duoReaction?.Valid == true ? duoReaction.Value.BarkCn : phase.BarkCn;
            string barkEn = duoReaction?.Valid == true ? duoReaction.Value.BarkEn : phase.BarkEn;
            string logCn = duoReaction?.Valid == true ? duoReaction.Value.LogCn : phase.BarkCn;
            string logEn = duoReaction?.Valid == true ? duoReaction.Value.LogEn : phase.BarkEn;

            if (phase.TelegraphRadiusMeters > 0)
            {
                if (!isTb)
                {
                    boss.Pending.Enqueue(phase, Now);
                }
                else if (tbFlow)
                {
                    boss.Pending.Enqueue(phase, Now);
                    if (HasActiveTelegraph || EliteAffixRuntime.HasActiveTelegraph || !TryArmNextTurnBasedTelegraph(boss))
                        CombatFeedback.ShowBark(unit, barkCn, barkEn);
                }
                else
                {
                    CombatFeedback.ShowBark(unit, barkCn, barkEn);
                }
            }
            else if (effect != ShadowHuntPounce)
                CombatFeedback.ShowBark(unit, barkCn, barkEn);

            CombatFeedback.LogBriefing($"[阶段转换] {unit.CharacterName} · {logCn}",
                $"[Boss Phase] {unit.CharacterName} · {logEn}");
        }

        private static void TriggerPartner(ActiveBoss source, float partnerHpRatio)
        {
            if (source.Def.PartnerBossId == BossId.None)
                return;
            bool partnerDefeated = partnerHpRatio <= 0f;
            foreach (var partner in s_Bosses.Values)
            {
                if (partner.Def.BossId != source.Def.PartnerBossId || !TryGetActive(partner.Unit, out _))
                    continue;

                var phase = BossPhaseMachine.EvaluatePartnerTrigger(partner.Def, partner.State, partnerHpRatio);
                if (phase != null)
                {
                    if (partnerDefeated)
                        partner.PartnerDeathCalloutShown = true;
                    Transition(partner, phase, partnerDefeated);
                }
                else if (partnerDefeated && !partner.PartnerDeathCalloutShown)
                {
                    partner.PartnerDeathCalloutShown = true;
                    var reaction = BossFlavorPolicy.BuildDrezenDuoReaction(partner.Def.BossId, partnerDefeated: true);
                    if (reaction.Valid)
                    {
                        CombatFeedback.ShowBark(partner.Unit, reaction.BarkCn, reaction.BarkEn);
                        CombatFeedback.LogBriefing($"[阶段转换] {partner.Unit.CharacterName} · {reaction.LogCn}",
                            $"[Boss Phase] {partner.Unit.CharacterName} · {reaction.LogEn}");
                    }
                }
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
            ReconcileTurnBasedTransition();
            if (s_Bosses.Count == 0)
                return;

            var mode = Game.Instance.CurrentMode;
            bool abortScene = mode == GameModeType.Cutscene || mode == GameModeType.Dialog || mode == GameModeType.GameOver;
            bool turnBased = CombatController.IsInTurnBasedCombat();
            bool tbFlow = TurnBasedCounterplayPolicy.ShouldUseTurnBasedFlow(turnBased, Main.Settings.EnableTurnBasedCounterplay);
            bool cancelActions = abortScene || (turnBased && !tbFlow);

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
                    RemovePrepBuff(boss);
                    StopHunt(boss);
                }
            }
            if (cancelActions || mode != GameModeType.Default || Game.Instance.IsPaused)
                return;

            if (turnBased && tbFlow)
            {
                TickTurnBased();
                return;
            }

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
                    if (!zone.Owner.Unit.State.CanAct)
                    {
                        InterruptBossTelegraph(zone, now);
                    }
                    else
                    {
                        ClearZone();
                        zone.Owner.Pending.FinishPulse(zone.Phase, now, interrupted: false);
                        Pulse(zone);
                    }
                }
            }

            foreach (var boss in s_Bosses.Values)
            {
                if (boss.Pursuit != null)
                {
                    if (boss.Pursuit.IsDisposed || !boss.Pursuit.IsAttached || !boss.Pursuit.IsActive || boss.Pursuit.TimeLeft <= TimeSpan.Zero)
                    {
                        StopHunt(boss);
                    }
                    else if (!CanContinueHunt(boss))
                    {
                        HandleShadowHuntFoiled(boss, ClassifyHuntFoilReason(boss));
                    }
                }
                var phase = boss.Pending.Ready(now);
                if (phase == null)
                    continue;
                if (!TryGetActive(boss.Unit, out _) || !boss.Unit.State.CanAct)
                {
                    var foilReason = phase.EffectKind == ShadowHuntPounce
                        ? ClassifyHuntFoilReason(boss)
                        : ShadowHuntFoilReason.None;
                    boss.Pending.Clear();
                    if (foilReason != ShadowHuntFoilReason.None)
                        HandleShadowHuntFoiled(boss, foilReason);
                    else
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
                        if (boss.Pursuit == null)
                            StopHunt(boss);
                    }
                    else
                    {
                        HandleShadowHuntFoiled(boss, ClassifyHuntFoilReason(boss));
                    }
                    break;
                }
                if (HasActiveTelegraph || EliteAffixRuntime.HasActiveTelegraph)
                    continue;

                string targetId = StartTelegraph(boss, phase, now, turnBased: false);
                boss.Pending.Advance(now, targetId);
                break;
            }
        }

        private static void TickTurnBased()
        {
            float now = Now;
            var zone = s_Zone;
            if (zone != null && zone.IsTurnBased)
            {
                if (!zone.Marker.UpdateTurnBasedPulse(Time.unscaledTime))
                {
                    ClearZone();
                    zone.Owner.Pending.Clear();
                }
                else
                {
                    bool ownerFighting = TryGetActive(zone.Owner.Unit, out _);
                    bool ownerCanAct = ownerFighting && zone.Owner.Unit.State.CanAct;
                    var decision = TurnBasedCounterplayPolicy.EvaluateMidRoundTick(
                        zone.TbTicket,
                        Enabled && Main.Settings.EnableTurnBasedCounterplay,
                        ownerFighting,
                        ownerCanAct);
                    if (decision.Action == TurnBasedResolutionAction.CancelSilently)
                    {
                        ClearZone();
                        if (decision.CancelFollowUpWaves)
                            zone.Owner.Pending.Clear();
                    }
                    else if (decision.Action == TurnBasedResolutionAction.InterruptWithPayoff)
                    {
                        InterruptBossTelegraph(zone, now);
                    }
                }
            }

            foreach (var boss in s_Bosses.Values)
            {
                if (boss.TbHuntPending)
                {
                    bool ownerFighting = TryGetActive(boss.Unit, out _);
                    var huntDecision = TurnBasedCounterplayPolicy.EvaluateMidRoundTick(
                        boss.TbHuntTicket,
                        Enabled && Main.Settings.EnableTurnBasedCounterplay,
                        ownerFighting,
                        ownerFighting && boss.Unit.State.CanAct);
                    if (huntDecision.Action == TurnBasedResolutionAction.CancelSilently)
                        StopHunt(boss);
                }
                if (boss.Pursuit != null)
                {
                    if (boss.Pursuit.IsDisposed || !boss.Pursuit.IsAttached || !boss.Pursuit.IsActive || boss.Pursuit.TimeLeft <= TimeSpan.Zero)
                    {
                        StopHunt(boss);
                    }
                    else if (!CanContinueHunt(boss))
                    {
                        HandleShadowHuntFoiled(boss, ClassifyHuntFoilReason(boss));
                    }
                }
            }
        }

        private static void InterruptBossTelegraph(Zone zone, float now)
        {
            ClearZone();
            int cancelledFollowUp = zone.Owner.Pending.FinishPulse(zone.Phase, now, interrupted: true);
            var bossUnit = zone.Owner.Unit;
            var fb = BossFlavorPolicy.BuildWaveInterruptFeedback(
                zone.Owner.Def.BossId,
                bossUnit.CharacterName,
                zone.WaveNumber,
                zone.TotalWaves,
                cancelledFollowUp);
            CombatFeedback.LogBriefing($"[首领打断] {fb.LogCn}", $"[Boss Interrupt] {fb.LogEn}");
            if (IsFighting(bossUnit))
            {
                if (fb.AppliesQuasitSelfBacklash)
                {
                    ApplyBuff(bossUnit, bossUnit, EliteAffixBlueprints.BuffQuasitBoastExposed, BossFlavorPolicy.QuasitBoastExposedSeconds);
                    zone.Owner.BoastPunished = true;
                }
                CounterplayPayoffRuntime.TryTrigger(
                    CounterplayTriggerKind.BossTelegraphInterrupted,
                    bossUnit,
                    detailCn: fb.PayoffDetailCn,
                    detailEn: fb.PayoffDetailEn);
                CombatFeedback.ShowBark(bossUnit, fb.BarkCn, fb.BarkEn);
            }
        }

        private static bool TryArmNextTurnBasedTelegraph(ActiveBoss boss)
        {
            if (boss == null || HasActiveTelegraph || EliteAffixRuntime.HasActiveTelegraph
                || !boss.Pending.HasPending || !TryGetActive(boss.Unit, out _) || !boss.Unit.State.CanAct)
                return false;

            var phase = boss.Pending.PeekNextPhase();
            if (phase == null)
                return false;

            if (phase.EffectKind == ShadowHuntPounce)
            {
                boss.Pending.Advance(Now);
                MarkHuntTarget(boss, phase, turnBased: true);
                return boss.TbHuntPending;
            }

            string targetId = StartTelegraph(boss, phase, Now, turnBased: true);
            boss.Pending.Advance(Now, targetId);
            return s_Zone != null && s_Zone.Owner == boss && s_Zone.IsTurnBased;
        }

        private static void MarkHuntTarget(ActiveBoss boss, BossPhaseDefinition phase, bool turnBased)
        {
            if (!Main.Settings.EnableBarks && !Main.Settings.EnableCombatLog && !Main.Settings.EnableCombatHud)
                return;
            var target = ChooseTarget(boss, phase);
            if (target == null)
                return;
            boss.HuntTarget = target;
            if (turnBased)
            {
                TurnController armedInTurn = Game.Instance?.TurnBasedCombatController?.CurrentTurn;
                boss.TbHuntPending = true;
                boss.TbHuntArmedTurn = armedInTurn;
                boss.TbHuntTicket = TurnBasedCounterplayPolicy.CreateTicket(
                    TurnBasedPrepKind.BossShadowHunt,
                    boss.Unit.UniqueId,
                    GetCurrentTbRound(),
                    armedDuringOwnerTurn: ReferenceEquals(armedInTurn?.Rider, boss.Unit));
                RemovePrepBuff(boss);
                boss.TbPrepBuff = ApplyBuff(
                    boss.Unit,
                    boss.Unit,
                    EliteAffixBlueprints.BuffTbTelegraphPrep,
                    TurnBasedCounterplayPolicy.PrepBuffSafetyDurationSeconds);
                var (prepCn, prepEn) = TurnBasedCounterplayPolicy.GetPrepPrompt(TurnBasedPrepKind.BossShadowHunt);
                CombatFeedback.ShowBark(boss.Unit,
                    $"下回合追猎 {target.CharacterName}！让非召唤队友靠近至 3 米内或脱离视野",
                    $"Hunts {target.CharacterName} next turn! Move a non-summon ally within 3 m or break sight", 3.5f);
                CombatFeedback.ShowBark(target, "被锁定！本回合靠近队友或脱离视野", "Marked! Guard with an ally or break sight this round", 3.5f);
                CombatFeedback.LogBriefing(
                    $"[暗影狩猎] 目标为 {target.CharacterName}。{prepCn}",
                    $"[Shadow Hunt] {target.CharacterName} is marked. {prepEn}");
                return;
            }

            boss.Pending.Enqueue(phase, Now);
            CombatFeedback.ShowBark(boss.Unit, $"猎物是 {target.CharacterName}！2 秒后追击",
                $"Hunting {target.CharacterName} in 2s!", 2f);
            CombatFeedback.ShowBark(target, "被锁定！靠近队友或躲避视线", "Marked! Find an ally or break sight", 2f);
            CombatFeedback.LogBriefing($"[暗影狩猎] 目标为 {target.CharacterName}，2 秒内躲避视线或让队友靠近至 3 米。",
                $"[Shadow Hunt] {target.CharacterName} is marked. Break sight or bring an ally within 3 m in 2s.");
        }

        private static ShadowHuntFoilReason ClassifyHuntFoilReason(ActiveBoss boss)
        {
            var mark = boss.HuntTarget;
            if (!IsFighting(boss.Unit) || !IsValidTarget(mark))
                return ShadowHuntFoilReason.None;
            if (!boss.Unit.State.CanAct)
                return ShadowHuntFoilReason.BossIncapacitated;

            foreach (var ally in Game.Instance.Player.PartyAndPets)
            {
                if (ally == mark || !IsValidTarget(ally) || !ally.State.CanAct)
                    continue;
                float distance = Vector3.Distance(ally.Position, mark.Position);
                if (BossPhaseMachine.CanGuardHunt(distance, ally.HasLOS(mark), ally.Get<UnitPartSummonedMonster>() != null))
                    return ShadowHuntFoilReason.AllyGuardWithin3m;
            }

            if (!CanTarget(boss.Unit, mark))
                return ShadowHuntFoilReason.LineOfSightBroken;

            return ShadowHuntFoilReason.None;
        }

        private static bool CanContinueHunt(ActiveBoss boss) =>
            IsFighting(boss.Unit) && IsValidTarget(boss.HuntTarget)
            && ClassifyHuntFoilReason(boss) == ShadowHuntFoilReason.None;

        private static void HandleShadowHuntFoiled(ActiveBoss boss, ShadowHuntFoilReason reason)
        {
            bool fighting = IsFighting(boss.Unit);
            bool markAlive = IsValidTarget(boss.HuntTarget);
            StopHunt(boss);
            var result = BossFlavorPolicy.EvaluateShadowHuntFoil(reason, fighting, markAlive);
            if (!result.Triggered)
                return;

            ApplyBuff(boss.Unit, boss.Unit, EliteAffixBlueprints.BuffShadowMantleDisrupted, result.DurationSeconds);
            CombatFeedback.LogBriefing($"[暗影狩猎] {result.LogCn}", $"[Shadow Hunt] {result.LogEn}");
            CounterplayPayoffRuntime.TryTrigger(
                CounterplayTriggerKind.PlayfulDarknessHuntFoiled,
                boss.Unit,
                detailCn: result.PayoffDetailCn,
                detailEn: result.PayoffDetailEn);
            CombatFeedback.ShowBark(boss.Unit, result.BarkCn, result.BarkEn);
        }

        private static void StopHunt(ActiveBoss boss)
        {
            boss.HuntTarget = null;
            boss.TbHuntPending = false;
            boss.TbHuntArmedTurn = null;
            boss.TbHuntTicket = default;
            RemovePrepBuff(boss);
            RemoveIfAttached(boss.Pursuit);
            boss.Pursuit = null;
        }

        private static string StartTelegraph(ActiveBoss boss, BossPhaseDefinition phase, float now, bool turnBased = false)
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

            int pulseIndex = boss.Pending.PulseIndex;
            DamageEnergyType zoneEnergy = default;
            QuasitMischiefRoll? mischiefRoll = null;
            int? energyHint = null;
            string cn = phase.BarkCn, en = phase.BarkEn;
            if (effect == FinalTide)
            {
                (zoneEnergy, cn, en) = pulseIndex switch
                {
                    0 => (DamageEnergyType.Cold, "终焉之潮 · 冰霜", "Final Tide · Frost"),
                    1 => (DamageEnergyType.Fire, "终焉之潮 · 烈焰", "Final Tide · Fire"),
                    _ => (DamageEnergyType.Electricity, "终焉之潮 · 雷电", "Final Tide · Lightning")
                };
                energyHint = (int)zoneEnergy;
            }
            else if (effect == Mischief)
            {
                var roll = BossFlavorPolicy.RollQuasitMischief(boss.MischiefSeed, pulseIndex);
                mischiefRoll = roll;
                cn = roll.WarningCn;
                en = roll.WarningEn;
                if (roll.Prank == QuasitMischiefPrank.FoolsSpark)
                    energyHint = roll.EnergyType;
            }

            var style = CombatHudPolicy.ResolveBossStyle(effect, energyHint);
            var marker = GroundTelegraph.Show(center, phase.TelegraphRadiusMeters, direction, style);
            if (marker == null)
                return null;

            if (boss.Def.BossId == BossId.Xanthir && effect == Swarm)
                boss.State.SwarmEnergy = null;

            float delay = Math.Max(2.5f, phase.TelegraphDelaySeconds);
            int totalWaves = BossTelegraphQueue.PulseCount(effect);
            var waveLabel = BossFlavorPolicy.BuildWaveTelegraphLabel(effect, pulseIndex, totalWaves);

            TurnController armedInTurn = turnBased ? Game.Instance?.TurnBasedCombatController?.CurrentTurn : null;
            if (turnBased)
            {
                marker.UpdateTurnBasedPulse(Time.unscaledTime);
                RemovePrepBuff(boss);
                boss.TbPrepBuff = ApplyBuff(
                    source,
                    source,
                    EliteAffixBlueprints.BuffTbTelegraphPrep,
                    TurnBasedCounterplayPolicy.PrepBuffSafetyDurationSeconds);
            }

            s_Zone = new Zone
            {
                Owner = boss, Phase = phase, Center = center, Direction = direction,
                Marker = marker, TriggerAt = now + delay, Target = target,
                Energy = zoneEnergy, MischiefRoll = mischiefRoll, VisualStyle = style,
                WaveNumber = waveLabel.WaveNumber, TotalWaves = waveLabel.TotalWaves,
                RhythmHintCn = waveLabel.RhythmHintCn, RhythmHintEn = waveLabel.RhythmHintEn,
                IsTurnBased = turnBased,
                ArmedInTurn = armedInTurn,
                TbTicket = turnBased
                    ? TurnBasedCounterplayPolicy.CreateTicket(
                        TurnBasedPrepKind.BossTelegraph,
                        source.UniqueId,
                        GetCurrentTbRound(),
                        waveLabel.WaveNumber,
                        waveLabel.TotalWaves,
                        armedDuringOwnerTurn: ReferenceEquals(armedInTurn?.Rider, boss.Unit))
                    : default
            };

            if (turnBased)
            {
                var (prepCn, prepEn) = TurnBasedCounterplayPolicy.GetPrepPrompt(TurnBasedPrepKind.BossTelegraph);
                if (waveLabel.IsMultiWave)
                {
                    s_Zone.WarningCn = $"{waveLabel.BadgeCn} · {cn}";
                    s_Zone.WarningEn = $"{waveLabel.BadgeEn} · {en}";
                    string hintCn = string.IsNullOrEmpty(waveLabel.RhythmHintCn) ? string.Empty : $" {waveLabel.RhythmHintCn}";
                    string hintEn = string.IsNullOrEmpty(waveLabel.RhythmHintEn) ? string.Empty : $" {waveLabel.RhythmHintEn}";
                    CombatFeedback.ShowBark(source, $"【{waveLabel.BadgeCn}】{cn}（下回合）", $"[{waveLabel.BadgeEn}] {en} (Next Turn)", 3.5f);
                    CombatFeedback.LogBriefing(
                        $"[首领预警 · {waveLabel.BadgeCn}] {source.CharacterName} · {cn}。目标 {target.CharacterName}。{prepCn}{hintCn}",
                        $"[Boss warning · {waveLabel.BadgeEn}] {source.CharacterName} · {en}. Target {target.CharacterName}. {prepEn}{hintEn}");
                }
                else
                {
                    s_Zone.WarningCn = cn;
                    s_Zone.WarningEn = en;
                    CombatFeedback.ShowBark(source, $"【{cn}】下回合生效", $"{en} (Next Turn)", 3.5f);
                    CombatFeedback.LogBriefing(
                        $"[首领预警] {source.CharacterName} · {cn}。目标 {target.CharacterName}。{prepCn}",
                        $"[Boss warning] {source.CharacterName} · {en}. Target {target.CharacterName}. {prepEn}");
                }
                return target.UniqueId;
            }

            if (waveLabel.IsMultiWave)
            {
                s_Zone.WarningCn = $"{waveLabel.BadgeCn} · {cn}";
                s_Zone.WarningEn = $"{waveLabel.BadgeEn} · {en}";
                string hintCn = string.IsNullOrEmpty(waveLabel.RhythmHintCn) ? string.Empty : $" {waveLabel.RhythmHintCn}";
                string hintEn = string.IsNullOrEmpty(waveLabel.RhythmHintEn) ? string.Empty : $" {waveLabel.RhythmHintEn}";
                CombatFeedback.ShowBark(source, $"【{waveLabel.BadgeCn}】{cn}（{delay:F1} 秒）", $"[{waveLabel.BadgeEn}] {en} ({delay:F1}s)", delay);
                CombatFeedback.LogBriefing(
                    $"[首领预警 · {waveLabel.BadgeCn}] {source.CharacterName} · {cn}。目标 {target.CharacterName}，{delay:F1} 秒后生效。{hintCn}",
                    $"[Boss warning · {waveLabel.BadgeEn}] {source.CharacterName} · {en}. Target {target.CharacterName}, resolves in {delay:F1}s.{hintEn}");
            }
            else
            {
                s_Zone.WarningCn = cn;
                s_Zone.WarningEn = en;
                CombatFeedback.ShowBark(source, $"【{cn}】 {delay:F1} 秒", $"{en} ({delay:F1}s)", delay);
                CombatFeedback.LogBriefing($"[首领预警] {source.CharacterName} · {cn}。目标 {target.CharacterName}，{delay:F1} 秒后生效。",
                    $"[Boss warning] {source.CharacterName} · {en}. Target {target.CharacterName}, resolves in {delay:F1}s.");
            }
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
            var mischiefRoll = effect == Mischief ? zone.MischiefRoll : null;
            if (mischiefRoll.HasValue && TryGetActive(source, out var mischiefOwner) && mischiefOwner == zone.Owner)
            {
                CombatFeedback.ShowBark(source, mischiefRoll.Value.ResolveBarkCn, mischiefRoll.Value.ResolveBarkEn);
                CombatFeedback.LogBriefing($"[首领恶作剧] {mischiefRoll.Value.LogCn}", $"[Boss Mischief] {mischiefRoll.Value.LogEn}");
            }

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
                int hitAmount = amount;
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
                        energy = DamageEnergyType.Sonic;
                        break;
                    case Mischief:
                        if (mischiefRoll.HasValue)
                        {
                            var roll = mischiefRoll.Value;
                            if (roll.Prank == QuasitMischiefPrank.GigglingShrink)
                            {
                                ApplyBuff(unit, source, EliteAffixBlueprints.BuffStaggeredBrief, roll.DisorientStaggerSeconds);
                                if (unit.SaddledPart == null && unit.RiderPart == null
                                    && ApplyBuff(unit, source, EliteAffixBlueprints.BuffQuasitGigglingShrink, roll.ShrinkDurationSeconds) != null)
                                {
                                    CombatFeedback.ShowBark(unit, "哇！我怎么变小了？！", "Whoa! Why did I shrink?!", 2.5f);
                                }
                                continue;
                            }
                            if (roll.Prank == QuasitMischiefPrank.FoolsSpark)
                            {
                                energy = (DamageEnergyType)roll.EnergyType;
                                break;
                            }
                            energy = DamageEnergyType.Sonic;
                            hitAmount = Math.Max(1, amount / 2);
                            break;
                        }
                        energy = DamageEnergyType.Sonic;
                        break;
                    case FinalTide:
                        energy = zone.Energy;
                        break;
                    default:
                        energy = DamageEnergyType.NegativeEnergy;
                        break;
                }

                ApplyDamage(source, unit, new EnergyDamage(DiceFormula.Zero, hitAmount, energy), hitAmount);
            }

            if (mischiefRoll.HasValue
                && mischiefRoll.Value.Prank == QuasitMischiefPrank.BoastfulTaunt
                && mischiefRoll.Value.SelfExposedSeconds > 0f
                && IsFighting(source)
                && s_Bosses.TryGetValue(source, out var currentOwner)
                && currentOwner == zone.Owner)
            {
                ApplyBuff(source, source, EliteAffixBlueprints.BuffQuasitBoastExposed, mischiefRoll.Value.SelfExposedSeconds);
                zone.Owner.BoastPunished = false;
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
                RemoveIfAttached(buff);
        }

        private static Buff ApplyBuff(UnitEntityData target, UnitEntityData caster, BlueprintBuff bp, float durationSeconds)
        {
            if (target == null || target.IsDisposed || target.Buffs == null || bp == null || durationSeconds <= 0f)
                return null;
            ActiveBoss boss = null;
            if ((caster == null || !s_Bosses.TryGetValue(caster, out boss)) && !s_Bosses.TryGetValue(target, out boss))
                return null;
            var safeCaster = caster != null && !caster.IsDisposed ? caster : target;
            var buff = target.Buffs.AddBuff(bp, safeCaster, TimeSpan.FromSeconds(durationSeconds));
            if (buff != null && !boss.Effects.Contains(buff))
                boss.Effects.Add(buff);
            return buff;
        }
    }
}
