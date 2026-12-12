using System;
using UnityEngine;

namespace WrathEnemyEvolution.Mechanics
{
    internal sealed class GroundTelegraph : IDisposable
    {
        private GameObject m_Object;
        private Material m_Material;
        private LineRenderer m_Line;
        private int m_Stage = -1;

        public static GroundTelegraph Show(Vector3 center, float radiusMeters, Vector3? coneDirection = null)
        {
            var marker = new GroundTelegraph();
            try
            {
                var shader = Shader.Find("Sprites/Default");
                if (shader == null || !shader.isSupported)
                    shader = Shader.Find("Unlit/Color");
                if (shader == null || !shader.isSupported)
                    return null;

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

            const int active = 10;
            int stage = remaining <= 0f ? active : Math.Max(0, active - (int)Math.Ceiling(active * remaining / duration));
            if (stage != m_Stage)
            {
                m_Stage = stage;
                m_Line.widthMultiplier = stage == active ? 0.16f : 0.13f + stage * 0.013f;
                m_Material.color = stage == active ? new Color(1f, 0.47f, 0.02f)
                    : new Color(1f, 0.65f - stage * 0.065f, 0.07f);
            }
            return true;
        }

        public void Dispose()
        {
            if (m_Object != null) UnityEngine.Object.Destroy(m_Object);
            if (m_Material != null) UnityEngine.Object.Destroy(m_Material);
            m_Object = null;
            m_Material = null;
        }
    }
}
