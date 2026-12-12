using System;
using System.Collections.Generic;
using Kingmaker;
using Kingmaker.EntitySystem.Entities;
using Kingmaker.EntitySystem.Stats;
using Kingmaker.UnitLogic;
using Kingmaker.UnitLogic.Parts;
using WrathEnemyEvolution.Blueprints;
using WrathEnemyEvolution.Mechanics;
using WrathEnemyEvolution.Core;

namespace WrathEnemyEvolution.Perception
{
    /// <summary>
    /// Samples unbuffed (FilterIsNoTempBuff) and buffed combat stats of the active player party
    /// on a throttled cadence for transparent UMM diagnostics and AI awareness.
    /// Never performs silent automatic difficulty tier switching.
    /// </summary>
    public static class PartyPowerSampler
    {
        private static double s_LastSampleRealTime = -999.0;
        private const double SampleCooldownSeconds = 1.5;

        public static PartyPowerReport CurrentReport { get; private set; } =
            PartyPowerEvaluator.Evaluate(Array.Empty<PartyMemberPowerSample>());

        public static SafetyGateDecision CurrentSafetyGate { get; private set; } =
            CampaignSafetyGatePolicy.Evaluate(partyMaxLevel: 1, activePartyCount: 6);

        public static int CachedPartyMaxLevel { get; private set; } = 1;

        public static void RefreshIfNeeded(bool force = false)
        {
            var game = Game.Instance;
            if (game?.Player == null)
                return;

            double now = game.Player.GameTime.TotalSeconds;
            if (!force && Math.Abs(now - s_LastSampleRealTime) < SampleCooldownSeconds)
                return;

            s_LastSampleRealTime = now;
            SampleNow(game);
        }

        public static void SampleNow(Game game = null)
        {
            game = game ?? Game.Instance;
            var party = game?.Player?.Party;
            if (party == null || party.Count == 0)
            {
                CurrentReport = PartyPowerEvaluator.Evaluate(Array.Empty<PartyMemberPowerSample>());
                CurrentSafetyGate = EvaluateGateFromSettings(1, 0);
                CachedPartyMaxLevel = 1;
                return;
            }

            var samples = new List<PartyMemberPowerSample>(party.Count);
            int maxLevel = 1;
            bool partyInCombat = game.Player.IsInCombat;

            for (int i = 0; i < party.Count; i++)
            {
                var unit = party[i];
                if (unit == null || unit.IsDisposed || unit.Descriptor?.Stats == null || unit.IsDetached
                    || unit.Get<UnitPartSummonedMonster>() != null || !unit.IsPlayerFaction)
                    continue;

                bool present = unit.IsInGame && !unit.Suppressed;
                bool groupInCombat = present && partyInCombat && (unit.IsInCombat || (unit.Group != null && unit.Group.IsInCombat));
                if (!CampaignSafetyGatePolicy.CountsAsParticipant(present, unit.State.IsConscious,
                    unit.Passive, unit.State.Features.IsIgnoredByCombat, partyInCombat, groupInCombat))
                    continue;

                int charLevel = Math.Max(1, unit.Descriptor.Progression.CharacterLevel);
                int mythicLevel = Math.Max(0, unit.Descriptor.Progression.MythicLevel);
                if (charLevel > maxLevel)
                    maxLevel = charLevel;

                var stats = unit.Descriptor.Stats;
                int unbuffedStr = ReadUnbuffedStat(stats.Strength);
                int unbuffedDex = ReadUnbuffedStat(stats.Dexterity);
                int unbuffedInt = ReadUnbuffedStat(stats.Intelligence);
                int unbuffedWis = ReadUnbuffedStat(stats.Wisdom);
                int unbuffedCha = ReadUnbuffedStat(stats.Charisma);
                int unbuffedPrimary = Math.Max(
                    Math.Max(unbuffedStr, unbuffedDex),
                    Math.Max(unbuffedInt, Math.Max(unbuffedWis, unbuffedCha)));

                int unbuffedAc = ReadUnbuffedStat(stats.AC);
                int unbuffedAb = ReadUnbuffedStat(stats.BaseAttackBonus) + Math.Max(0, (Math.Max(unbuffedStr, unbuffedDex) - 10) / 2);

                int maxCasterLevel = 0;
                foreach (var spellbook in unit.Descriptor.Spellbooks)
                {
                    if (spellbook != null && spellbook.CasterLevel > maxCasterLevel)
                        maxCasterLevel = spellbook.CasterLevel;
                }

                int visibleBuffCount = 0;
                if (unit.Buffs != null)
                {
                    foreach (var buff in unit.Buffs)
                    {
                        if (TempBuffSuppressionService.CanSuppress(buff))
                            visibleBuffCount++;
                    }
                }

                int buffedAc = stats.AC.ModifiedValue;
                int buffedStrDexMod = Math.Max(0, (Math.Max(stats.Strength.ModifiedValue, stats.Dexterity.ModifiedValue) - 10) / 2);
                int buffedAb = stats.BaseAttackBonus.ModifiedValue + stats.AdditionalAttackBonus.ModifiedValue + buffedStrDexMod;

                samples.Add(new PartyMemberPowerSample
                {
                    Level = charLevel,
                    MythicRank = mythicLevel,
                    UnbuffedPrimaryStat = unbuffedPrimary,
                    UnbuffedAc = unbuffedAc,
                    UnbuffedAb = unbuffedAb,
                    UnbuffedCasterLevel = maxCasterLevel,
                    ActiveBuffCount = visibleBuffCount,
                    BuffedAc = buffedAc,
                    BuffedAb = buffedAb
                });
            }

            CachedPartyMaxLevel = maxLevel;
            CurrentReport = PartyPowerEvaluator.Evaluate(samples);
            CurrentSafetyGate = EvaluateGateFromSettings(maxLevel, samples.Count);
        }

        private static SafetyGateDecision EvaluateGateFromSettings(int maxLevel, int activeCount)
        {
            var settings = Main.Settings;
            int threshold = settings != null ? settings.UnlockLevelThreshold : 5;
            bool ignorePrologue = settings != null && settings.IgnorePrologueGate;
            string area = Game.Instance?.CurrentlyLoadedArea?.AssetGuid.ToString();
            bool inPrologue = area == VanillaGuids.AreaPrologueCaves || area == VanillaGuids.AreaPrologueLabyrinth
                || area == VanillaGuids.AreaPrologueKenabres || area == VanillaGuids.AreaPrologueNeathholm;
            return CampaignSafetyGatePolicy.Evaluate(maxLevel, activeCount, threshold, ignorePrologue,
                settings?.EnableSmallPartyProtection ?? true, inPrologue);
        }

        private static int ReadUnbuffedStat(ModifiableValue stat)
        {
            if (stat == null)
                return 0;

            return stat.ApplyModifiersFiltered(stat.BaseValue, ModifiableValue.FilterIsNoTempBuff);
        }
    }
}
