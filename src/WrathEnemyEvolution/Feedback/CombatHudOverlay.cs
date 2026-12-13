using System;
using System.Collections.Generic;
using Kingmaker;
using Kingmaker.EntitySystem.Persistence;
using Kingmaker.GameModes;
using TurnBased.Controllers;
using UnityEngine;
using UnityModManagerNet;
using WrathEnemyEvolution.Core;
using WrathEnemyEvolution.Mechanics;

namespace WrathEnemyEvolution.Feedback
{
    /// <summary>
    /// Compact, draggable, collapsible In-Combat Tactical Counterplay HUD wired via UMM's modEntry.OnFixedGUI.
    /// Enforces D3 (zero Harmony patches, zero MonoBehaviour) and D10 (zero UnityEngine.TextRenderingModule refs).
    /// </summary>
    internal static class CombatHudOverlay
    {
        private const int WindowId = 0x57454507;
        private static readonly List<CombatHudEntry> s_RawEntries = new List<CombatHudEntry>(16);

        private static CombatHudSnapshot s_Snapshot;
        private static bool s_Collapsed;
        private static bool s_CollapsedDesired;
        private static bool s_PositionInitialized;
        private static Rect s_WindowRect = new Rect(
            CombatHudPolicy.DefaultPosX,
            CombatHudPolicy.DefaultPosY,
            CombatHudPolicy.DefaultWidth,
            CombatHudPolicy.CollapsedHeight);

        private static Texture2D s_PanelBg;
        private static Texture2D s_HeaderBg;
        private static Texture2D s_RowBg;
        private static Texture2D s_ButtonBg;
        private static GUIStyle s_WindowStyle;
        private static GUIStyle s_HeaderStyle;
        private static GUIStyle s_TitleStyle;
        private static GUIStyle s_BadgeStyle;
        private static GUIStyle s_HintStyle;
        private static GUIStyle s_RowStyle;
        private static GUIStyle s_ToggleButtonStyle;
        private static GUIStyle s_OverflowStyle;

        public static void Reset()
        {
            s_Snapshot = null;
            s_RawEntries.Clear();
        }

        public static void ResetPosition()
        {
            s_WindowRect.x = CombatHudPolicy.DefaultPosX;
            s_WindowRect.y = CombatHudPolicy.DefaultPosY;
            s_PositionInitialized = true;
            if (Main.Settings != null)
            {
                Main.Settings.CombatHudPosX = CombatHudPolicy.DefaultPosX;
                Main.Settings.CombatHudPosY = CombatHudPolicy.DefaultPosY;
            }
        }

        public static void DisposeResources()
        {
            Reset();
            s_PositionInitialized = false;
            DestroyTexture(ref s_PanelBg);
            DestroyTexture(ref s_HeaderBg);
            DestroyTexture(ref s_RowBg);
            DestroyTexture(ref s_ButtonBg);
            s_WindowStyle = null;
            s_HeaderStyle = null;
            s_TitleStyle = null;
            s_BadgeStyle = null;
            s_HintStyle = null;
            s_RowStyle = null;
            s_ToggleButtonStyle = null;
            s_OverflowStyle = null;
        }

        public static void OnFixedGUI(UnityModManager.ModEntry modEntry)
        {
            try
            {
                var settings = Main.Settings;
                if (!Main.IsEnabled || settings == null || !settings.EnableCombatHud)
                    return;

                bool ummOpened = UnityModManager.UI.Instance != null && UnityModManager.UI.Instance.Opened;
                var game = Game.Instance;
                bool inCombat = game?.Player?.IsInCombat == true;
                var lp = LoadingProcess.Instance;
                bool loadingInProcess = lp != null && lp.IsLoadingInProcess;
                bool loadingScreen = lp != null && lp.IsLoadingScreenActive;
                var mode = game != null ? game.CurrentMode : GameModeType.None;
                bool modeAllowed = mode == GameModeType.Default || mode == GameModeType.Pause;
                bool fullScreen = game != null && game.IsFullScreenUI;

                // Fast 8-gate pre-check before allocating or collecting any HUD entries.
                if (!CombatHudPolicy.ShouldRenderHud(
                        true,
                        true,
                        ummOpened,
                        inCombat,
                        loadingInProcess,
                        loadingScreen,
                        modeAllowed,
                        fullScreen,
                        hasActiveEntries: true))
                {
                    return;
                }

                bool zh = settings.UseChineseUi;
                var currentEvent = Event.current;
                if (currentEvent == null || currentEvent.type == EventType.Layout || s_Snapshot == null)
                {
                    s_Collapsed = s_CollapsedDesired;
                    s_RawEntries.Clear();
                    BossPhaseController.CollectHudEntries(s_RawEntries, zh);
                    EliteAffixRuntime.CollectHudEntries(s_RawEntries, zh);
                    CounterplayPayoffRuntime.CollectHudEntries(s_RawEntries, zh);
                    bool isTb = CombatController.IsInTurnBasedCombat();
                    s_Snapshot = CombatHudPolicy.BuildSnapshot(s_RawEntries, isTb);
                }

                if (!CombatHudPolicy.ShouldRenderHud(
                        Main.IsEnabled,
                        settings.EnableCombatHud,
                        ummOpened,
                        inCombat,
                        loadingInProcess,
                        loadingScreen,
                        modeAllowed,
                        fullScreen,
                        s_Snapshot != null && s_Snapshot.Visible))
                {
                    return;
                }

                EnsureStyles();

                if (!s_PositionInitialized)
                {
                    s_WindowRect.x = settings.CombatHudPosX;
                    s_WindowRect.y = settings.CombatHudPosY;
                    s_PositionInitialized = true;
                }

                float width = s_Collapsed ? CombatHudPolicy.CollapsedWidth : CombatHudPolicy.DefaultWidth;
                float height = s_Collapsed
                    ? CombatHudPolicy.CollapsedHeight
                    : EstimateExpandedHeight(s_Snapshot);

                var clamped = CombatHudPolicy.ClampToViewport(
                    s_WindowRect.x,
                    s_WindowRect.y,
                    width,
                    height,
                    Screen.width,
                    Screen.height);

                s_WindowRect = new Rect(clamped.X, clamped.Y, width, height);
                var updatedRect = GUI.Window(WindowId, s_WindowRect, DrawWindow, string.Empty, s_WindowStyle);

                var clampedAfter = CombatHudPolicy.ClampToViewport(
                    updatedRect.x,
                    updatedRect.y,
                    width,
                    height,
                    Screen.width,
                    Screen.height);

                s_WindowRect.x = clampedAfter.X;
                s_WindowRect.y = clampedAfter.Y;

                if (Math.Abs(settings.CombatHudPosX - s_WindowRect.x) > 0.5f)
                    settings.CombatHudPosX = s_WindowRect.x;
                if (Math.Abs(settings.CombatHudPosY - s_WindowRect.y) > 0.5f)
                    settings.CombatHudPosY = s_WindowRect.y;
            }
            catch (Exception ex)
            {
                Main.LogDebug($"CombatHudOverlay skipped frame: {ex.Message}");
            }
        }

        private static void DrawWindow(int id)
        {
            var snapshot = s_Snapshot;
            if (snapshot == null || !snapshot.Visible)
                return;

            bool zh = Main.Settings == null || Main.Settings.UseChineseUi;
            float width = s_Collapsed ? CombatHudPolicy.CollapsedWidth : CombatHudPolicy.DefaultWidth;

            GUILayout.BeginVertical();

            // Header bar (draggable left region + collapse button on the right)
            GUILayout.BeginHorizontal(s_HeaderStyle);
            string modeTag = snapshot.IsTurnBased
                ? (zh ? "<color=#74D7DA>[回合]</color>" : "<color=#74D7DA>[TB]</color>")
                : (zh ? "<color=#EBC281>[即时]</color>" : "<color=#EBC281>[RTwP]</color>");
            string headerText = zh
                ? $"<b>战术反制</b> {modeTag} ({snapshot.TotalEntryCount})"
                : $"<b>Tactical HUD</b> {modeTag} ({snapshot.TotalEntryCount})";
            GUILayout.Label(headerText, s_TitleStyle);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button(s_Collapsed ? "[+]" : "[-]", s_ToggleButtonStyle, GUILayout.Width(26f), GUILayout.Height(18f)))
            {
                s_CollapsedDesired = !s_Collapsed;
            }
            GUILayout.EndHorizontal();

            if (!s_Collapsed)
            {
                GUILayout.Space(3f);
                var entries = snapshot.Entries;
                for (int i = 0; i < entries.Count; i++)
                {
                    var entry = entries[i];
                    string accent = string.IsNullOrEmpty(entry.AccentHex) ? "#FFAD72" : entry.AccentHex;
                    string safeTitle = EscapeRichText(entry.Title);
                    string safeHint = EscapeRichText(entry.CounterplayHint);
                    string safeBadge = EscapeRichText(entry.TimingBadge);

                    GUILayout.BeginVertical(s_RowStyle);
                    GUILayout.BeginHorizontal();
                    GUILayout.Label($"<color={accent}>●</color> <b>{safeTitle}</b>", s_TitleStyle);
                    if (!string.IsNullOrEmpty(safeBadge))
                    {
                        GUILayout.FlexibleSpace();
                        GUILayout.Label($"<color={accent}><b>{safeBadge}</b></color>", s_BadgeStyle);
                    }
                    GUILayout.EndHorizontal();
                    if (!string.IsNullOrEmpty(safeHint))
                    {
                        GUILayout.Label(safeHint, s_HintStyle);
                    }
                    GUILayout.EndVertical();
                    if (i + 1 < entries.Count)
                        GUILayout.Space(2f);
                }

                if (snapshot.HiddenOverflowCount > 0)
                {
                    string more = zh
                        ? $"另有 {snapshot.HiddenOverflowCount} 项（打开 UMM 战场情报查看全部）"
                        : $"+{snapshot.HiddenOverflowCount} more (see UMM Battle tab)";
                    GUILayout.Label(more, s_OverflowStyle);
                }
            }

            GUILayout.EndVertical();
            GUI.DragWindow(new Rect(0f, 0f, Math.Max(40f, width - 34f), 26f));
        }

        private static float EstimateExpandedHeight(CombatHudSnapshot snapshot)
        {
            if (snapshot == null || !snapshot.Visible)
                return CombatHudPolicy.CollapsedHeight;

            float height = 38f;
            var entries = snapshot.Entries;
            for (int i = 0; i < entries.Count; i++)
            {
                var entry = entries[i];
                if (string.IsNullOrEmpty(entry.CounterplayHint))
                {
                    height += 30f;
                }
                else
                {
                    int hintLen = entry.CounterplayHint.Length;
                    height += hintLen > 44 ? 72f : hintLen > 22 ? 58f : 44f;
                }
            }
            if (snapshot.HiddenOverflowCount > 0)
                height += 20f;
            return height;
        }

        private static string EscapeRichText(string text)
        {
            if (string.IsNullOrEmpty(text))
                return string.Empty;
            if (text.IndexOf('<') < 0 && text.IndexOf('>') < 0)
                return text;
            return text.Replace('<', '\u2039').Replace('>', '\u203A');
        }

        private static void EnsureStyles()
        {
            if (s_PanelBg == null)
                s_PanelBg = MakeSolidTexture(new Color(0.07f, 0.08f, 0.11f, 0.86f));
            if (s_HeaderBg == null)
                s_HeaderBg = MakeSolidTexture(new Color(0.13f, 0.15f, 0.20f, 0.94f));
            if (s_RowBg == null)
                s_RowBg = MakeSolidTexture(new Color(0.11f, 0.12f, 0.16f, 0.82f));
            if (s_ButtonBg == null)
                s_ButtonBg = MakeSolidTexture(new Color(0.22f, 0.25f, 0.32f, 0.95f));

            if (s_WindowStyle == null)
            {
                s_WindowStyle = new GUIStyle
                {
                    padding = new RectOffset(6, 6, 4, 4),
                    margin = new RectOffset(0, 0, 0, 0)
                };
                s_WindowStyle.normal.background = s_PanelBg;
            }
            else if (s_WindowStyle.normal.background == null)
            {
                s_WindowStyle.normal.background = s_PanelBg;
            }

            if (s_HeaderStyle == null)
            {
                s_HeaderStyle = new GUIStyle
                {
                    padding = new RectOffset(6, 4, 2, 2),
                    margin = new RectOffset(0, 0, 0, 2)
                };
                s_HeaderStyle.normal.background = s_HeaderBg;
            }
            else if (s_HeaderStyle.normal.background == null)
            {
                s_HeaderStyle.normal.background = s_HeaderBg;
            }

            if (s_RowStyle == null)
            {
                s_RowStyle = new GUIStyle
                {
                    padding = new RectOffset(6, 6, 3, 4),
                    margin = new RectOffset(0, 0, 0, 0)
                };
                s_RowStyle.normal.background = s_RowBg;
            }
            else if (s_RowStyle.normal.background == null)
            {
                s_RowStyle.normal.background = s_RowBg;
            }

            if (s_TitleStyle == null)
            {
                s_TitleStyle = new GUIStyle
                {
                    richText = true,
                    wordWrap = false,
                    fontSize = 12,
                    padding = new RectOffset(0, 4, 0, 0),
                    margin = new RectOffset(0, 0, 0, 0)
                };
                s_TitleStyle.normal.textColor = new Color(0.95f, 0.94f, 0.90f, 1f);
            }

            if (s_BadgeStyle == null)
            {
                s_BadgeStyle = new GUIStyle
                {
                    richText = true,
                    wordWrap = false,
                    fontSize = 11,
                    padding = new RectOffset(4, 0, 1, 0),
                    margin = new RectOffset(0, 0, 0, 0)
                };
                s_BadgeStyle.normal.textColor = new Color(1f, 0.85f, 0.55f, 1f);
            }

            if (s_HintStyle == null)
            {
                s_HintStyle = new GUIStyle
                {
                    richText = true,
                    wordWrap = true,
                    fontSize = 11,
                    padding = new RectOffset(10, 2, 1, 0),
                    margin = new RectOffset(0, 0, 0, 0)
                };
                s_HintStyle.normal.textColor = new Color(0.80f, 0.84f, 0.90f, 0.96f);
            }

            if (s_OverflowStyle == null)
            {
                s_OverflowStyle = new GUIStyle
                {
                    richText = true,
                    wordWrap = false,
                    fontSize = 10,
                    padding = new RectOffset(4, 4, 2, 0),
                    margin = new RectOffset(0, 0, 0, 0)
                };
                s_OverflowStyle.normal.textColor = new Color(0.68f, 0.72f, 0.78f, 0.95f);
            }

            if (s_ToggleButtonStyle == null)
            {
                s_ToggleButtonStyle = new GUIStyle
                {
                    richText = false,
                    wordWrap = false,
                    fontSize = 11,
                    padding = new RectOffset(3, 3, 1, 1),
                    margin = new RectOffset(0, 0, 0, 0)
                };
                s_ToggleButtonStyle.normal.background = s_ButtonBg;
                s_ToggleButtonStyle.normal.textColor = new Color(0.94f, 0.94f, 0.96f, 1f);
                s_ToggleButtonStyle.hover.background = s_ButtonBg;
                s_ToggleButtonStyle.hover.textColor = new Color(1f, 0.92f, 0.65f, 1f);
                s_ToggleButtonStyle.active.background = s_HeaderBg;
                s_ToggleButtonStyle.active.textColor = new Color(1f, 1f, 1f, 1f);
            }
            else if (s_ToggleButtonStyle.normal.background == null)
            {
                s_ToggleButtonStyle.normal.background = s_ButtonBg;
                s_ToggleButtonStyle.hover.background = s_ButtonBg;
                s_ToggleButtonStyle.active.background = s_HeaderBg;
            }
        }

        private static Texture2D MakeSolidTexture(Color color)
        {
            var tex = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            tex.hideFlags = HideFlags.HideAndDontSave;
            tex.SetPixel(0, 0, color);
            tex.Apply();
            return tex;
        }

        private static void DestroyTexture(ref Texture2D texture)
        {
            if (texture != null)
            {
                UnityEngine.Object.Destroy(texture);
                texture = null;
            }
        }
    }
}
