using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using WrathEnemyEvolution.Core;
using Xunit;

namespace WrathEnemyEvolution.Tests
{
    public sealed class CombatHudPolicyTests
    {
        private static readonly Regex HexColorPattern = new Regex("^#[0-9A-Fa-f]{6}$", RegexOptions.Compiled);

        private static void AssertValidRgbChannel(float channel, string label)
        {
            Assert.False(float.IsNaN(channel), $"{label} must not be NaN.");
            Assert.False(float.IsInfinity(channel), $"{label} must not be Infinity.");
            Assert.InRange(channel, 0f, 1f);
        }

        private static void AssertValidPalette(TelegraphPalette palette)
        {
            AssertValidRgbChannel(palette.StartR, $"{palette.Style}.StartR");
            AssertValidRgbChannel(palette.StartG, $"{palette.Style}.StartG");
            AssertValidRgbChannel(palette.StartB, $"{palette.Style}.StartB");
            AssertValidRgbChannel(palette.EndR, $"{palette.Style}.EndR");
            AssertValidRgbChannel(palette.EndG, $"{palette.Style}.EndG");
            AssertValidRgbChannel(palette.EndB, $"{palette.Style}.EndB");
            AssertValidRgbChannel(palette.ActiveR, $"{palette.Style}.ActiveR");
            AssertValidRgbChannel(palette.ActiveG, $"{palette.Style}.ActiveG");
            AssertValidRgbChannel(palette.ActiveB, $"{palette.Style}.ActiveB");

            Assert.True(palette.StartR + palette.StartG + palette.StartB > 0f, $"{palette.Style} Start color must not be pure black.");
            Assert.True(palette.EndR + palette.EndG + palette.EndB > 0f, $"{palette.Style} End color must not be pure black.");
            Assert.True(palette.ActiveR + palette.ActiveG + palette.ActiveB > 0f, $"{palette.Style} Active color must not be pure black.");

            Assert.NotNull(palette.HudHexColor);
            Assert.Equal(7, palette.HudHexColor.Length);
            Assert.Matches(HexColorPattern, palette.HudHexColor);
        }

        // =====================================================================
        // 1. Constants & Enum Ordinals
        // =====================================================================

        [Fact]
        public void ConstantsAndEnumOrdinals_MatchSpecSection83()
        {
            Assert.Equal(24f, CombatHudPolicy.DefaultPosX);
            Assert.Equal(120f, CombatHudPolicy.DefaultPosY);
            Assert.Equal(0f, CombatHudPolicy.MinPosX);
            Assert.Equal(7680f, CombatHudPolicy.MaxPosX);
            Assert.Equal(0f, CombatHudPolicy.MinPosY);
            Assert.Equal(4320f, CombatHudPolicy.MaxPosY);
            Assert.Equal(340f, CombatHudPolicy.DefaultWidth);
            Assert.Equal(220f, CombatHudPolicy.CollapsedWidth);
            Assert.Equal(32f, CombatHudPolicy.CollapsedHeight);
            Assert.Equal(6, CombatHudPolicy.MaxVisibleEntries);
            Assert.Equal(42, CombatHudPolicy.MaxTitleLength);
            Assert.Equal(68, CombatHudPolicy.MaxHintLength);
            Assert.Equal(10, CombatHudPolicy.ActiveWarningStage);

            Assert.Equal(0, (int)TelegraphVisualStyle.EliteDanger);
            Assert.Equal(1, (int)TelegraphVisualStyle.EmberBurn);
            Assert.Equal(2, (int)TelegraphVisualStyle.Frost);
            Assert.Equal(3, (int)TelegraphVisualStyle.Fire);
            Assert.Equal(4, (int)TelegraphVisualStyle.Lightning);
            Assert.Equal(5, (int)TelegraphVisualStyle.Acid);
            Assert.Equal(6, (int)TelegraphVisualStyle.Shadow);
            Assert.Equal(7, (int)TelegraphVisualStyle.Arcane);
            Assert.Equal(8, (int)TelegraphVisualStyle.Mischief);

            Assert.Equal(0, (int)CombatHudCategory.BossTelegraph);
            Assert.Equal(1, (int)CombatHudCategory.PlayfulDarknessHunt);
            Assert.Equal(2, (int)CombatHudCategory.EliteTelegraph);
            Assert.Equal(3, (int)CombatHudCategory.BossCounterWindow);
            Assert.Equal(4, (int)CombatHudCategory.SquadFormation);
            Assert.Equal(5, (int)CombatHudCategory.PayoffMomentum);
        }

        // =====================================================================
        // 2. Telegraph Visual Styles & Palettes
        // =====================================================================

        [Theory]
        [InlineData(BossActionEffectKind.FrostTideTelegraph, null, TelegraphVisualStyle.Frost)]
        [InlineData(BossActionEffectKind.FrostTideTelegraph, 0, TelegraphVisualStyle.Frost)]
        [InlineData(BossActionEffectKind.Hellfire, null, TelegraphVisualStyle.Fire)]
        [InlineData(BossActionEffectKind.Hellfire, 1, TelegraphVisualStyle.Fire)]
        [InlineData(BossActionEffectKind.Storm, null, TelegraphVisualStyle.Lightning)]
        [InlineData(BossActionEffectKind.ArcaneCoreChargeShield, null, TelegraphVisualStyle.Lightning)]
        [InlineData(BossActionEffectKind.Swarm, null, TelegraphVisualStyle.Acid)]
        [InlineData(BossActionEffectKind.DevourMawTelegraph, null, TelegraphVisualStyle.Shadow)]
        [InlineData(BossActionEffectKind.ShadowBreath, null, TelegraphVisualStyle.Shadow)]
        [InlineData(BossActionEffectKind.SoulDrain, null, TelegraphVisualStyle.Shadow)]
        [InlineData(BossActionEffectKind.Labyrinth, null, TelegraphVisualStyle.Arcane)]
        [InlineData(BossActionEffectKind.Rift, null, TelegraphVisualStyle.Arcane)]
        [InlineData(BossActionEffectKind.RuneSeal, null, TelegraphVisualStyle.Arcane)]
        [InlineData(BossActionEffectKind.Mirage, null, TelegraphVisualStyle.Arcane)]
        // FinalTide energy routing (0=Fire, 1=Cold, 3=Electricity, else Arcane)
        [InlineData(BossActionEffectKind.FinalTide, 1, TelegraphVisualStyle.Frost)]
        [InlineData(BossActionEffectKind.FinalTide, 0, TelegraphVisualStyle.Fire)]
        [InlineData(BossActionEffectKind.FinalTide, 3, TelegraphVisualStyle.Lightning)]
        [InlineData(BossActionEffectKind.FinalTide, null, TelegraphVisualStyle.Arcane)]
        [InlineData(BossActionEffectKind.FinalTide, 2, TelegraphVisualStyle.Arcane)]
        [InlineData(BossActionEffectKind.FinalTide, 4, TelegraphVisualStyle.Arcane)]
        [InlineData(BossActionEffectKind.FinalTide, -1, TelegraphVisualStyle.Arcane)]
        [InlineData(BossActionEffectKind.FinalTide, 99, TelegraphVisualStyle.Arcane)]
        // Mischief energy routing (0=Fire, 1=Cold, 3=Electricity, Sonic/null/unknown -> Mischief)
        [InlineData(BossActionEffectKind.Mischief, 0, TelegraphVisualStyle.Fire)]
        [InlineData(BossActionEffectKind.Mischief, 1, TelegraphVisualStyle.Frost)]
        [InlineData(BossActionEffectKind.Mischief, 3, TelegraphVisualStyle.Lightning)]
        [InlineData(BossActionEffectKind.Mischief, 4, TelegraphVisualStyle.Mischief)]
        [InlineData(BossActionEffectKind.Mischief, 2, TelegraphVisualStyle.Mischief)]
        [InlineData(BossActionEffectKind.Mischief, null, TelegraphVisualStyle.Mischief)]
        [InlineData(BossActionEffectKind.Mischief, -1, TelegraphVisualStyle.Mischief)]
        [InlineData(BossActionEffectKind.Mischief, 99, TelegraphVisualStyle.Mischief)]
        // Non-telegraph / fallback effects -> EliteDanger
        [InlineData(BossActionEffectKind.None, null, TelegraphVisualStyle.EliteDanger)]
        [InlineData(BossActionEffectKind.ShadowHuntPounce, null, TelegraphVisualStyle.EliteDanger)]
        [InlineData(BossActionEffectKind.FallenOathSurge, null, TelegraphVisualStyle.EliteDanger)]
        [InlineData(BossActionEffectKind.AbyssalDespairSurge, null, TelegraphVisualStyle.EliteDanger)]
        [InlineData(BossActionEffectKind.WarCry, null, TelegraphVisualStyle.EliteDanger)]
        [InlineData((BossActionEffectKind)999, null, TelegraphVisualStyle.EliteDanger)]
        public void ResolveBossStyle_MatchesExhaustiveEffectKindMapping(
            BossActionEffectKind effectKind,
            int? energyType,
            TelegraphVisualStyle expected)
        {
            Assert.Equal(expected, CombatHudPolicy.ResolveBossStyle(effectKind, energyType));
        }

        [Fact]
        public void ResolveBossStyle_CoversEveryDefinedBossActionEffectKindEnumValue()
        {
            var allKinds = (BossActionEffectKind[])Enum.GetValues(typeof(BossActionEffectKind));
            Assert.True(allKinds.Length >= 19);

            foreach (var kind in allKinds)
            {
                TelegraphVisualStyle style = CombatHudPolicy.ResolveBossStyle(kind);
                Assert.True(Enum.IsDefined(typeof(TelegraphVisualStyle), style), $"Invalid style for {kind}: {style}");
            }
        }

        [Fact]
        public void ResolveEliteStyle_MapsTrampleAndDeathEmbers()
        {
            Assert.Equal(TelegraphVisualStyle.EliteDanger, CombatHudPolicy.ResolveEliteStyle(isTrample: true));
            Assert.Equal(TelegraphVisualStyle.EmberBurn, CombatHudPolicy.ResolveEliteStyle(isTrample: false));
        }

        [Fact]
        public void GetPalette_AllNineStylesHaveValidRgbHexAndDistinctPalettes()
        {
            var allStyles = (TelegraphVisualStyle[])Enum.GetValues(typeof(TelegraphVisualStyle));
            Assert.Equal(9, allStyles.Length);

            var hexColors = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var rgbSignatures = new HashSet<string>(StringComparer.Ordinal);

            foreach (var style in allStyles)
            {
                TelegraphPalette palette = CombatHudPolicy.GetPalette(style);
                Assert.Equal(style, palette.Style);
                AssertValidPalette(palette);

                Assert.True(hexColors.Add(palette.HudHexColor), $"Duplicate HudHexColor for {style}: {palette.HudHexColor}");

                string sig = FormattableString.Invariant(
                    $"{palette.StartR:F3},{palette.StartG:F3},{palette.StartB:F3}|{palette.EndR:F3},{palette.EndG:F3},{palette.EndB:F3}|{palette.ActiveR:F3},{palette.ActiveG:F3},{palette.ActiveB:F3}");
                Assert.True(rgbSignatures.Add(sig), $"Duplicate RGB palette for {style}: {sig}");
            }

            // Unknown enum values never throw and return a valid fallback palette.
            AssertValidPalette(CombatHudPolicy.GetPalette((TelegraphVisualStyle)(-1)));
            AssertValidPalette(CombatHudPolicy.GetPalette((TelegraphVisualStyle)99));
        }

        // =====================================================================
        // 3. Warning Stage & Rim Width Math
        // =====================================================================

        [Theory]
        [InlineData(2.5f, 2.5f, 0)]
        [InlineData(5.0f, 2.5f, 0)] // Remaining > duration clamps to stage 0
        [InlineData(2.25f, 2.5f, 1)]
        [InlineData(1.25f, 2.5f, 5)]
        [InlineData(0.25f, 2.5f, 9)]
        [InlineData(0.01f, 2.5f, 9)]
        [InlineData(0.0f, 2.5f, 10)]
        [InlineData(-0.01f, 2.5f, 10)]
        [InlineData(-100.0f, 2.5f, 10)]
        public void ComputeWarningStage_ExactBoundaryProgression(
            float remainingSeconds,
            float durationSeconds,
            int expectedStage)
        {
            Assert.Equal(expectedStage, CombatHudPolicy.ComputeWarningStage(remainingSeconds, durationSeconds));
        }

        [Theory]
        [InlineData(1.0f)]
        [InlineData(2.5f)]
        [InlineData(6.0f)]
        public void ComputeWarningStage_MonotonicFromStartToActive(float duration)
        {
            int previousStage = CombatHudPolicy.ComputeWarningStage(duration, duration);
            Assert.Equal(0, previousStage);

            var visitedStages = new HashSet<int> { previousStage };
            const int steps = 500;
            for (int i = 1; i <= steps; i++)
            {
                float remaining = duration * (steps - i) / steps;
                int stage = CombatHudPolicy.ComputeWarningStage(remaining, duration);
                Assert.InRange(stage, 0, CombatHudPolicy.ActiveWarningStage);
                Assert.True(stage >= previousStage, $"Stage regressed from {previousStage} to {stage} at remaining={remaining}/{duration}");
                visitedStages.Add(stage);
                previousStage = stage;
            }

            Assert.Equal(CombatHudPolicy.ActiveWarningStage, previousStage);
            for (int s = 0; s <= CombatHudPolicy.ActiveWarningStage; s++)
                Assert.Contains(s, visitedStages);
        }

        [Theory]
        [InlineData(float.NaN, 2.5f, 10)]
        [InlineData(float.PositiveInfinity, 2.5f, 10)]
        [InlineData(float.NegativeInfinity, 2.5f, 10)]
        [InlineData(1.0f, 0.0f, 10)]
        [InlineData(1.0f, -2.5f, 10)]
        [InlineData(1.0f, float.NaN, 10)]
        [InlineData(1.0f, float.PositiveInfinity, 10)]
        [InlineData(1.0f, float.NegativeInfinity, 10)]
        [InlineData(float.NaN, float.NaN, 10)]
        [InlineData(float.MaxValue, 1.0f, 0)] // Huge finite remaining > duration must not overflow int cast
        [InlineData(1e30f, 1e-30f, 0)]        // Ratio 1e60 overflows int32 cast if remaining >= duration isn't guarded
        [InlineData(float.Epsilon, 1000f, 9)] // Subnormal positive remaining underflows ratio to 0 -> clamps to 9, not 10
        public void ComputeWarningStage_AdversarialFloatsNeverThrowAndClampCleanly(
            float remainingSeconds,
            float durationSeconds,
            int expectedStage)
        {
            int stage = CombatHudPolicy.ComputeWarningStage(remainingSeconds, durationSeconds);
            Assert.Equal(expectedStage, stage);
        }

        [Fact]
        public void NegativeZeroFloats_HandledCleanlyByWarningStageAndCoordinateSanitizer()
        {
            float negZero = -0.0f;
            Assert.Equal(CombatHudPolicy.ActiveWarningStage, CombatHudPolicy.ComputeWarningStage(negZero, 2.5f));
            Assert.Equal(CombatHudPolicy.ActiveWarningStage, CombatHudPolicy.ComputeWarningStage(1.0f, negZero));
            Assert.Equal(0f, CombatHudPolicy.SanitizeSavedCoordinate(negZero, 24f, 7680f));
        }

        [Fact]
        public void ComputeRimWidth_MatchesSpecFormulaAndClampsNegativeStages()
        {
            Assert.Equal(0.13f, CombatHudPolicy.ComputeRimWidth(int.MinValue), 4);
            Assert.Equal(0.13f, CombatHudPolicy.ComputeRimWidth(-5), 4);
            Assert.Equal(0.13f, CombatHudPolicy.ComputeRimWidth(0), 4);

            float prev = CombatHudPolicy.ComputeRimWidth(0);
            for (int stage = 1; stage < CombatHudPolicy.ActiveWarningStage; stage++)
            {
                float width = CombatHudPolicy.ComputeRimWidth(stage);
                float expected = 0.13f + stage * 0.014f;
                Assert.Equal(expected, width, 4);
                Assert.True(width > prev, $"Rim width must increase across stage {stage}");
                prev = width;
            }

            Assert.Equal(0.18f, CombatHudPolicy.ComputeRimWidth(CombatHudPolicy.ActiveWarningStage), 4);
            Assert.Equal(0.18f, CombatHudPolicy.ComputeRimWidth(CombatHudPolicy.ActiveWarningStage + 5), 4);
            Assert.Equal(0.18f, CombatHudPolicy.ComputeRimWidth(int.MaxValue), 4);
        }

        // =====================================================================
        // 4. 9-Gate HUD Visibility (Single-Fault + Full 512-Case Truth Table)
        // =====================================================================

        [Fact]
        public void ShouldRenderHud_TrueOnlyWhenAllNineGatesPass()
        {
            Assert.True(CombatHudPolicy.ShouldRenderHud(
                modEnabled: true,
                hudEnabled: true,
                ummOpened: false,
                inCombat: true,
                loadingInProcess: false,
                loadingScreenActive: false,
                modeAllowed: true,
                isFullScreenUi: false,
                hasActiveEntries: true));

            // Flip each of the 9 gates individually -> MUST return false.
            Assert.False(CombatHudPolicy.ShouldRenderHud(false, true, false, true, false, false, true, false, true));
            Assert.False(CombatHudPolicy.ShouldRenderHud(true, false, false, true, false, false, true, false, true));
            Assert.False(CombatHudPolicy.ShouldRenderHud(true, true, true, true, false, false, true, false, true));
            Assert.False(CombatHudPolicy.ShouldRenderHud(true, true, false, false, false, false, true, false, true));
            Assert.False(CombatHudPolicy.ShouldRenderHud(true, true, false, true, true, false, true, false, true));
            Assert.False(CombatHudPolicy.ShouldRenderHud(true, true, false, true, false, true, true, false, true));
            Assert.False(CombatHudPolicy.ShouldRenderHud(true, true, false, true, false, false, false, false, true));
            Assert.False(CombatHudPolicy.ShouldRenderHud(true, true, false, true, false, false, true, true, true));
            Assert.False(CombatHudPolicy.ShouldRenderHud(true, true, false, true, false, false, true, false, false));
        }

        [Fact]
        public void ShouldRenderHud_Exhaustive512StateTruthTable()
        {
            int trueCount = 0;
            for (int mask = 0; mask < (1 << 9); mask++)
            {
                bool modEnabled = (mask & (1 << 0)) != 0;
                bool hudEnabled = (mask & (1 << 1)) != 0;
                bool ummOpened = (mask & (1 << 2)) != 0;
                bool inCombat = (mask & (1 << 3)) != 0;
                bool loadingInProcess = (mask & (1 << 4)) != 0;
                bool loadingScreenActive = (mask & (1 << 5)) != 0;
                bool modeAllowed = (mask & (1 << 6)) != 0;
                bool isFullScreenUi = (mask & (1 << 7)) != 0;
                bool hasActiveEntries = (mask & (1 << 8)) != 0;

                bool expected = modEnabled && hudEnabled && !ummOpened && inCombat
                    && !loadingInProcess && !loadingScreenActive && modeAllowed
                    && !isFullScreenUi && hasActiveEntries;

                bool actual = CombatHudPolicy.ShouldRenderHud(
                    modEnabled, hudEnabled, ummOpened, inCombat,
                    loadingInProcess, loadingScreenActive, modeAllowed,
                    isFullScreenUi, hasActiveEntries);

                Assert.Equal(expected, actual);
                if (actual) trueCount++;
            }

            Assert.Equal(1, trueCount);
        }

        // =====================================================================
        // 5. Coordinate Sanitization & Viewport Clamping
        // =====================================================================

        [Theory]
        [InlineData(0f, 24f, 7680f, 0f)]
        [InlineData(24f, 24f, 7680f, 24f)]
        [InlineData(7680f, 24f, 7680f, 7680f)]
        [InlineData(-0.001f, 24f, 7680f, 24f)]
        [InlineData(-500f, 24f, 7680f, 24f)]
        [InlineData(7680.01f, 24f, 7680f, 24f)]
        [InlineData(float.NaN, 24f, 7680f, 24f)]
        [InlineData(float.PositiveInfinity, 24f, 7680f, 24f)]
        [InlineData(float.NegativeInfinity, 24f, 7680f, 24f)]
        [InlineData(float.MaxValue, 120f, 4320f, 120f)]
        [InlineData(float.MinValue, 120f, 4320f, 120f)]
        [InlineData(50f, 120f, -10f, 120f)]
        [InlineData(50f, 120f, float.NaN, 120f)]
        [InlineData(float.PositiveInfinity, 24f, float.PositiveInfinity, 24f)]
        public void SanitizeSavedCoordinate_RejectsInvalidAndPreservesBoundaries(
            float value,
            float defaultValue,
            float maxAllowed,
            float expected)
        {
            Assert.Equal(expected, CombatHudPolicy.SanitizeSavedCoordinate(value, defaultValue, maxAllowed));
        }

        [Theory]
        // Standard resolutions: 1920x1080, 1280x720, 3840x2160
        [InlineData(24f, 120f, 340f, 200f, 1920f, 1080f, 24f, 120f)]
        [InlineData(5000f, 5000f, 340f, 200f, 1920f, 1080f, 1580f, 880f)]
        [InlineData(-50f, -20f, 340f, 200f, 1920f, 1080f, 0f, 0f)]
        [InlineData(2000f, 1000f, 340f, 180f, 1280f, 720f, 940f, 540f)]
        [InlineData(3700f, 2100f, 340f, 200f, 3840f, 2160f, 3500f, 1960f)]
        // Tiny viewport smaller than panel -> never negative
        [InlineData(500f, 500f, 340f, 200f, 200f, 100f, 0f, 0f)]
        // Invalid screen sizes -> fallback to 1920x1080
        [InlineData(2000f, 2000f, 340f, 200f, 0f, 0f, 1580f, 880f)]
        [InlineData(2000f, 2000f, 340f, 200f, -1920f, -1080f, 1580f, 880f)]
        [InlineData(2000f, 2000f, 340f, 200f, float.NaN, float.PositiveInfinity, 1580f, 880f)]
        // Invalid panel sizes -> fallback to DefaultWidth (340) x CollapsedHeight (32)
        [InlineData(2000f, 2000f, 0f, -5f, 1920f, 1080f, 1580f, 1048f)]
        [InlineData(2000f, 2000f, float.NaN, float.NegativeInfinity, 1920f, 1080f, 1580f, 1048f)]
        // Invalid coordinates -> fallback to DefaultPosX (24) / DefaultPosY (120), then clamped to viewport
        [InlineData(float.NaN, float.PositiveInfinity, 340f, 200f, 1920f, 1080f, 24f, 120f)]
        [InlineData(float.NegativeInfinity, float.NaN, 340f, 200f, 1920f, 1080f, 24f, 120f)]
        [InlineData(float.NaN, float.NaN, 10f, 32f, 20f, 100f, 10f, 68f)]
        public void ClampToViewport_HandlesResolutionsTinyScreensAndDegenerateFloats(
            float x,
            float y,
            float panelWidth,
            float panelHeight,
            float screenWidth,
            float screenHeight,
            float expectedX,
            float expectedY)
        {
            var (clampedX, clampedY) = CombatHudPolicy.ClampToViewport(
                x, y, panelWidth, panelHeight, screenWidth, screenHeight);

            Assert.Equal(expectedX, clampedX, 3);
            Assert.Equal(expectedY, clampedY, 3);
        }

        [Fact]
        public void ClampToViewport_PropertyTestNeverProducesNegativeOrNonFiniteCoordinates()
        {
            float[] weird =
            {
                float.NaN, float.PositiveInfinity, float.NegativeInfinity,
                -10000f, -1f, 0f, 1f, 50f, 340f, 1280f, 1920f, 3840f, 99999f
            };

            var rng = new Random(7070);
            for (int i = 0; i < 300; i++)
            {
                float x = weird[rng.Next(weird.Length)];
                float y = weird[rng.Next(weird.Length)];
                float pw = weird[rng.Next(weird.Length)];
                float ph = weird[rng.Next(weird.Length)];
                float sw = weird[rng.Next(weird.Length)];
                float sh = weird[rng.Next(weird.Length)];

                var (cx, cy) = CombatHudPolicy.ClampToViewport(x, y, pw, ph, sw, sh);

                Assert.False(float.IsNaN(cx) || float.IsInfinity(cx));
                Assert.False(float.IsNaN(cy) || float.IsInfinity(cy));
                Assert.True(cx >= 0f);
                Assert.True(cy >= 0f);
            }
        }

        // =====================================================================
        // 6. Text Truncation & Timing Badges
        // =====================================================================

        [Theory]
        [InlineData(null, 10, "")]
        [InlineData("", 10, "")]
        [InlineData("   \t\r\n  ", 10, "")]
        [InlineData("hello", 0, "")]
        [InlineData("hello", -5, "")]
        [InlineData("  hello  ", 5, "hello")]
        [InlineData("hello", 10, "hello")]
        [InlineData("ABCDEF", 1, "A")]
        [InlineData("ABCDEF", 2, "AB")]
        [InlineData("ABCDEF", 3, "ABC")]
        [InlineData("ABC", 3, "ABC")]
        [InlineData("ABCD", 4, "ABCD")]
        [InlineData("ABCDE", 4, "ABC\u2026")]
        [InlineData("  ABCDEFGH  ", 6, "ABCDE\u2026")]
        [InlineData("极寒潮汐预警提示信息", 6, "极寒潮汐预\u2026")]
        public void TruncateText_HandlesBoundariesWhitespaceTinyLengthsAndUnicode(
            string text,
            int maxLength,
            string expected)
        {
            string actual = CombatHudPolicy.TruncateText(text, maxLength);
            Assert.Equal(expected, actual);
            if (maxLength > 0)
                Assert.True(actual.Length <= maxLength);
        }

        [Theory]
        [InlineData(true, false, 2.5f, false, "Next Turn")]
        [InlineData(true, false, float.NaN, true, "下回合")]
        [InlineData(true, true, 0f, false, "Next Round")]
        [InlineData(true, true, -9f, true, "下轮引燃")]
        [InlineData(false, false, 2.5f, false, "2.5s")]
        [InlineData(false, true, 2.5f, true, "2.5s")]
        [InlineData(false, false, 0f, false, "0.0s")]
        [InlineData(false, false, 12.34f, false, "12.3s")]
        [InlineData(false, false, -0.5f, false, "0.0s")]
        [InlineData(false, false, float.NaN, false, "0.0s")]
        [InlineData(false, false, float.PositiveInfinity, false, "0.0s")]
        [InlineData(false, false, float.NegativeInfinity, true, "0.0s")]
        public void FormatTimingBadge_MatchesBilingualTurnBasedAndRtwpContracts(
            bool isTurnBased,
            bool resolvesOnRoundStart,
            float remainingSeconds,
            bool zh,
            string expected)
        {
            Assert.Equal(
                expected,
                CombatHudPolicy.FormatTimingBadge(isTurnBased, resolvesOnRoundStart, remainingSeconds, zh));
        }

        [Fact]
        public void FormatTimingBadge_UsesInvariantDecimalSeparatorUnderCommaLocale()
        {
            CultureInfo original = CultureInfo.CurrentCulture;
            try
            {
                CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");
                Assert.Equal("2.5s", CombatHudPolicy.FormatTimingBadge(false, false, 2.5f, zh: false));
                Assert.Equal("0.0s", CombatHudPolicy.FormatTimingBadge(false, false, float.NaN, zh: true));
            }
            finally
            {
                CultureInfo.CurrentCulture = original;
            }
        }

        // =====================================================================
        // 7. Snapshot Builder (Filtering, Sorting, Truncation, Hex, Overflow)
        // =====================================================================

        [Fact]
        public void BuildSnapshot_NullEmptyOrAllBlankTitlesReturnsHiddenEmptySnapshot()
        {
            CombatHudSnapshot fromNull = CombatHudPolicy.BuildSnapshot(null, isTurnBased: true);
            Assert.False(fromNull.Visible);
            Assert.True(fromNull.IsTurnBased);
            Assert.Equal(0, fromNull.TotalEntryCount);
            Assert.Equal(0, fromNull.HiddenOverflowCount);
            Assert.Empty(fromNull.Entries);

            CombatHudSnapshot fromEmpty = CombatHudPolicy.BuildSnapshot(Array.Empty<CombatHudEntry>(), isTurnBased: false);
            Assert.False(fromEmpty.Visible);
            Assert.False(fromEmpty.IsTurnBased);
            Assert.Equal(0, fromEmpty.TotalEntryCount);
            Assert.Equal(0, fromEmpty.HiddenOverflowCount);
            Assert.Empty(fromEmpty.Entries);

            var blanks = new[]
            {
                new CombatHudEntry(CombatHudCategory.BossTelegraph, TelegraphVisualStyle.Frost, null, "hint", "Next Turn", 10f),
                new CombatHudEntry(CombatHudCategory.EliteTelegraph, TelegraphVisualStyle.EliteDanger, "", "hint", "2.0s", 5f),
                new CombatHudEntry(CombatHudCategory.PayoffMomentum, TelegraphVisualStyle.Lightning, "   \t  ", "hint", "6.0s", 1f)
            };
            CombatHudSnapshot fromBlanks = CombatHudPolicy.BuildSnapshot(blanks, isTurnBased: true);
            Assert.False(fromBlanks.Visible);
            Assert.Equal(0, fromBlanks.TotalEntryCount);
            Assert.Equal(0, fromBlanks.HiddenOverflowCount);
            Assert.Empty(fromBlanks.Entries);
        }

        [Fact]
        public void BuildSnapshot_SortsByCategoryThenUrgencyDescendingThenOrdinalTitle()
        {
            var raw = new[]
            {
                // Reverse priority categories with inverted urgencies to prove Category dominates UrgencyScore
                new CombatHudEntry(CombatHudCategory.PayoffMomentum, TelegraphVisualStyle.Lightning, "Payoff", "h", "5.0s", 999f),
                new CombatHudEntry(CombatHudCategory.SquadFormation, TelegraphVisualStyle.Arcane, "Squad", "h", "Active", 500f),
                new CombatHudEntry(CombatHudCategory.BossCounterWindow, TelegraphVisualStyle.Frost, "Counter", "h", "10.0s", 400f),
                new CombatHudEntry(CombatHudCategory.EliteTelegraph, TelegraphVisualStyle.EliteDanger, "Elite", "h", "1.5s", 300f),
                new CombatHudEntry(CombatHudCategory.PlayfulDarknessHunt, TelegraphVisualStyle.Shadow, "Hunt", "h", "Next Turn", 200f),
                new CombatHudEntry(CombatHudCategory.BossTelegraph, TelegraphVisualStyle.Fire, "Boss", "h", "2.5s", 1f)
            };

            CombatHudSnapshot snap = CombatHudPolicy.BuildSnapshot(raw, isTurnBased: false);

            Assert.True(snap.Visible);
            Assert.Equal(6, snap.TotalEntryCount);
            Assert.Equal(0, snap.HiddenOverflowCount);
            Assert.Equal(
                new[]
                {
                    CombatHudCategory.BossTelegraph,
                    CombatHudCategory.PlayfulDarknessHunt,
                    CombatHudCategory.EliteTelegraph,
                    CombatHudCategory.BossCounterWindow,
                    CombatHudCategory.SquadFormation,
                    CombatHudCategory.PayoffMomentum
                },
                snap.Entries.Select(e => e.Category).ToArray());
        }

        [Fact]
        public void BuildSnapshot_SanitizesNonFiniteUrgencyAndTieBreaksOrdinal()
        {
            // All in same category:
            // High(10f) > Mid(2f) > Zero-tier (NaN, +Inf, -Inf, 0f sorted Ordinal by Title) > Neg(-3f)
            var raw = new[]
            {
                new CombatHudEntry(CombatHudCategory.EliteTelegraph, TelegraphVisualStyle.EliteDanger, "neg", "h", "1.0s", -3f),
                new CombatHudEntry(CombatHudCategory.EliteTelegraph, TelegraphVisualStyle.EliteDanger, "zebra", "h", "1.0s", float.PositiveInfinity),
                new CombatHudEntry(CombatHudCategory.EliteTelegraph, TelegraphVisualStyle.EliteDanger, "Alpha", "h", "1.0s", float.NaN),
                new CombatHudEntry(CombatHudCategory.EliteTelegraph, TelegraphVisualStyle.EliteDanger, "alpha", "h", "1.0s", 0f),
                new CombatHudEntry(CombatHudCategory.EliteTelegraph, TelegraphVisualStyle.EliteDanger, "Beta", "h", "1.0s", float.NegativeInfinity),
                new CombatHudEntry(CombatHudCategory.EliteTelegraph, TelegraphVisualStyle.EliteDanger, "High", "h", "1.0s", 10f)
            };

            CombatHudSnapshot snap = CombatHudPolicy.BuildSnapshot(raw, isTurnBased: false, maxEntries: 6);

            Assert.Equal(6, snap.Entries.Count);
            // Ordinal order for 0-urgency ties: "Alpha" (65) < "Beta" (66) < "alpha" (97) < "zebra" (122)
            Assert.Equal(
                new[] { "High", "Alpha", "Beta", "alpha", "zebra", "neg" },
                snap.Entries.Select(e => e.Title).ToArray());

            // Non-finite urgencies must be sanitized to 0f on output entries.
            Assert.Equal(0f, snap.Entries[1].UrgencyScore);
            Assert.Equal(0f, snap.Entries[2].UrgencyScore);
            Assert.Equal(0f, snap.Entries[3].UrgencyScore);
            Assert.Equal(0f, snap.Entries[4].UrgencyScore);
        }

        [Fact]
        public void BuildSnapshot_TruncatesOverlongStringsAndPopulatesDefaultAccentHex()
        {
            string longTitle = new string('T', CombatHudPolicy.MaxTitleLength + 15);
            string longHint = new string('H', CombatHudPolicy.MaxHintLength + 25);

            var raw = new[]
            {
                new CombatHudEntry(
                    CombatHudCategory.BossTelegraph,
                    TelegraphVisualStyle.Frost,
                    longTitle,
                    longHint,
                    "Next Turn",
                    10f,
                    accentHex: null),
                new CombatHudEntry(
                    CombatHudCategory.EliteTelegraph,
                    TelegraphVisualStyle.EmberBurn,
                    "Embers",
                    "   ",
                    "Next Round",
                    5f,
                    accentHex: "   "),
                new CombatHudEntry(
                    CombatHudCategory.PayoffMomentum,
                    TelegraphVisualStyle.Arcane,
                    "Momentum",
                    "Bonus damage active",
                    "6.0s",
                    2f,
                    accentHex: "#12AB34")
            };

            CombatHudSnapshot snap = CombatHudPolicy.BuildSnapshot(raw, isTurnBased: true);

            Assert.Equal(3, snap.Entries.Count);

            var first = snap.Entries[0];
            Assert.Equal(CombatHudPolicy.MaxTitleLength, first.Title.Length);
            Assert.EndsWith("\u2026", first.Title);
            Assert.Equal(CombatHudPolicy.MaxHintLength, first.CounterplayHint.Length);
            Assert.EndsWith("\u2026", first.CounterplayHint);
            Assert.Equal(CombatHudPolicy.GetPalette(TelegraphVisualStyle.Frost).HudHexColor, first.AccentHex);

            var second = snap.Entries[1];
            Assert.Equal("Embers", second.Title);
            Assert.Equal(string.Empty, second.CounterplayHint);
            Assert.Equal(CombatHudPolicy.GetPalette(TelegraphVisualStyle.EmberBurn).HudHexColor, second.AccentHex);

            var third = snap.Entries[2];
            Assert.Equal("#12AB34", third.AccentHex);
        }

        [Fact]
        public void BuildSnapshot_OverflowCappingAndCustomMaxEntriesClamping()
        {
            var raw = new List<CombatHudEntry>();
            for (int i = 0; i < 10; i++)
            {
                raw.Add(new CombatHudEntry(
                    CombatHudCategory.BossTelegraph,
                    TelegraphVisualStyle.Fire,
                    $"Entry-{i:D2}",
                    "Dodge fire",
                    "2.0s",
                    urgencyScore: i));
            }
            // Also inject 2 blank entries to ensure they do NOT inflate TotalEntryCount or HiddenOverflowCount.
            raw.Add(new CombatHudEntry(CombatHudCategory.BossTelegraph, TelegraphVisualStyle.Fire, "", "x", "1s", 999f));
            raw.Add(new CombatHudEntry(CombatHudCategory.BossTelegraph, TelegraphVisualStyle.Fire, "  ", "x", "1s", 999f));

            // Default cap (MaxVisibleEntries == 6)
            CombatHudSnapshot defaultCap = CombatHudPolicy.BuildSnapshot(raw, isTurnBased: false);
            Assert.True(defaultCap.Visible);
            Assert.Equal(6, defaultCap.Entries.Count);
            Assert.Equal(10, defaultCap.TotalEntryCount);
            Assert.Equal(4, defaultCap.HiddenOverflowCount);
            Assert.Equal(
                new[] { "Entry-09", "Entry-08", "Entry-07", "Entry-06", "Entry-05", "Entry-04" },
                defaultCap.Entries.Select(e => e.Title).ToArray());

            // maxEntries <= 0 clamps to 1
            CombatHudSnapshot minCapZero = CombatHudPolicy.BuildSnapshot(raw, isTurnBased: true, maxEntries: 0);
            Assert.Single(minCapZero.Entries);
            Assert.Equal("Entry-09", minCapZero.Entries[0].Title);
            Assert.Equal(10, minCapZero.TotalEntryCount);
            Assert.Equal(9, minCapZero.HiddenOverflowCount);

            CombatHudSnapshot minCapNeg = CombatHudPolicy.BuildSnapshot(raw, isTurnBased: true, maxEntries: -20);
            Assert.Single(minCapNeg.Entries);
            Assert.Equal(9, minCapNeg.HiddenOverflowCount);

            // maxEntries > MaxVisibleEntries clamps to MaxVisibleEntries (6)
            CombatHudSnapshot maxCapHuge = CombatHudPolicy.BuildSnapshot(raw, isTurnBased: false, maxEntries: 99);
            Assert.Equal(CombatHudPolicy.MaxVisibleEntries, maxCapHuge.Entries.Count);
            Assert.Equal(10, maxCapHuge.TotalEntryCount);
            Assert.Equal(4, maxCapHuge.HiddenOverflowCount);

            // Custom mid cap (3)
            CombatHudSnapshot midCap = CombatHudPolicy.BuildSnapshot(raw, isTurnBased: false, maxEntries: 3);
            Assert.Equal(3, midCap.Entries.Count);
            Assert.Equal(10, midCap.TotalEntryCount);
            Assert.Equal(7, midCap.HiddenOverflowCount);
        }

        [Fact]
        public void CombatHudSnapshot_HiddenOverflowCountNeverNegative()
        {
            var entries = new[]
            {
                new CombatHudEntry(CombatHudCategory.BossTelegraph, TelegraphVisualStyle.Fire, "A", "h", "1.0s", 1f),
                new CombatHudEntry(CombatHudCategory.BossTelegraph, TelegraphVisualStyle.Frost, "B", "h", "2.0s", 2f)
            };

            var snap = new CombatHudSnapshot(isTurnBased: false, totalEntryCount: 1, entries: entries);
            Assert.True(snap.Visible);
            Assert.Equal(0, snap.HiddenOverflowCount);
        }

        [Fact]
        public void BuildSnapshot_IsolatedFromCallerListMutationAndHandlesNullBadgeOrUnknownStyle()
        {
            var mutableInput = new List<CombatHudEntry>
            {
                new CombatHudEntry(
                    CombatHudCategory.BossTelegraph,
                    (TelegraphVisualStyle)99,
                    "Unknown Style Boss",
                    null,
                    timingBadge: null,
                    urgencyScore: 5f,
                    accentHex: null)
            };

            CombatHudSnapshot snap = CombatHudPolicy.BuildSnapshot(mutableInput, isTurnBased: true);

            // Mutating caller list must NOT affect the returned snapshot.
            mutableInput.Clear();

            Assert.True(snap.Visible);
            Assert.Single(snap.Entries);
            Assert.Equal("Unknown Style Boss", snap.Entries[0].Title);
            Assert.Matches(HexColorPattern, snap.Entries[0].AccentHex);
        }

        [Fact]
        public void BuildSnapshot_RandomizedStressTestPreservesOrderingAndBounds()
        {
            var rng = new Random(20260700);
            var categories = (CombatHudCategory[])Enum.GetValues(typeof(CombatHudCategory));
            var styles = (TelegraphVisualStyle[])Enum.GetValues(typeof(TelegraphVisualStyle));
            float[] specialUrgencies = { float.NaN, float.PositiveInfinity, float.NegativeInfinity, -10f, 0f, 1.5f, 50f };

            for (int trial = 0; trial < 25; trial++)
            {
                int count = rng.Next(0, 25);
                var raw = new List<CombatHudEntry>(count);
                for (int i = 0; i < count; i++)
                {
                    string title = rng.Next(6) == 0
                        ? "   "
                        : $"Unit-{rng.Next(5)}-" + new string('X', rng.Next(1, 70));
                    string hint = rng.Next(4) == 0 ? null : new string('Y', rng.Next(0, 100));
                    float urgency = rng.Next(3) == 0
                        ? specialUrgencies[rng.Next(specialUrgencies.Length)]
                        : (float)(rng.NextDouble() * 100.0 - 20.0);

                    raw.Add(new CombatHudEntry(
                        categories[rng.Next(categories.Length)],
                        styles[rng.Next(styles.Length)],
                        title,
                        hint,
                        "Next Turn",
                        urgency,
                        accentHex: rng.Next(2) == 0 ? null : "#ABCDEF"));
                }

                int requestedMax = rng.Next(-2, 12);
                int expectedCap = Math.Max(1, Math.Min(CombatHudPolicy.MaxVisibleEntries, requestedMax));
                CombatHudSnapshot snap = CombatHudPolicy.BuildSnapshot(raw, isTurnBased: trial % 2 == 0, maxEntries: requestedMax);

                Assert.Equal(snap.Entries.Count > 0, snap.Visible);
                Assert.True(snap.Entries.Count <= expectedCap);
                Assert.Equal(snap.TotalEntryCount - snap.Entries.Count, snap.HiddenOverflowCount);

                for (int i = 0; i < snap.Entries.Count; i++)
                {
                    var e = snap.Entries[i];
                    Assert.False(string.IsNullOrWhiteSpace(e.Title));
                    Assert.True(e.Title.Length <= CombatHudPolicy.MaxTitleLength);
                    Assert.True(e.CounterplayHint.Length <= CombatHudPolicy.MaxHintLength);
                    Assert.False(float.IsNaN(e.UrgencyScore) || float.IsInfinity(e.UrgencyScore));
                    Assert.Matches(HexColorPattern, e.AccentHex);

                    if (i > 0)
                    {
                        var prev = snap.Entries[i - 1];
                        Assert.True(prev.Category <= e.Category, "Categories must be sorted ascending.");
                        if (prev.Category == e.Category)
                        {
                            Assert.True(prev.UrgencyScore >= e.UrgencyScore, "Urgency must be sorted descending within category.");
                            if (prev.UrgencyScore == e.UrgencyScore)
                                Assert.True(StringComparer.Ordinal.Compare(prev.Title, e.Title) <= 0, "Title tie-break must be Ordinal ascending.");
                        }
                    }
                }
            }
        }
    }
}
