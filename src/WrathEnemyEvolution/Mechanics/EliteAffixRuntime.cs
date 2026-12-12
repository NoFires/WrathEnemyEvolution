using System;
using System.Collections.Generic;
using System.Text;
using Kingmaker;
using Kingmaker.Designers;
using Kingmaker.EntitySystem.Entities;
using Kingmaker.Enums;
using Kingmaker.Enums.Damage;
using Kingmaker.GameModes;
using Kingmaker.RuleSystem;
using Kingmaker.PubSubSystem;
using Kingmaker.RuleSystem.Rules;
using Kingmaker.RuleSystem.Rules.Abilities;
using Kingmaker.RuleSystem.Rules.Damage;
using Kingmaker.UnitLogic;
using Kingmaker.UnitLogic.Buffs;
using Kingmaker.UnitLogic.Buffs.Blueprints;
using Kingmaker.Utility;
using TurnBased.Controllers;
using UnityEngine;
using WrathEnemyEvolution.Blueprints;
using WrathEnemyEvolution.Core;
using WrathEnemyEvolution.Feedback;

namespace WrathEnemyEvolution.Mechanics
{
    /// <summary>
    /// Runtime executor for the 8 universal elite affixes and 6 race traits, enforcing all
    /// P0/P1 guardrails (0.9s BloodRage ICD, 3% maxHP + 3s Adaptive ICD, 6s SpellCounter/Spellbreaker ICD,
    /// max 1 active telegraph circle, 2.5s telegraph -> 6s DOT ground pools).
    /// </summary>
    public sealed class EliteAffixRuntime :
        IGlobalRulebookHandler<RuleDealDamage>,
        IGlobalRulebookHandler<RuleCastSpell>,
        IUnitFactionHandler,
        ITurnBasedModeEnabledHandler,
        IUnitLifeStateChanged
    {
        private sealed class EliteState
        {
            public UnitEntityData Unit;
            public EliteLoadout Loadout;
            public int EffectiveCr;
            public bool FortifiedBarrierTriggered;
            public bool BloodRageBurstTriggered;
            public bool LowHpTraitBurstTriggered;
            public float LastBloodRageStackSec = -999f;
            public float LastSpellCounterSec = -999f;
            public float LastSpellbreakerSec = -999f;
            public float LastWarCrySec = -999f;
            public float LastOverloadSec = -999f;
            public ElementDamageMeter ElementMeter;
            public Buff Barrier;
            public Buff Rage;
            public Buff Adaptation;
            public Buff CounterReady;
            public UnitEntityData PainLinkPartner;
            public Buff Link;
            public Buff PartnerLink;
            public readonly List<Buff> Rally = new List<Buff>();
        }

        private sealed class TelegraphZone
        {
            public Vector3 Center;
            public float RadiusMeters;
            public EliteZoneTimer Timer;
            public int Damage;
            public UnitEntityData Source;
            public GroundTelegraph Marker;
        }

        private static readonly Dictionary<UnitEntityData, EliteState> s_Elites = new Dictionary<UnitEntityData, EliteState>();
        private static readonly List<Buff> s_Buffs = new List<Buff>();
        private static TelegraphZone s_Zone;
        private static float s_LastTickSeconds = -999f;

        public static bool HasActiveTelegraph => s_Zone != null;
        private static bool Enabled => Main.IsEnabled && Main.Settings.EnableEliteSystem;

        private static bool Alive(UnitEntityData unit) =>
            EnemyScope.IsEnemy(unit) && !unit.Descriptor.State.IsDead && unit.Descriptor.HPLeft > 0;

        internal static void AppendBattleReport(StringBuilder text, bool zh)
        {
            if (!Enabled || s_Elites.Count == 0)
                return;

            bool Visible(UnitEntityData unit) => Alive(unit) && unit.IsInGame && unit.IsInCombat && unit.IsVisibleForPlayer;
            string Seconds(double remaining) => $"{Math.Ceiling(Math.Max(0, remaining))}{(zh ? "秒" : "s")}";
            string Cooldown(float remaining) => remaining > 0 ? Seconds(remaining) : zh ? "就绪" : "ready";
            string spent = zh ? "已用" : "spent";
            string off = zh ? "停用" : "off";
            bool turnBased = CombatController.IsInTurnBasedCombat();
            bool header = false;
            float now = Main.CombatSeconds;
            var zone = s_Zone;
            if (zone != null && !zone.Source.IsDisposed && zone.Source.IsVisibleForPlayer)
            {
                string warning = zone.Timer.Trample ? (zh ? "领主践踏 · 打断或离开" : "Trample · interrupt or move out")
                    : zone.Timer.Burning ? (zh ? "余烬燃烧中 · 剩余" : "Burning embers · remaining")
                    : (zh ? "阵亡余烬 · 即将点燃" : "Death embers · ignition");
                text.AppendLine($"<color=#FFAD72>{warning} · {zone.Timer.TimeLeft(now):F1} s · {zone.RadiusMeters:0.#} m</color>");
            }
            foreach (var st in s_Elites.Values)
            {
                var unit = st.Unit;
                if (!Visible(unit))
                    continue;
                if (!header)
                {
                    text.AppendLine(zh ? "<b>精英反制</b>" : "<b>Elite counterplay</b>");
                    header = true;
                }
                int hp = (int)Math.Ceiling(100.0 * unit.Descriptor.HPLeft / Math.Max(1, unit.Stats.HitPoints.ModifiedValue));
                var race = st.Loadout.RaceTrait;
                var affix = st.Loadout.Affix;
                text.Append($"<color=#EBC281>{unit.CharacterName}</color> {hp}%  ·  ");
                text.Append(EliteAffixBlueprints.GetRaceTraitFeature(race)?.Name).Append(' ');
                if (race == RaceTraitId.OverloadCircuit)
                    text.Append(now - st.LastOverloadSec < 12f ? Seconds(st.LastOverloadSec + 12f - now) : zh ? "雷/酸" : "shock/acid");
                else if (race == RaceTraitId.ApexTrample && turnBased)
                    text.Append(off);
                else if (s_Zone?.Source == unit && s_Zone.Timer.Trample)
                    text.Append(zh ? "打断蓄力" : "interrupt now");
                else
                    text.Append(st.LowHpTraitBurstTriggered ? spent : "≤35%");

                text.Append("  ·  ");
                if (affix == UniversalAffixId.AdaptiveCarapace && st.Adaptation?.IsActive == true)
                    text.Append(st.Adaptation.Name).Append(' ').Append(Seconds(st.Adaptation.TimeLeft.TotalSeconds));
                else
                {
                    text.Append(EliteAffixBlueprints.GetAffixFeature(affix)?.Name).Append(' ');
                    text.Append(affix switch
                    {
                        UniversalAffixId.SpellCounter => unit.State.CanAct
                            ? Cooldown(st.LastSpellCounterSec + EliteAffixPolicy.SpellCounterIcdSeconds - now) : zh ? "受控" : "disabled",
                        UniversalAffixId.SpellbreakerFocus => Main.Settings.EnableTempBuffSuppression
                            ? Cooldown(st.LastSpellbreakerSec + EliteAffixPolicy.SpellbreakerIcdSeconds - now) : off,
                        UniversalAffixId.WarCry => Cooldown(st.LastWarCrySec + EliteAffixPolicy.WarCryIcdSeconds - now),
                        UniversalAffixId.BloodRage => $"×{(st.Rage?.IsActive == true ? st.Rage.Rank : 0)}" + (st.BloodRageBurstTriggered ? "" : " ≤35%"),
                        UniversalAffixId.FortifiedBarrier => st.Barrier?.IsActive == true ? Seconds(st.Barrier.TimeLeft.TotalSeconds)
                            : st.FortifiedBarrierTriggered ? spent : zh ? "低于60%" : "below 60%",
                        UniversalAffixId.AbyssalPainLink => st.PainLinkPartner == null ? (zh ? "已断" : "broken")
                            : Visible(st.PainLinkPartner) ? $"→ {st.PainLinkPartner.CharacterName} (12m)" : "12m",
                        UniversalAffixId.DeathEmbers => turnBased ? off : zh ? "阵亡后 2.5秒" : "2.5s after death",
                        _ => zh ? "尚未适应" : "inactive"
                    });
                }
                if (MentalResilienceRuntime.GetRemainingStacks(unit) > 0)
                    text.Append(zh ? "  ·  韧性 ×1" : "  ·  Resilience ×1");
                text.AppendLine();
            }
        }

        public static void RegisterPromotedElite(UnitEntityData unit, EliteLoadout loadout, int effectiveCr, UnitEntityData linkPartner)
        {
            if (!Alive(unit) || loadout == null)
                return;

            var state = new EliteState { Unit = unit, Loadout = loadout, EffectiveCr = effectiveCr };
            s_Elites[unit] = state;
            switch (loadout.Affix)
            {
                case UniversalAffixId.SpellCounter:
                    state.CounterReady = ApplyBuff(unit, EliteAffixBlueprints.BuffSpellCounterReady);
                    break;
                case UniversalAffixId.DeathEmbers:
                    ApplyBuff(unit, EliteAffixBlueprints.BuffDeathEmbersMark);
                    break;
                case UniversalAffixId.AbyssalPainLink:
                    EstablishPainLink(state, linkPartner);
                    break;
                case UniversalAffixId.AdaptiveCarapace:
                    state.ElementMeter = new ElementDamageMeter();
                    break;
            }
        }

        public static void ResetCombatState()
        {
            s_Elites.Clear();
            ClearZone();
            foreach (var buff in s_Buffs)
                if (buff.IsAttached)
                    buff.Remove();
            s_Buffs.Clear();
            s_LastTickSeconds = -999f;
        }

        internal static void ReleaseUnit(UnitEntityData unit)
        {
            if (s_Elites.TryGetValue(unit, out var st))
            {
                s_Elites.Remove(unit);
                BreakLink(st);
            }
            if (s_Zone?.Source == unit)
                ClearZone();
            foreach (var buff in s_Buffs)
                if (buff.IsAttached && (buff.Owner.Unit == unit || buff.Context.MaybeCaster == unit))
                    buff.Remove();
        }

        public void HandleFactionChanged(UnitEntityData unit)
        {
            // The faction event arrives before group hostility is refreshed. Recheck on the next frame, even when paused.
            s_LastTickSeconds = -999f;
        }

        public void HandleTurnBasedModeStateChanged(bool enabled)
        {
            if (enabled)
                ClearZone();
        }

        public void UpdateMandatoryTurnBasedModeState() => HandleTurnBasedModeStateChanged(CombatController.IsInTurnBasedCombat());

        public static void Tick()
        {
            if (!ElitePromotionController.HasEncounters && s_Elites.Count == 0 && s_Zone == null)
                return;

            float now = Main.CombatSeconds;
            if (s_Zone != null)
                TickZone(now);
            if (Math.Abs(now - s_LastTickSeconds) < 0.25f && (Enabled || s_Elites.Count == 0))
                return;
            s_LastTickSeconds = now;
            ElitePromotionController.ReleaseIneligibleUnits();
            foreach (var buff in s_Buffs)
                if (buff.IsAttached && buff.Blueprint != EliteAffixBlueprints.BuffStaggeredBrief && !EnemyScope.IsEnemy(buff.Owner.Unit))
                    buff.Remove();
            s_Buffs.RemoveAll(b => !b.IsAttached);

            foreach (var st in s_Elites.Values)
            {
                if (st.PainLinkPartner != null && !IsLinked(st))
                    BreakLink(st);
                if (!Alive(st.Unit))
                    continue;
                if (st.Loadout.Affix == UniversalAffixId.SpellCounter && st.CounterReady == null
                    && EliteAffixPolicy.CanTriggerSpellCounter(now, st.LastSpellCounterSec))
                    st.CounterReady = ApplyBuff(st.Unit, EliteAffixBlueprints.BuffSpellCounterReady);
            }
        }

        public void OnEventAboutToTrigger(RuleDealDamage evt)
        {
            if (!Enabled || evt?.Target == null || evt.IsFake || evt.RedirectionTarget != null || evt.RedirectedPercent != 0
                || !s_Elites.TryGetValue(evt.Target, out var st) || st.PainLinkPartner == null)
                return;
            if (!IsLinked(st))
            {
                BreakLink(st);
                return;
            }

            // Native redirection subtracts the transferred damage before applying it to the bearer.
            evt.RedirectionTarget = st.PainLinkPartner;
            evt.RedirectedPercent = 25;
        }

        public void OnEventDidTrigger(RuleDealDamage evt)
        {
            if (!Enabled || s_Elites.Count == 0 || evt?.Target == null || evt.IsFake || evt.Result <= 0)
                return;

            float now = Main.CombatSeconds;
            var attacker = evt.Initiator;
            var defender = evt.Target;
            if (defender.IsPlayerFaction && attacker != null && s_Elites.TryGetValue(attacker, out var source) && Alive(attacker))
            {
                if (source.Loadout.RaceTrait == RaceTraitId.AbyssalBloodlust
                    && EliteAffixPolicy.IsTakedown(defender.Descriptor.HPLeft, evt.Result))
                    ApplyBuff(attacker, EliteAffixBlueprints.BuffAbyssalSurge, 6f);

                if (source.Loadout.Affix == UniversalAffixId.SpellbreakerFocus && Main.Settings.EnableTempBuffSuppression
                    && EliteAffixPolicy.CanTriggerSpellbreakerFocus(now, source.LastSpellbreakerSec)
                    && TempBuffSuppressionService.TrySuppressOneVisibleBuff(attacker, defender, 15f))
                    source.LastSpellbreakerSec = now;
            }

            if (!Alive(defender))
                return;

            int maxHp = Math.Max(1, defender.Stats.HitPoints.ModifiedValue);
            float hpRatio = (float)defender.Descriptor.HPLeft / maxHp;
            if (hpRatio <= EliteAffixPolicy.LowHpBurstThreshold)
            {
                foreach (var herald in s_Elites.Values)
                {
                    if (herald.Loadout.Affix == UniversalAffixId.WarCry && herald.Unit.Group == defender.Group
                        && now - herald.LastWarCrySec >= EliteAffixPolicy.WarCryIcdSeconds && Alive(herald.Unit)
                        && herald.Unit.DistanceTo(defender) <= 15f)
                        TriggerWarCry(herald, now);
                }
            }

            if (s_Elites.TryGetValue(defender, out var st))
            {
                HandleDefenderAffixes(st, evt, maxHp, hpRatio, now);
                HandleLowHpRaceTrait(st, evt, hpRatio, now);
            }
        }

        public void OnEventAboutToTrigger(RuleCastSpell evt)
        {
            if (!Enabled || evt?.Spell?.Blueprint?.IsSpell != true || evt.IsDuplicateSpellApplied || evt.Initiator?.IsPlayerFaction != true)
                return;

            float now = Main.CombatSeconds;
            foreach (var kv in s_Elites)
            {
                var st = kv.Value;
                if (st.Loadout.Affix != UniversalAffixId.SpellCounter)
                    continue;
                if (!Alive(st.Unit) || !st.Unit.IsInCombat || !st.Unit.State.CanAct || !st.Unit.HasLOS(evt.Initiator))
                    continue;
                if (st.Unit.DistanceTo(evt.Initiator) > 15.0f)
                    continue;
                if (!EliteAffixPolicy.CanTriggerSpellCounter(now, st.LastSpellCounterSec))
                    continue;

                st.LastSpellCounterSec = now;
                st.CounterReady?.Remove();
                st.CounterReady = null;
                int casterMaxHp = Math.Max(1, evt.Initiator.Stats.HitPoints.ModifiedValue);
                int feedbackDmg = Math.Min(12 + st.EffectiveCr / 2, Math.Max(4, casterMaxHp / 6));
                int safeDmg = Math.Min(feedbackDmg, Math.Max(0, evt.Initiator.Descriptor.HPLeft - 1));
                if (safeDmg > 0)
                    BossPhaseController.ApplyDamage(st.Unit, evt.Initiator, new DirectDamage(DiceFormula.Zero, safeDmg), safeDmg);

                CombatFeedback.ShowBark(st.Unit, "【法术反制】(6s CD)", "Spell Counter (6s CD)", 2.2f);
                CombatFeedback.LogBriefing(
                    $"[法术反制者] {st.Unit.CharacterName} 对 {evt.Initiator.CharacterName} 触发奥术反震（{safeDmg} 伤害，进入 6 秒冷却）。",
                    $"[Spell Counter] {st.Unit.CharacterName} jolted {evt.Initiator.CharacterName} ({safeDmg} dmg, 6s ICD).");
                break;
            }
        }

        public void OnEventDidTrigger(RuleCastSpell evt) { }

        public void HandleUnitLifeStateChanged(UnitEntityData unit, UnitLifeState prevLifeState)
        {
            if (!Enabled || unit == null || !unit.Descriptor.State.IsDead || s_Elites.Count == 0)
                return;

            if (s_Elites.TryGetValue(unit, out var dying))
            {
                foreach (var buff in dying.Rally)
                    buff.Remove();
                BreakLink(dying);
                if (dying.Loadout.Affix == UniversalAffixId.DeathEmbers && EnemyScope.IsEnemy(unit))
                    StartZone(dying, false, Main.CombatSeconds);
            }

            foreach (var st in s_Elites.Values)
            {
                if (st.PainLinkPartner == unit)
                    BreakLink(st);
                if (st.Loadout.RaceTrait == RaceTraitId.FanaticSacrifice && !st.LowHpTraitBurstTriggered
                    && Alive(st.Unit) && st.Unit.Group == unit.Group && !unit.IsPlayerFaction
                    && st.Unit.DistanceTo(unit) <= 12f)
                    TriggerFanaticEmpower(st);
            }
        }

        private static void HandleDefenderAffixes(EliteState st, RuleDealDamage evt, int maxHp, float hpRatio, float now)
        {
            var unit = st.Unit;
            if (st.Loadout.Affix == UniversalAffixId.FortifiedBarrier
                && EliteAffixPolicy.ShouldTriggerFortifiedBarrier(hpRatio, st.FortifiedBarrierTriggered))
            {
                st.FortifiedBarrierTriggered = true;
                if (now - st.LastOverloadSec >= 12f)
                    GrantBarrier(st);
            }

            if (st.Loadout.Affix == UniversalAffixId.BloodRage)
            {
                bool burst = EliteAffixPolicy.TryBurstBloodRage(hpRatio, ref st.BloodRageBurstTriggered);
                int current = st.Rage?.IsActive == true ? st.Rage.Rank : 0;
                int rank = EliteAffixPolicy.NextBloodRageRank(current, now, st.LastBloodRageStackSec, burst);
                if (rank != current)
                {
                    st.LastBloodRageStackSec = now;
                    if (current == 0)
                        st.Rage = ApplyBuff(unit, EliteAffixBlueprints.BuffBloodRage, 6f);
                    st.Rage?.SetRank(rank);
                    if (current == 0 || rank == EliteAffixPolicy.MaxBloodRageStacks)
                        CombatFeedback.ShowBark(unit, $"【叠怒 x{rank}】", $"Blood Rage x{rank}", 2f);
                }
                st.Rage?.SetDuration(TimeSpan.FromSeconds(6));
                if (burst && st.Loadout.RaceTrait != RaceTraitId.AbyssalBloodlust)
                    ApplyBuff(unit, EliteAffixBlueprints.BuffAbyssalSurge, 6f);
            }

            if (st.ElementMeter != null && evt.ResultList != null)
            {
                foreach (var hit in evt.ResultList)
                {
                    if (!(hit.Source is EnergyDamage energy))
                        continue;
                    var buff = EliteAffixBlueprints.GetAdaptiveBuff(energy.EnergyType);
                    if (buff == null || (st.Adaptation?.IsActive == true && st.Adaptation.Blueprint == buff)
                        || !st.ElementMeter.TryAdapt((int)energy.EnergyType, hit.FinalValue, maxHp, now))
                        continue;
                    st.Adaptation?.Remove();
                    st.Adaptation = ApplyBuff(unit, buff, 15f);
                    CombatFeedback.ShowBark(unit, buff.Name, buff.Name, 2.2f);
                    break;
                }
            }
        }

        private static void GrantBarrier(EliteState st)
        {
            var unit = st.Unit;
            int value = Math.Max(1, Math.Min(st.EffectiveCr * 3, unit.Stats.HitPoints.ModifiedValue * 15 / 100));
            st.Barrier = ApplyBuff(unit, EliteAffixBlueprints.BuffFortifiedBarrier, 6f);
            if (st.Barrier == null)
                return;
            st.Barrier.StoreModifier(unit.Stats.TemporaryHitPoints.AddModifier(value, st.Barrier, ModifierDescriptor.UntypedStackable));
            CombatFeedback.ShowBark(unit, $"【坚韧护壁】+{value} (6s)", $"Barrier +{value} (6s)", 2.5f);
        }

        private static void HandleLowHpRaceTrait(EliteState st, RuleDealDamage evt, float hpRatio, float now)
        {
            var unit = st.Unit;
            if (st.Loadout.RaceTrait == RaceTraitId.OverloadCircuit && now - st.LastOverloadSec >= 12f && evt.ResultList != null)
            {
                foreach (var hit in evt.ResultList)
                {
                    if (hit.FinalValue > 0 && hit.Source is EnergyDamage energy
                        && (energy.EnergyType == DamageEnergyType.Electricity || energy.EnergyType == DamageEnergyType.Acid))
                    {
                        st.LastOverloadSec = now;
                        st.Barrier?.Remove();
                        ApplyBuff(unit, EliteAffixBlueprints.BuffOverloadedCircuit, 12f);
                        CombatFeedback.ShowBark(unit, "⚡【回路过载】AC -6", "Circuit Overloaded! (-6 AC)", 3f);
                        break;
                    }
                }
            }
            if (st.Loadout.RaceTrait == RaceTraitId.RunicResonance && !st.LowHpTraitBurstTriggered && evt.ResultList != null)
            {
                foreach (var hit in evt.ResultList)
                {
                    if (hit.FinalValue > 0 && (hit.Source is ForceDamage || hit.Source is PhysicalDamage weapon
                        && (weapon.MaterialsMask & PhysicalDamageMaterial.Adamantite) != 0))
                    {
                        st.LowHpTraitBurstTriggered = true;
                        CombatFeedback.ShowBark(unit, "【符文破碎】震波失效", "Rune shattered! Wave cancelled.", 2.5f);
                        break;
                    }
                }
            }

            if (!EliteAffixPolicy.CanTriggerLowHpTraitBurst(hpRatio, st.LowHpTraitBurstTriggered))
                return;

            st.LowHpTraitBurstTriggered = true;
            switch (st.Loadout.RaceTrait)
            {
                case RaceTraitId.AbyssalBloodlust:
                    ApplyBuff(unit, EliteAffixBlueprints.BuffAbyssalSurge, 6f);
                    CombatFeedback.ShowBark(unit, "【深渊渴血】狂化冲锋！", "Abyssal Bloodlust Surge!", 2.5f);
                    break;
                case RaceTraitId.FanaticSacrifice:
                    TriggerFanaticEmpower(st);
                    break;
                case RaceTraitId.GraveChill:
                    var group = unit.Group;
                    for (int i = 0; i < group.Count; i++)
                    {
                        var ally = group[i];
                        if (ally != unit && Alive(ally) && ally.Descriptor.IsUndead && unit.DistanceTo(ally) <= 12f)
                        {
                            GrantBarrier(st);
                            break;
                        }
                    }
                    ApplyAreaPulse(unit, 8 + st.EffectiveCr / 2, true);
                    CombatFeedback.ShowBark(unit, "【墓穴寒凛】负能脉冲！", "Grave Chill Pulse!", 2.5f);
                    break;
                case RaceTraitId.RunicResonance:
                    ApplyAreaPulse(unit, 8 + st.EffectiveCr / 2, false);
                    CombatFeedback.ShowBark(unit, "【符文共鸣震波】", "Runic Resonance Shockwave!", 2.5f);
                    break;
                case RaceTraitId.ApexTrample:
                    StartZone(st, true, now);
                    break;
            }
        }

        private static void TriggerWarCry(EliteState st, float now)
        {
            st.LastWarCrySec = now;
            st.Rally.Clear();
            var group = st.Unit.Group;
            for (int i = 0; i < group.Count; i++)
            {
                var ally = group[i];
                if (!Alive(ally) || st.Unit.DistanceTo(ally) > 15f)
                    continue;
                var buff = ApplyBuff(ally, EliteAffixBlueprints.BuffWarCry, 12f, st.Unit);
                if (buff != null)
                    st.Rally.Add(buff);
            }
            CombatFeedback.ShowBark(st.Unit, "发动【战吼协防】！", "Rallying War Cry!", 2.5f);
        }

        private static void TriggerFanaticEmpower(EliteState st)
        {
            st.LowHpTraitBurstTriggered = true;
            var group = st.Unit.Group;
            for (int i = 0; i < group.Count; i++)
            {
                var ally = group[i];
                if (ally != st.Unit && Alive(ally) && st.Unit.DistanceTo(ally) <= 12f)
                    ApplyBuff(ally, EliteAffixBlueprints.BuffWarCry, 12f, st.Unit);
            }
            CombatFeedback.ShowBark(st.Unit, "【狂信献祭】强化友军！", "Fanatic Sacrifice!", 2.5f);
        }

        internal static UnitEntityData FindPainLinkPartner(UnitEntityData unit)
        {
            var group = unit.Group;
            UnitEntityData best = null;
            if (unit.Descriptor.HasFact(EliteAffixBlueprints.BuffPainLink))
                return null;
            for (int i = 0; i < group.Count; i++)
            {
                var ally = group[i];
                if (ally == unit || !Alive(ally) || ally.Descriptor.HasFact(EliteAffixBlueprints.BuffPainLink)
                    || IconicEncounterRegistry.TryGetBossDefinition(ally, out _) || !InLinkRange(unit, ally))
                    continue;
                if (best == null || ally.Descriptor.HPLeft > best.Descriptor.HPLeft)
                    best = ally;
            }

            return best;
        }

        private static void EstablishPainLink(EliteState st, UnitEntityData best)
        {
            if (best == null)
                return;
            st.PainLinkPartner = best;
            st.Link = ApplyBuff(st.Unit, EliteAffixBlueprints.BuffPainLink);
            st.PartnerLink = ApplyBuff(best, EliteAffixBlueprints.BuffPainLink, caster: st.Unit);
            CombatFeedback.LogBriefing($"[痛楚链接] {st.Unit.CharacterName} → {best.CharacterName}，阻断视线或拉开至 12m 以外断链。",
                $"[Pain Link] {st.Unit.CharacterName} → {best.CharacterName}. Break line of sight or separate by over 12m.");
        }

        private static bool InLinkRange(UnitEntityData unit, UnitEntityData partner) =>
            unit.DistanceTo(partner) <= 12f && unit.HasLOS(partner);

        private static bool IsLinked(EliteState st) =>
            st.Link?.IsActive == true && st.PartnerLink?.IsActive == true
            && Alive(st.Unit) && Alive(st.PainLinkPartner) && st.Unit.Group == st.PainLinkPartner.Group
            && InLinkRange(st.Unit, st.PainLinkPartner);

        private static void BreakLink(EliteState st)
        {
            if (st.PainLinkPartner == null)
                return;
            st.PainLinkPartner = null;
            if (st.Link?.IsAttached == true)
                st.Link.Remove();
            if (st.PartnerLink?.IsAttached == true)
                st.PartnerLink.Remove();
            if (Alive(st.Unit))
                CombatFeedback.ShowBark(st.Unit, "【痛楚链接】已断开", "Pain Link broken!", 2f);
        }

        private static void ApplyAreaPulse(UnitEntityData source, int damage, bool negativeEnergy)
        {
            var party = Game.Instance?.Player?.PartyAndPets;
            if (party == null)
                return;

            for (int i = 0; i < party.Count; i++)
            {
                var p = party[i];
                if (!BossPhaseController.IsValidTarget(p) || source.DistanceTo(p) > 5f || !source.HasLOS(p))
                    continue;
                BaseDamage pulse = negativeEnergy
                    ? new EnergyDamage(DiceFormula.Zero, damage, DamageEnergyType.NegativeEnergy)
                    : new ForceDamage(new ModifiableDiceFormula(DiceFormula.Zero), damage);
                Rulebook.Trigger(new RuleDealDamage(source, p, pulse));
            }
        }

        private static void StartZone(EliteState st, bool trample, float now)
        {
            if (HasActiveTelegraph || BossPhaseController.HasActiveTelegraph || CombatController.IsInTurnBasedCombat()
                || Game.Instance?.CurrentMode != GameModeType.Default
                || (trample && (!BossPhaseController.IsFighting(st.Unit) || !st.Unit.State.CanAct)))
                return;

            float radius = trample ? 4.5f : 3.5f;
            var marker = GroundTelegraph.Show(st.Unit.Position, radius);
            if (marker == null)
                return;

            s_Zone = new TelegraphZone
            {
                Center = st.Unit.Position,
                Source = st.Unit,
                RadiusMeters = radius,
                Marker = marker,
                Timer = new EliteZoneTimer(now, trample),
                Damage = (trample ? 10 : 8) + st.EffectiveCr / 2
            };
            string zh = trample ? "【领主践踏】2.5 秒内控制或击退出圈！" : "【阵亡余烬】2.5 秒后引燃！";
            string en = trample ? "Trample in 2.5s! Disable or push out!" : "Death Embers in 2.5s!";
            CombatFeedback.ShowBark(st.Unit, zh, en, 2.5f);
            CombatFeedback.LogBriefing($"{st.Unit.CharacterName} {zh} 请离开 {radius}m 红圈。",
                $"{st.Unit.CharacterName} {en} Leave the {radius}m circle.");
        }

        private static void ClearZone()
        {
            s_Zone?.Marker?.Dispose();
            s_Zone = null;
        }

        private static void TickZone(float now)
        {
            var zone = s_Zone;
            if (zone == null)
                return;
            var mode = Game.Instance?.CurrentMode;
            if (!Enabled || !EnemyScope.IsEnemy(zone.Source) || CombatController.IsInTurnBasedCombat()
                || mode == GameModeType.Dialog || mode == GameModeType.Cutscene || mode == GameModeType.GameOver)
            {
                ClearZone();
                return;
            }
            // Tactical pause and menu screens suspend the countdown without dismissing the warning.
            if (mode != GameModeType.Default)
                return;
            if (!zone.Marker.UpdateWarning(zone.Timer.TriggerAt - now, EliteZoneTimer.Windup))
            {
                ClearZone();
                return;
            }
            bool canTrample = true;
            if (zone.Timer.Trample)
            {
                var delta = zone.Source.Position - zone.Center;
                canTrample = BossPhaseController.IsFighting(zone.Source) && zone.Source.State.CanAct
                    && BossPhaseMachine.InsideTelegraph(delta.x, delta.y, delta.z, zone.RadiusMeters, null, null);
                if (!canTrample && Alive(zone.Source))
                    CombatFeedback.ShowBark(zone.Source, "【领主践踏】已打断", "Trample interrupted!", 2f);
            }
            bool hit = zone.Timer.ShouldHit(now, canTrample);
            if (zone.Timer.Finished)
                ClearZone();
            if (!hit)
                return;

            var party = Game.Instance?.Player?.PartyAndPets;
            if (party == null)
                return;
            for (int i = 0; i < party.Count; i++)
            {
                var p = party[i];
                if (!BossPhaseController.IsValidTarget(p))
                    continue;
                var offset = p.Position - zone.Center;
                if (!BossPhaseMachine.InsideTelegraph(offset.x, offset.y, offset.z, zone.RadiusMeters, null, null))
                    continue;
                zone.Source.CheckLOS(p.EyePosition, zone.Center, out _, out bool visible);
                if (!visible)
                    continue;

                if (zone.Timer.Trample)
                {
                    GameHelper.DealDirectDamage(zone.Source, p, zone.Damage);
                    ApplyBuff(p, EliteAffixBlueprints.BuffStaggeredBrief, 6f, zone.Source);
                }
                else
                {
                    var fire = new EnergyDamage(DiceFormula.Zero, zone.Damage, DamageEnergyType.Fire);
                    Rulebook.Trigger(new RuleDealDamage(zone.Source, p, fire));
                }
            }
        }

        private static Buff ApplyBuff(UnitEntityData target, BlueprintBuff blueprint, float? seconds = null, UnitEntityData caster = null)
        {
            if (target?.Buffs == null || blueprint == null)
                return null;
            TimeSpan? duration = seconds.HasValue ? TimeSpan.FromSeconds(seconds.Value) : (TimeSpan?)null;
            var buff = target.Buffs.AddBuff(blueprint, caster ?? target, duration);
            if (buff != null)
                s_Buffs.Add(buff);
            return buff;
        }
    }
}
