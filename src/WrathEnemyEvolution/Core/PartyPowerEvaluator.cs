using System;
using System.Collections.Generic;
using System.Globalization;

namespace WrathEnemyEvolution.Core
{
    public enum DifficultyPresetTier
    {
        MechanicsOnly = 0,
        LightEnhanced = 1,
        HighPowerMultiMod = 2,
        Custom = 3
    }

    public sealed class PartyMemberPowerSample
    {
        public int Level { get; set; }
        public int MythicRank { get; set; }
        public int UnbuffedPrimaryStat { get; set; }
        public int UnbuffedAc { get; set; }
        public int UnbuffedAb { get; set; }
        public int UnbuffedCasterLevel { get; set; }
        public int ActiveBuffCount { get; set; }
        public int BuffedAc { get; set; }
        public int BuffedAb { get; set; }
    }

    public sealed class PartyPowerReport
    {
        public PartyPowerReport(
            float levelBaseline,
            float unbuffedPowerCr,
            float buffedCombatCr,
            float highPowerPremium,
            int activePartyCount,
            float avgBuffCount,
            DifficultyPresetTier suggestedTier,
            string summaryLine,
            int peakPrimaryStat = 0,
            int peakCasterLevel = 0,
            int peakAc = 0,
            int peakAb = 0)
        {
            LevelBaseline = levelBaseline;
            UnbuffedPowerCr = unbuffedPowerCr;
            BuffedCombatCr = buffedCombatCr;
            HighPowerPremium = highPowerPremium;
            ActivePartyCount = activePartyCount;
            AvgBuffCount = avgBuffCount;
            SuggestedTier = suggestedTier;
            SummaryLine = summaryLine;
            PeakPrimaryStat = peakPrimaryStat;
            PeakCasterLevel = peakCasterLevel;
            PeakAc = peakAc;
            PeakAb = peakAb;
        }

        public float LevelBaseline { get; }
        public float UnbuffedPowerCr { get; }
        public float BuffedCombatCr { get; }
        public float HighPowerPremium { get; }
        public int ActivePartyCount { get; }
        public float AvgBuffCount { get; }
        public DifficultyPresetTier SuggestedTier { get; }
        public string SummaryLine { get; }
        public int PeakPrimaryStat { get; }
        public int PeakCasterLevel { get; }
        public int PeakAc { get; }
        public int PeakAb { get; }
    }

    /// <summary>
    /// Computes dual-state (unbuffed + buffed) party combat diagnostics for transparent UI display
    /// and AI buff-suppression targeting. Never triggers hidden auto-scaling.
    /// </summary>
    public static class PartyPowerEvaluator
    {
        public static PartyPowerReport Evaluate(IReadOnlyList<PartyMemberPowerSample> samples)
        {
            if (samples == null || samples.Count == 0)
            {
                return new PartyPowerReport(
                    levelBaseline: 1f,
                    unbuffedPowerCr: 1f,
                    buffedCombatCr: 1f,
                    highPowerPremium: 0f,
                    activePartyCount: 0,
                    avgBuffCount: 0f,
                    suggestedTier: DifficultyPresetTier.MechanicsOnly,
                    summaryLine: "No active party samples.");
            }

            int count = samples.Count;
            float sumLevel = 0f;
            float sumMythic = 0f;
            float sumStatExcess = 0f;
            float sumClExcess = 0f;
            float sumAcExcess = 0f;
            float sumAbExcess = 0f;
            float sumBuffCount = 0f;
            float sumBuffDelta = 0f;
            int primary = 0, casterLevel = 0, ac = 0, ab = 0;

            for (int i = 0; i < count; i++)
            {
                var s = samples[i];
                primary = Math.Max(primary, s.UnbuffedPrimaryStat);
                casterLevel = Math.Max(casterLevel, s.UnbuffedCasterLevel);
                ac = Math.Max(ac, s.UnbuffedAc);
                ab = Math.Max(ab, s.UnbuffedAb);
                int level = Math.Max(1, s.Level);
                int mythic = Math.Max(0, s.MythicRank);

                sumLevel += level;
                sumMythic += mythic;

                // Expected baseline primary stat grows modestly from ~18 at Lv1 to ~26 by Lv20.
                float expectedPrimary = 18f + (level / 4f);
                if (s.UnbuffedPrimaryStat > expectedPrimary)
                {
                    sumStatExcess += (s.UnbuffedPrimaryStat - expectedPrimary) * 0.18f;
                }

                // Merged spellbooks / prestige mods elevate unbuffed CL above character level.
                if (s.UnbuffedCasterLevel > level)
                {
                    sumClExcess += (s.UnbuffedCasterLevel - level) * 0.45f;
                }

                float expectedUnbuffedAc = 16f + level * 1.15f;
                if (s.UnbuffedAc > expectedUnbuffedAc)
                {
                    sumAcExcess += (s.UnbuffedAc - expectedUnbuffedAc) * 0.12f;
                }

                float expectedUnbuffedAb = level + (s.UnbuffedPrimaryStat - 10) / 2f;
                if (s.UnbuffedAb > expectedUnbuffedAb)
                {
                    sumAbExcess += (s.UnbuffedAb - expectedUnbuffedAb) * 0.15f;
                }

                sumBuffCount += Math.Max(0, s.ActiveBuffCount);

                int acBuffDelta = Math.Max(0, s.BuffedAc - s.UnbuffedAc);
                int abBuffDelta = Math.Max(0, s.BuffedAb - s.UnbuffedAb);
                sumBuffDelta += acBuffDelta * 0.16f + abBuffDelta * 0.22f;
            }

            float avgLevel = sumLevel / count;
            float avgMythic = sumMythic / count;
            float levelBaseline = avgLevel + 0.5f * avgMythic;

            // Party expansion beyond 6 core members adds structural action-economy power.
            float partySizeDelta = count > 6 ? (count - 6) * 0.9f : (count < 4 ? -(4 - count) * 0.8f : 0f);
            float avgPremium =
                (sumStatExcess + sumClExcess + sumAcExcess + sumAbExcess) / count
                + partySizeDelta;

            float unbuffedPowerCr = Math.Max(1f, levelBaseline + avgPremium);
            float highPowerPremium = Math.Max(0f, unbuffedPowerCr - levelBaseline);

            float avgBuffCount = sumBuffCount / count;
            float avgBuffBonus = (avgBuffCount * 0.14f) + (sumBuffDelta / count);
            float buffedCombatCr = Math.Max(unbuffedPowerCr, unbuffedPowerCr + avgBuffBonus);

            DifficultyPresetTier suggestedTier;
            if (highPowerPremium >= 4.0f || count >= 8 || avgBuffCount >= 18f)
            {
                suggestedTier = DifficultyPresetTier.HighPowerMultiMod;
            }
            else if (highPowerPremium >= 1.5f || avgBuffCount >= 8f)
            {
                suggestedTier = DifficultyPresetTier.LightEnhanced;
            }
            else
            {
                suggestedTier = DifficultyPresetTier.MechanicsOnly;
            }

            string summary = string.Format(
                CultureInfo.InvariantCulture,
                "Party={0} | BaseCR={1:F1} | UnbuffedCR={2:F1} (+{3:F1}) | BuffedCR={4:F1} (Buffs={5:F1}) | Suggested={6}",
                count,
                levelBaseline,
                unbuffedPowerCr,
                highPowerPremium,
                buffedCombatCr,
                avgBuffCount,
                suggestedTier);

            return new PartyPowerReport(
                levelBaseline,
                unbuffedPowerCr,
                buffedCombatCr,
                highPowerPremium,
                count,
                avgBuffCount,
                suggestedTier,
                summary, primary, casterLevel, ac, ab);
        }
    }
}
