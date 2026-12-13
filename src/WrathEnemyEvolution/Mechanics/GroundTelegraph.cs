using System;
using UnityEngine;
using WrathEnemyEvolution.Core;

namespace WrathEnemyEvolution.Mechanics
{
    internal sealed class GroundTelegraph : IDisposable
    {
        private GameObject m_Object;
        private Material m_Material;
        private LineRenderer m_Line;
        private TelegraphPalette m_Palette;
        private int m_Stage = -1;

        public static GroundTelegraph Show(
            Vector3 center,
            float radiusMeters,
            Vector3? coneDirection = null,
            TelegraphVisualStyle style = TelegraphVisualStyle.EliteDanger)
        {
            if (!(radiusMeters > 0f && !float.IsNaN(radiusMeters) && !float.IsInfinity(radiusMeters)))
                return null;

            var marker = new GroundTelegraph();
            try
            {
                var shader = Shader.Find("Sprites/Default");
                if (shader == null || !shader.isSupported)
                    shader = Shader.Find("Unlit/Color");
                if (shader == null || !shader.isSupported)
                    return null;

                marker.m_Palette = CombatHudPolicy.GetPalette(style);
                marker.m_Object = new GameObject("WEE_GroundTelegraph");
                marker.m_Material = new Material(shader);
                var line = marker.m_Line = marker.m_Object.AddComponent<LineRenderer>();
                line.sharedMaterial = marker.m_Material;
                line.useWorldSpace = true;
                line.loop = true;
                marker.UpdateWarning(1f, 1f);
                line.receiveShadows = false;
                line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

                const int segments = 64;
                center.y += 0.12f;
                line.positionCount = coneDirection.HasValue ? segments + 2 : segments;
                var direction = coneDirection ?? Vector3.forward;
                for (int i = 0; i < line.positionCount; i++)
                {
                    float angle = coneDirection.HasValue ? (90f * i / segments) - 45f : 360f * i / segments;
                    var edge = Quaternion.AngleAxis(angle, Vector3.up) * direction;
                    line.SetPosition(i, i > segments ? center : center + edge * radiusMeters);
                }
                return marker;
            }
            catch (Exception ex)
            {
                marker.Dispose();
                Main.LogDebug($"Ground telegraph unavailable: {ex.Message}");
                return null;
            }
        }

        // Keep the footprint fixed. A thicker rim signals impact even without color.
        public bool UpdateWarning(float remaining, float duration)
        {
            if (m_Object == null || !m_Object.activeInHierarchy || m_Line == null || !m_Line.enabled || m_Material == null)
                return false;

            int stage = CombatHudPolicy.ComputeWarningStage(remaining, duration);
            if (stage != m_Stage)
            {
                m_Stage = stage;
                m_Line.widthMultiplier = CombatHudPolicy.ComputeRimWidth(stage);
                if (stage >= CombatHudPolicy.ActiveWarningStage)
                {
                    m_Material.color = new Color(m_Palette.ActiveR, m_Palette.ActiveG, m_Palette.ActiveB);
                }
                else
                {
                    float t = CombatHudPolicy.ActiveWarningStage > 1
                        ? stage / (float)(CombatHudPolicy.ActiveWarningStage - 1)
                        : 1f;
                    var startColor = new Color(m_Palette.StartR, m_Palette.StartG, m_Palette.StartB);
                    var endColor = new Color(m_Palette.EndR, m_Palette.EndG, m_Palette.EndB);
                    m_Material.color = Color.Lerp(startColor, endColor, t);
                }
            }
            return true;
        }

        // Smooth steady breathing pulse for turn-based telegraphs without real-time countdown.
        public bool UpdateTurnBasedPulse(float timeSeconds)
        {
            if (m_Object == null || !m_Object.activeInHierarchy || m_Line == null || !m_Line.enabled || m_Material == null)
                return false;

            float safeTime = (!float.IsNaN(timeSeconds) && !float.IsInfinity(timeSeconds)) ? timeSeconds : 0f;
            float pulse = 0.5f + 0.5f * Mathf.Sin(safeTime * 3.5f);
            m_Line.widthMultiplier = 0.16f + pulse * 0.06f;
            var startColor = new Color(m_Palette.StartR, m_Palette.StartG, m_Palette.StartB);
            var endColor = new Color(m_Palette.EndR, m_Palette.EndG, m_Palette.EndB);
            m_Material.color = Color.Lerp(startColor, endColor, 0.35f + pulse * 0.65f);
            m_Stage = -1;
            return true;
        }

        public void Dispose()
        {
            if (m_Object != null) UnityEngine.Object.Destroy(m_Object);
            if (m_Material != null) UnityEngine.Object.Destroy(m_Material);
            m_Object = null;
            m_Material = null;
            m_Line = null;
        }
    }
}
