using System;
using System.Collections.Generic;
using System.Text;
using Kingmaker;
using Kingmaker.Blueprints;
using Kingmaker.Blueprints.Classes.Experience;
using Kingmaker.EntitySystem.Entities;
using Kingmaker.Enums;
using Kingmaker.PubSubSystem;
using Kingmaker.UnitLogic;
using Kingmaker.UnitLogic.Buffs;
using TurnBased.Controllers;
using UnityEngine;
using WrathEnemyEvolution.Blueprints;
using WrathEnemyEvolution.Core;
using WrathEnemyEvolution.Feedback;
using WrathEnemyEvolution.Perception;

namespace WrathEnemyEvolution.Mechanics
{
    /// <summary>
    /// Dynamically evaluates CombatGroups when combat begins:
    /// runs obsolete ΔCR circuit-breaker, role-diversity elite selection, 40% medium-encounter gating,
    /// attaches strict 2-slot inspectable features (1 RaceTrait + 1 UniversalAffix),
    /// applies visual 1.14x scale anchor, non-save scaling tiers, and Mental Resilience stacks.
    /// </summary>
    public sealed class ElitePromotionController : IUnitCombatHandler
    {
        private sealed class GroupState
        {
            public readonly HashSet<string> Seen = new HashSet<string>(StringComparer.Ordinal);
            public readonly EncounterPromotionRequest Request = new EncounterPromotionRequest();
            public readonly List<UniversalAffixId> Affixes = new List<UniversalAffixId>(3);
            public readonly List<(UnitEntityData Unit, RoleArchetype Role, EliteLoadout Loadout, int Cr)> Promoted =
                new List<(UnitEntityData, RoleArchetype, EliteLoadout, int)>(3);
        }

        private static readonly Dictionary<string, GroupState> s_Groups = new Dictionary<string, GroupState>(StringComparer.Ordinal);
        private sealed class Encounter
        {
            public Buff Marker;
            public int BonusHp;
            public bool IsBoss;
            public Vector3? OriginalScale;
        }

        private static readonly Dictionary<UnitEntityData, Encounter> s_Encounters = new Dictionary<UnitEntityData, Encounter>();

        private static int s_EncountersSinceLastPromotion = 1;
        public static int PromotedElitesThisCombat { get; private set; }
        internal static bool HasEncounters => s_Encounters.Count > 0;

        internal static void ReleaseIneligibleUnits()
        {
            List<UnitEntityData> remove = null;
            foreach (var pair in s_Encounters)
            {
                if (EnemyScope.IsEnemy(pair.Key) && (pair.Value.IsBoss || Main.Settings.EnableEliteSystem))
                    continue;
                (remove ??= new List<UnitEntityData>()).Add(pair.Key);
            }
            if (remove == null)
                return;
            foreach (var unit in remove)
            {
                EliteAffixRuntime.ReleaseUnit(unit);
                ReleaseUnit(unit);
            }
        }

        public static void ResetCombatState()
        {
            s_Groups.Clear();
            foreach (var unit in new List<UnitEntityData>(s_Encounters.Keys))
                ReleaseUnit(unit);
            PromotedElitesThisCombat = 0;
        }

        private static void ReleaseUnit(UnitEntityData unit)
        {
            if (!s_Encounters.TryGetValue(unit, out var encounter))
                return;

            s_Encounters.Remove(unit);
            if (!encounter.IsBoss)
                PromotedElitesThisCombat = Math.Max(0, PromotedElitesThisCombat - 1);
            try
            {
                MentalResilienceRuntime.Remove(unit);
                if (unit.IsDisposed)
                    return;
                if (encounter.Marker != null && encounter.Marker.IsAttached && !encounter.Marker.IsDisposed)
                {
                    if (encounter.BonusHp > 0 && !unit.Descriptor.State.IsDead)
                        unit.Damage = DifficultyScalingPolicy.DamageAfterRemovingBonus(
                            unit.Stats.HitPoints.ModifiedValue, encounter.BonusHp, unit.Damage);
                    encounter.Marker.Remove();
                }
                var view = unit.View;
                if (encounter.OriginalScale.HasValue && view != null && view.m_OriginalScale == encounter.OriginalScale.Value * 1.14f)
                {
                    view.m_OriginalScale = encounter.OriginalScale.Value;
                    view.UpdateScaleImmediately();
                }
            }
            catch (Exception ex)
            {
                Main.LogError("Failed to restore encounter modifiers", ex);
            }
        }

        public void HandleUnitJoinCombat(UnitEntityData unit)
        {
            var settings = Main.Settings;
            if (!Main.IsEnabled || !EnemyScope.IsEnemy(unit) || EliteAffixBlueprints.BuffEncounter == null)
                return;

            var gate = PartyPowerSampler.CurrentSafetyGate;
            if (gate == null || gate.Phase != SafetyGatePhase.ActiveFull)
                return;

            string groupId = unit.Group.Id;
            if (string.IsNullOrEmpty(groupId) || string.IsNullOrEmpty(unit.UniqueId))
                return;
            if (!s_Groups.TryGetValue(groupId, out var state))
            {
                state = new GroupState();
                s_Groups.Add(groupId, state);
                state.Request.GroupId = groupId;
                state.Request.EncountersSinceLastPromotion = s_EncountersSinceLastPromotion;
                state.Request.DeterministicRoll0To99 = Math.Abs((groupId.GetHashCode() ^ (PartyPowerSampler.CachedPartyMaxLevel * 31)) % 100);
            }
            if (state.Seen.Contains(unit.UniqueId))
                return;

            try
            {
                ProcessCombatGroup(unit.Group, gate, settings, state);
            }
            catch (Exception ex)
            {
                Main.LogError($"Failed to evaluate combat group {groupId}", ex);
            }
        }

        public void HandleUnitLeaveCombat(UnitEntityData unit)
        {
        }

        private static void ProcessCombatGroup(
            Kingmaker.UnitLogic.Groups.UnitGroup group,
            SafetyGateDecision gate,
            Settings settings,
            GroupState state)
        {
            var report = PartyPowerSampler.CurrentReport;
            float levelBaseline = report != null ? report.LevelBaseline : PartyPowerSampler.CachedPartyMaxLevel;
            int activeParty = settings.EnableSmallPartyProtection ? report?.ActivePartyCount ?? 1 : 6;
            int chapter = Game.Instance.Player.Chapter;
            int chapterEstimate = chapter >= 1 && chapter <= 6 ? chapter : EstimateChapterFromLevel(PartyPowerSampler.CachedPartyMaxLevel);

            bool firstWave = state.Seen.Count == 0;
            var candidates = new List<EliteCandidate>(group.Count);
            var memberLookup = new Dictionary<string, (UnitEntityData Unit, RoleArchetype Archetype, RaceTraitId RaceTrait, int Cr)>(StringComparer.Ordinal);

            for (int i = 0; i < group.Count; i++)
            {
                var member = group[i];
                if (!EnemyScope.IsEnemy(member) || member.Descriptor.State.IsDead || member.Descriptor.HPLeft <= 0
                    || string.IsNullOrEmpty(member.UniqueId))
                    continue;

                bool newMember = state.Seen.Add(member.UniqueId);
                bool isCurated = settings.EnableEliteSystem && settings.EnableIconicEliteTuning && IconicEncounterRegistry.IsCuratedIconicElite(member);
                bool isBoss = IconicEncounterRegistry.TryGetBossDefinition(member, out _) || (!isCurated && IsBossUnit(member));
                int cr = ResolveEffectiveCr(member);
                if (isBoss)
                {
                    if (newMember && !s_Encounters.ContainsKey(member) && !BossPhaseController.IsManagedNoScalingBoss(member)
                        && settings.SelectedTier != DifficultyPresetTier.MechanicsOnly)
                        ApplyTierScaling(member, cr, isBoss: true, settings);
                    continue;
                }
                if (!settings.EnableEliteSystem || !gate.AllowDynamicElites ||
                    (s_Encounters.ContainsKey(member) && !state.Request.PriorPromotions.ContainsKey(member.UniqueId)))
                    continue;
                var archetype = LazyUnitInjectorPatch.ResolveRole(member, cr);
                var raceTrait = ResolveRaceTrait(member, archetype);

                candidates.Add(new EliteCandidate
                {
                    UnitId = member.UniqueId,
                    EffectiveCr = cr,
                    Archetype = archetype,
                    IsNamedMiniBoss = isCurated || IsNamedMiniBoss(member)
                });
                memberLookup[member.UniqueId] = (member, archetype, raceTrait, cr);
            }

            if (!settings.EnableEliteSystem || !gate.AllowDynamicElites || candidates.Count == 0)
                return;

            var request = state.Request;
            request.Chapter = chapterEstimate;
            request.Candidates = candidates;
            request.LevelBaseline = levelBaseline;
            request.ActivePartyCount = activeParty;
            request.DynamicPromotionChancePercent = settings.DynamicPromotionChancePercent;

            var result = ElitePromotionPolicy.Evaluate(request);
            request.Candidates = null;
            if (result.ConsumedDynamicRoll || result.SkippedReason == PromotionSkipReason.CooldownOrChanceSkipped)
                request.MediumRollPassed = result.ConsumedDynamicRoll;
            if (result.ConsumedDynamicRoll)
                s_EncountersSinceLastPromotion = 0;
            else if (firstWave && s_EncountersSinceLastPromotion < 1)
                s_EncountersSinceLastPromotion++;

            if (result.PromotedUnitIds.Count == 0)
                return;

            var cnSummary = new StringBuilder();
            var enSummary = new StringBuilder();

            for (int i = 0; i < result.PromotedUnitIds.Count; i++)
            {
                string id = result.PromotedUnitIds[i];
                if (!memberLookup.TryGetValue(id, out var info))
                    continue;

                int seed = (id.GetHashCode() ^ (i * 997));
                EliteLoadout loadout;
                if (settings.EnableIconicEliteTuning
                    && IconicEncounterRegistry.TryGetCuratedEliteLoadout(info.Unit, out var curatedRace, out var curatedAffix))
                {
                    bool resilience = EliteAffixPolicy.ShouldGrantMentalResilience(
                        settings.SelectedTier,
                        info.Cr,
                        isEliteOrBoss: true,
                        settings.CustomEnableMentalResilience);
                    loadout = new EliteLoadout(curatedRace, curatedAffix, resilience);
                }
                else
                {
                    loadout = EliteAffixPolicy.AssignLoadout(
                        info.RaceTrait,
                        info.Archetype,
                        info.Cr,
                        chapterEstimate,
                        seed,
                        state.Affixes.Count > 0 ? state.Affixes[state.Affixes.Count - 1] : null,
                        settings.SelectedTier,
                        settings.CustomEnableMentalResilience);
                }

                var linkPartner = loadout.Affix == UniversalAffixId.AbyssalPainLink
                    ? EliteAffixRuntime.FindPainLinkPartner(info.Unit) : null;
                var affix = EliteAffixPolicy.ResolveAvailableAffix(loadout.Affix, chapterEstimate, settings.EnableTempBuffSuppression,
                    linkPartner != null,
                    TurnBasedCounterplayPolicy.AllowEliteGroundAffix(CombatController.IsInTurnBasedCombat(), settings.EnableTurnBasedCounterplay),
                    state.Affixes);
                if (affix != loadout.Affix)
                    loadout = new EliteLoadout(loadout.RaceTrait, affix, loadout.GrantMentalResilience);
                if (!PromoteUnit(info.Unit, info.Archetype, loadout, info.Cr, settings, linkPartner))
                    continue;
                request.PriorPromotions[id] = info.Archetype;
                state.Affixes.Add(affix);
                state.Promoted.Add((info.Unit, info.Archetype, loadout, info.Cr));
                PromotedElitesThisCombat++;

                if (cnSummary.Length > 0)
                {
                    cnSummary.Append(" | ");
                    enSummary.Append(" | ");
                }
                cnSummary.Append($"{info.Unit.CharacterName} CR{info.Cr} [{FormatRaceCn(loadout.RaceTrait)} / {FormatAffixCn(loadout.Affix)}]");
                enSummary.Append($"{info.Unit.CharacterName} CR{info.Cr} [{loadout.RaceTrait} / {loadout.Affix}]");
            }

            if (cnSummary.Length > 0)
            {
                CombatFeedback.LogBriefing("[精英识别] " + cnSummary, "[Elites Detected] " + enSummary);
            }

            if (settings.EnableEliteFormations && state.Promoted.Count >= 2)
            {
                EliteAffixRuntime.TryRegisterSquadFormation(state.Request.GroupId, state.Promoted);
            }
        }

        private static bool PromoteUnit(UnitEntityData unit, RoleArchetype archetype, EliteLoadout loadout, int cr, Settings settings, UnitEntityData linkPartner)
        {
            var encounter = ApplyTierScaling(unit, cr, isBoss: false, settings);
            if (encounter == null)
                return false;
            var raceFeature = EliteAffixBlueprints.GetRaceTraitFeature(loadout.RaceTrait);
            var affixFeature = EliteAffixBlueprints.GetAffixFeature(loadout.Affix);

            if (raceFeature != null && !unit.Descriptor.HasFact(raceFeature))
                encounter.StoreFact(unit.Descriptor.AddFact(raceFeature));

            if (affixFeature != null && !unit.Descriptor.HasFact(affixFeature))
                encounter.StoreFact(unit.Descriptor.AddFact(affixFeature));

            var roleCue = EliteAffixBlueprints.GetRoleVisualBuff(SquadFormationPolicy.ResolveRoleVisual(archetype));
            if (roleCue != null && unit.Buffs != null)
            {
                var cueBuff = unit.Buffs.AddBuff(roleCue, unit, duration: null);
                if (cueBuff != null)
                    encounter.StoreFact(cueBuff);
            }

            EliteAffixRuntime.RegisterPromotedElite(unit, archetype, loadout, cr, linkPartner);

            if (unit.View != null)
            {
                s_Encounters[unit].OriginalScale = unit.View.m_OriginalScale;
                unit.View.m_OriginalScale *= 1.14f;
                unit.View.UpdateScaleImmediately();
            }
            return true;
        }

        private static Buff ApplyTierScaling(
            UnitEntityData unit,
            int cr,
            bool isBoss,
            Settings settings)
        {
            var encounter = unit.Buffs.AddBuff(EliteAffixBlueprints.BuffEncounter, unit, duration: null);
            if (encounter == null)
                return null;
            var state = new Encounter { Marker = encounter, IsBoss = isBoss };
            s_Encounters[unit] = state;
            var customOpts = new CustomScalingOptions
            {
                HpPercentBonus = settings.CustomHpPercentBonus,
                AbBonus = settings.CustomAbBonus,
                AcBonus = settings.CustomAcBonus,
                EnableMentalResilience = settings.CustomEnableMentalResilience
            };

            var mods = DifficultyScalingPolicy.Resolve(settings.SelectedTier, cr, !isBoss, isBoss, customOpts);
            if (mods.HpPercentBonus > 0 && unit.Stats?.HitPoints != null)
            {
                int bonusHp = Math.Max(1, unit.Stats.HitPoints.ModifiedValue * mods.HpPercentBonus / 100);
                encounter.StoreModifier(unit.Stats.HitPoints.AddModifier(bonusHp, encounter, ModifierDescriptor.UntypedStackable));
                state.BonusHp = bonusHp;
            }

            if (mods.AbBonus > 0 && unit.Stats?.AdditionalAttackBonus != null)
            {
                encounter.StoreModifier(unit.Stats.AdditionalAttackBonus.AddModifier(mods.AbBonus, encounter, ModifierDescriptor.UntypedStackable));
            }

            // Natural Armor bonus preserves frozen Touch AC = +0 (Redline A)
            if (mods.AcBonus > 0 && unit.Stats?.AC != null)
            {
                encounter.StoreModifier(unit.Stats.AC.AddModifier(mods.AcBonus, encounter, ModifierDescriptor.NaturalArmor));
            }

            if (mods.EnableMentalResilience && MentalResilienceRuntime.GetRemainingStacks(unit) == 0)
                MentalResilienceRuntime.GrantStack(unit, 1);
            return encounter;
        }

        private static bool IsBossUnit(UnitEntityData unit)
        {
            var exp = unit.Blueprint?.GetComponent<Experience>();
            if (exp != null && exp.Encounter == EncounterType.Boss)
                return true;

            string bpName = unit.Blueprint?.name;
            return !string.IsNullOrEmpty(bpName) && bpName.IndexOf("_Boss", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static bool IsNamedMiniBoss(UnitEntityData unit)
        {
            string bpName = unit.Blueprint?.name;
            return !string.IsNullOrEmpty(bpName)
                && (bpName.IndexOf("MiniBoss", StringComparison.OrdinalIgnoreCase) >= 0
                    || bpName.IndexOf("Miniboss", StringComparison.OrdinalIgnoreCase) >= 0
                    || bpName.IndexOf("Commander", StringComparison.OrdinalIgnoreCase) >= 0
                    || bpName.IndexOf("Leader", StringComparison.OrdinalIgnoreCase) >= 0
                    || bpName.IndexOf("Champion", StringComparison.OrdinalIgnoreCase) >= 0);
        }

        private static int ResolveEffectiveCr(UnitEntityData unit)
        {
            int cr = unit.Blueprint != null ? unit.Blueprint.CR : 0;
            if (cr > 0)
                return cr;

            int lvl = Math.Max(1, unit.Descriptor.Progression.CharacterLevel);
            int mythic = Math.Max(0, unit.Descriptor.Progression.MythicLevel);
            return lvl + mythic / 2;
        }

        private static RaceTraitId ResolveRaceTrait(UnitEntityData unit, RoleArchetype archetype)
        {
            if (unit.Descriptor.IsUndead)
                return RaceTraitId.GraveChill;

            string name = ((unit.Blueprint?.name ?? string.Empty) + " " + (unit.Blueprint?.Type?.name ?? string.Empty)).ToLowerInvariant();
            if (name.Contains("construct") || name.Contains("golem") || name.Contains("inevitable"))
                return RaceTraitId.RunicResonance;
            if (name.Contains("cyborg") || name.Contains("blackwater") || name.Contains("kalavakus") || name.Contains("machine"))
                return RaceTraitId.OverloadCircuit;
            if (name.Contains("dragon") || name.Contains("treant") || name.Contains("beast") || name.Contains("gargoyle") || name.Contains("smilodon"))
                return RaceTraitId.ApexTrample;
            if (archetype == RoleArchetype.DivineSupport || name.Contains("cultist") || name.Contains("baphomet") || name.Contains("deskari"))
                return RaceTraitId.FanaticSacrifice;

            return RaceTraitId.AbyssalBloodlust;
        }

        private static int EstimateChapterFromLevel(int partyMaxLevel)
        {
            if (partyMaxLevel <= 5) return 1;
            if (partyMaxLevel <= 9) return 2;
            if (partyMaxLevel <= 14) return 3;
            if (partyMaxLevel <= 17) return 4;
            return 5;
        }

        private static string FormatRaceCn(RaceTraitId t) => t switch
        {
            RaceTraitId.AbyssalBloodlust => "深渊渴血",
            RaceTraitId.FanaticSacrifice => "狂信献祭",
            RaceTraitId.GraveChill => "墓穴寒凛",
            RaceTraitId.OverloadCircuit => "过载回路",
            RaceTraitId.RunicResonance => "符文共鸣",
            RaceTraitId.ApexTrample => "领主践踏",
            _ => t.ToString()
        };

        private static string FormatAffixCn(UniversalAffixId a) => a switch
        {
            UniversalAffixId.FortifiedBarrier => "坚韧护壁",
            UniversalAffixId.BloodRage => "受击叠怒",
            UniversalAffixId.WarCry => "战吼协防",
            UniversalAffixId.AdaptiveCarapace => "元素适应",
            UniversalAffixId.SpellCounter => "法术反制",
            UniversalAffixId.DeathEmbers => "阵亡余烬",
            UniversalAffixId.AbyssalPainLink => "痛楚链接",
            UniversalAffixId.SpellbreakerFocus => "破法专注",
            _ => a.ToString()
        };
    }
}
