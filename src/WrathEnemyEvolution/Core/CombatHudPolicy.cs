using System;
using System.Collections.Generic;

namespace WrathEnemyEvolution.Core
{
    public enum TelegraphVisualStyle
    {
        EliteDanger = 0,
        EmberBurn = 1,
        Frost = 2,
        Fire = 3,
        Lightning = 4,
        Acid = 5,
        Shadow = 6,
        Arcane = 7,
        Mischief = 8
    }

    public readonly struct TelegraphPalette
    {
        public TelegraphPalette(
            TelegraphVisualStyle style,
            float startR, float startG, float startB,
            float endR, float endG, float endB,
            float activeR, float activeG, float activeB,
            string hudHexColor)
        {
            Style = style;
            StartR = startR;
            StartG = startG;
            StartB = startB;
            EndR = endR;
            EndG = endG;
            EndB = endB;
            ActiveR = activeR;
            ActiveG = activeG;
            ActiveB = activeB;
            HudHexColor = hudHexColor ?? "#FF6B4A";
        }

        public TelegraphVisualStyle Style { get; }
        public float StartR { get; }
        public float StartG { get; }
        public float StartB { get; }
        public float EndR { get; }
        public float EndG { get; }
        public float EndB { get; }
        public float ActiveR { get; }
        public float ActiveG { get; }
        public float ActiveB { get; }
        public string HudHexColor { get; }
    }

    public enum CombatHudCategory
    {
        BossTelegraph = 0,
        PlayfulDarknessHunt = 1,
        EliteTelegraph = 2,
        BossCounterWindow = 3,
        SquadFormation = 4,
        PayoffMomentum = 5
    }

    public readonly struct CombatHudEntry
    {
        public CombatHudEntry(
            CombatHudCategory category,
            TelegraphVisualStyle style,
            string title,
            string counterplayHint,
            string timingBadge,
            float urgencyScore,
            string accentHex = null)
        {
            Category = category;
            Style = style;
            Title = title ?? string.Empty;
            CounterplayHint = counterplayHint ?? string.Empty;
            TimingBadge = timingBadge ?? string.Empty;
            UrgencyScore = urgencyScore;
            AccentHex = accentHex ?? string.Empty;
        }

        public CombatHudCategory Category { get; }
        public TelegraphVisualStyle Style { get; }
        public string Title { get; }
        public string CounterplayHint { get; }
        public string TimingBadge { get; }
        public float UrgencyScore { get; }
        public string AccentHex { get; }
    }

    public sealed class CombatHudSnapshot
    {
        public CombatHudSnapshot(bool isTurnBased, int totalEntryCount, IReadOnlyList<CombatHudEntry> entries)
        {
            IsTurnBased = isTurnBased;
            Entries = entries ?? Array.Empty<CombatHudEntry>();
            TotalEntryCount = Math.Max(0, totalEntryCount);
        }

        public bool Visible => Entries.Count > 0;
        public bool IsTurnBased { get; }
        public int TotalEntryCount { get; }
        public int HiddenOverflowCount => Math.Max(0, TotalEntryCount - Entries.Count);
        public IReadOnlyList<CombatHudEntry> Entries { get; }
    }

    /// <summary>
    /// Pure, engine-free policy for GroundTelegraph visual coding and the compact
    /// In-Combat Tactical Counterplay HUD (visibility gates, viewport clamping, sorting, and formatting).
    /// </summary>
    public static class CombatHudPolicy
    {
        public const float DefaultPosX = 24f;
        public const float DefaultPosY = 120f;
        public const float MinPosX = 0f;
        public const float MaxPosX = 7680f;
        public const float MinPosY = 0f;
        public const float MaxPosY = 4320f;
        public const float DefaultWidth = 340f;
        public const float CollapsedWidth = 220f;
        public const float CollapsedHeight = 32f;
        public const int MaxVisibleEntries = 6;
        public const int MaxTitleLength = 42;
        public const int MaxHintLength = 68;
        public const int ActiveWarningStage = 10;

        private static readonly TelegraphPalette s_EliteDanger = new TelegraphPalette(
            TelegraphVisualStyle.EliteDanger,
            1.00f, 0.72f, 0.12f,
            0.98f, 0.16f, 0.12f,
            1.00f, 0.34f, 0.22f,
            "#FF6B4A");

        private static readonly TelegraphPalette s_EmberBurn = new TelegraphPalette(
            TelegraphVisualStyle.EmberBurn,
            1.00f, 0.56f, 0.10f,
            0.95f, 0.28f, 0.06f,
            1.00f, 0.44f, 0.10f,
            "#FF8C32");

        private static readonly TelegraphPalette s_Frost = new TelegraphPalette(
            TelegraphVisualStyle.Frost,
            0.38f, 0.80f, 1.00f,
            0.14f, 0.56f, 0.98f,
            0.68f, 0.94f, 1.00f,
            "#4FD8FF");

        private static readonly TelegraphPalette s_Fire = new TelegraphPalette(
            TelegraphVisualStyle.Fire,
            1.00f, 0.64f, 0.14f,
            0.96f, 0.18f, 0.06f,
            1.00f, 0.40f, 0.08f,
            "#FF5733");

        private static readonly TelegraphPalette s_Lightning = new TelegraphPalette(
            TelegraphVisualStyle.Lightning,
            0.98f, 0.94f, 0.28f,
            0.42f, 0.88f, 1.00f,
            0.84f, 0.98f, 1.00f,
            "#FFE44D");

        private static readonly TelegraphPalette s_Acid = new TelegraphPalette(
            TelegraphVisualStyle.Acid,
            0.62f, 0.95f, 0.20f,
            0.26f, 0.84f, 0.16f,
            0.54f, 1.00f, 0.32f,
            "#7CE842");

        private static readonly TelegraphPalette s_Shadow = new TelegraphPalette(
            TelegraphVisualStyle.Shadow,
            0.64f, 0.34f, 0.92f,
            0.42f, 0.14f, 0.72f,
            0.80f, 0.44f, 1.00f,
            "#B97BFF");

        private static readonly TelegraphPalette s_Arcane = new TelegraphPalette(
            TelegraphVisualStyle.Arcane,
            0.48f, 0.60f, 1.00f,
            0.72f, 0.30f, 0.98f,
            0.84f, 0.54f, 1.00f,
            "#7EA6FF");

        private static readonly TelegraphPalette s_Mischief = new TelegraphPalette(
            TelegraphVisualStyle.Mischief,
            1.00f, 0.48f, 0.82f,
            0.96f, 0.22f, 0.64f,
            1.00f, 0.62f, 0.88f,
            "#FF66C4");

        public static TelegraphVisualStyle ResolveBossStyle(BossActionEffectKind effectKind, int? energyType = null)
        {
            switch (effectKind)
            {
                case BossActionEffectKind.FrostTideTelegraph:
                    return TelegraphVisualStyle.Frost;

                case BossActionEffectKind.Hellfire:
                    return TelegraphVisualStyle.Fire;

                case BossActionEffectKind.Storm:
                case BossActionEffectKind.ArcaneCoreChargeShield:
                    return TelegraphVisualStyle.Lightning;

                case BossActionEffectKind.Swarm:
                    return TelegraphVisualStyle.Acid;

                case BossActionEffectKind.DevourMawTelegraph:
                case BossActionEffectKind.ShadowBreath:
                case BossActionEffectKind.SoulDrain:
                    return TelegraphVisualStyle.Shadow;

                case BossActionEffectKind.Labyrinth:
                case BossActionEffectKind.Rift:
                case BossActionEffectKind.RuneSeal:
                case BossActionEffectKind.Mirage:
                    return TelegraphVisualStyle.Arcane;

                case BossActionEffectKind.FinalTide:
                    if (energyType == 1)
                        return TelegraphVisualStyle.Frost;
                    if (energyType == 0)
                        return TelegraphVisualStyle.Fire;
                    if (energyType == 3)
                        return TelegraphVisualStyle.Lightning;
                    return TelegraphVisualStyle.Arcane;

                case BossActionEffectKind.Mischief:
                    if (energyType == 0)
                        return TelegraphVisualStyle.Fire;
                    if (energyType == 1)
                        return TelegraphVisualStyle.Frost;
                    if (energyType == 3)
                        return TelegraphVisualStyle.Lightning;
                    return TelegraphVisualStyle.Mischief;

                default:
                    return TelegraphVisualStyle.EliteDanger;
            }
        }

        public static TelegraphVisualStyle ResolveEliteStyle(bool isTrample)
        {
            return isTrample ? TelegraphVisualStyle.EliteDanger : TelegraphVisualStyle.EmberBurn;
        }

        public static TelegraphPalette GetPalette(TelegraphVisualStyle style)
        {
            switch (style)
            {
                case TelegraphVisualStyle.EmberBurn:
                    return s_EmberBurn;
                case TelegraphVisualStyle.Frost:
                    return s_Frost;
                case TelegraphVisualStyle.Fire:
                    return s_Fire;
                case TelegraphVisualStyle.Lightning:
                    return s_Lightning;
                case TelegraphVisualStyle.Acid:
                    return s_Acid;
                case TelegraphVisualStyle.Shadow:
                    return s_Shadow;
                case TelegraphVisualStyle.Arcane:
                    return s_Arcane;
                case TelegraphVisualStyle.Mischief:
                    return s_Mischief;
                default:
                    return s_EliteDanger;
            }
        }

        public static int ComputeWarningStage(float remainingSeconds, float durationSeconds)
        {
            if (float.IsNaN(remainingSeconds) || float.IsInfinity(remainingSeconds) || remainingSeconds <= 0f)
                return ActiveWarningStage;
            if (float.IsNaN(durationSeconds) || float.IsInfinity(durationSeconds) || durationSeconds <= 0f)
                return ActiveWarningStage;

            double scaled = (double)ActiveWarningStage * remainingSeconds / durationSeconds;
            if (double.IsNaN(scaled) || double.IsInfinity(scaled) || scaled >= ActiveWarningStage)
                return 0;

            int stage = ActiveWarningStage - (int)Math.Ceiling(scaled);
            return Math.Max(0, Math.Min(ActiveWarningStage - 1, stage));
        }

        public static float ComputeRimWidth(int stage)
        {
            return stage >= ActiveWarningStage
                ? 0.18f
                : 0.13f + Math.Max(0, stage) * 0.014f;
        }

        public static bool ShouldRenderHud(
            bool modEnabled,
            bool hudEnabled,
            bool ummOpened,
            bool inCombat,
            bool loadingInProcess,
            bool loadingScreenActive,
            bool modeAllowed,
            bool isFullScreenUi,
            bool hasActiveEntries)
        {
            return modEnabled
                && hudEnabled
                && !ummOpened
                && inCombat
                && !loadingInProcess
                && !loadingScreenActive
                && modeAllowed
                && !isFullScreenUi
                && hasActiveEntries;
        }

        public static float SanitizeSavedCoordinate(float value, float defaultValue, float maxAllowed)
        {
            if (float.IsNaN(value) || float.IsInfinity(value))
                return defaultValue;
            if (float.IsNaN(maxAllowed) || float.IsInfinity(maxAllowed) || maxAllowed < 0f)
                return defaultValue;

            if (value >= 0f && value <= maxAllowed)
                return value == 0f ? 0f : value;

            return defaultValue;
        }

        public static (float X, float Y) ClampToViewport(
            float x,
            float y,
            float panelWidth,
            float panelHeight,
            float screenWidth,
            float screenHeight)
        {
            float safeScreenW = IsValidPositive(screenWidth) ? screenWidth : 1920f;
            float safeScreenH = IsValidPositive(screenHeight) ? screenHeight : 1080f;
            float safePanelW = IsValidPositive(panelWidth) ? panelWidth : DefaultWidth;
            float safePanelH = IsValidPositive(panelHeight) ? panelHeight : CollapsedHeight;

            float safeX = IsValidFinite(x) ? x : DefaultPosX;
            float safeY = IsValidFinite(y) ? y : DefaultPosY;

            float maxX = Math.Max(0f, safeScreenW - safePanelW);
            float maxY = Math.Max(0f, safeScreenH - safePanelH);

            float clampedX = Math.Max(0f, Math.Min(maxX, safeX));
            float clampedY = Math.Max(0f, Math.Min(maxY, safeY));
            return (clampedX, clampedY);
        }

        public static string TruncateText(string text, int maxLength)
        {
            if (string.IsNullOrWhiteSpace(text) || maxLength <= 0)
                return string.Empty;

            string trimmed = text.Trim();
            if (trimmed.Length <= maxLength)
                return trimmed;

            if (maxLength <= 3)
                return trimmed.Substring(0, maxLength);

            return trimmed.Substring(0, maxLength - 1) + "\u2026";
        }

        public static string FormatTimingBadge(
            bool isTurnBased,
            bool resolvesOnRoundStart,
            float remainingSeconds,
            bool zh)
        {
            if (isTurnBased)
            {
                return resolvesOnRoundStart
                    ? (zh ? "下轮引燃" : "Next Round")
                    : (zh ? "下回合" : "Next Turn");
            }

            float safe = (!float.IsNaN(remainingSeconds) && !float.IsInfinity(remainingSeconds) && remainingSeconds > 0f)
                ? remainingSeconds
                : 0f;
            return FormattableString.Invariant($"{safe:F1}s");
        }

        public static CombatHudSnapshot BuildSnapshot(
            IReadOnlyList<CombatHudEntry> rawEntries,
            bool isTurnBased,
            int maxEntries = MaxVisibleEntries)
        {
            if (rawEntries == null || rawEntries.Count == 0)
                return new CombatHudSnapshot(isTurnBased, 0, Array.Empty<CombatHudEntry>());

            var filtered = new List<CombatHudEntry>(rawEntries.Count);
            for (int i = 0; i < rawEntries.Count; i++)
            {
                var entry = rawEntries[i];
                if (string.IsNullOrWhiteSpace(entry.Title))
                    continue;

                float safeUrgency = IsValidFinite(entry.UrgencyScore) ? entry.UrgencyScore : 0f;
                string title = TruncateText(entry.Title, MaxTitleLength);
                string hint = TruncateText(entry.CounterplayHint, MaxHintLength);
                string badge = string.IsNullOrWhiteSpace(entry.TimingBadge) ? string.Empty : entry.TimingBadge.Trim();
                string accent = string.IsNullOrWhiteSpace(entry.AccentHex)
                    ? GetPalette(entry.Style).HudHexColor
                    : entry.AccentHex.Trim();

                filtered.Add(new CombatHudEntry(
                    entry.Category,
                    entry.Style,
                    title,
                    hint,
                    badge,
                    safeUrgency,
                    accent));
            }

            if (filtered.Count == 0)
                return new CombatHudSnapshot(isTurnBased, 0, Array.Empty<CombatHudEntry>());

            filtered.Sort(CompareEntries);

            int cap = Math.Max(1, Math.Min(MaxVisibleEntries, maxEntries));
            int totalCount = filtered.Count;
            if (totalCount <= cap)
                return new CombatHudSnapshot(isTurnBased, totalCount, filtered);

            var visible = new CombatHudEntry[cap];
            for (int i = 0; i < cap; i++)
                visible[i] = filtered[i];

            return new CombatHudSnapshot(isTurnBased, totalCount, visible);
        }

        private static int CompareEntries(CombatHudEntry a, CombatHudEntry b)
        {
            int catCmp = ((int)a.Category).CompareTo((int)b.Category);
            if (catCmp != 0)
                return catCmp;

            int urgencyCmp = b.UrgencyScore.CompareTo(a.UrgencyScore);
            if (urgencyCmp != 0)
                return urgencyCmp;

            return StringComparer.Ordinal.Compare(a.Title, b.Title);
        }

        private static bool IsValidFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }

        private static bool IsValidPositive(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value) && value > 0f;
        }
    }
}
