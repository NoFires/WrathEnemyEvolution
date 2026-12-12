using System;
using System.Collections.Generic;

namespace WrathEnemyEvolution.Core
{
    /// <summary>
    /// Cleanly adapted from MIT Wrath Tactics FleeGeometry, adding P1-1 AoO death-risk gating
    /// (forbids walking flee when >=2 threatening melee enemies are adjacent without escape/defense)
    /// and anti-aggro filtering so fleeing casters do not pull unengaged nearby allies.
    /// </summary>
    public static class FleeGeometry
    {
        public const float MinGainMeters = 1.5f;
        public const float DefaultAntiAggroRadiusMeters = 12.0f;

        public static readonly float[] FanAnglesDegrees =
        {
            0f, 30f, -30f, 60f, -60f, 90f, -90f, 135f, -135f
        };

        /// <summary>
        /// P1-1 AoO death-risk gate: walking away from >=2 adjacent melee threats without invisibility,
        /// mirror images, or displacement triggers lethal Outflank AoO crit chains.
        /// </summary>
        public static bool EvaluateAoOFleeRisk(int adjacentThreateningMeleeCount, bool hasEscapeOrHighDefense)
        {
            return adjacentThreateningMeleeCount >= 2 && !hasEscapeOrHighDefense;
        }

        public static (float x, float z) ComputeCentroid(IReadOnlyList<(float x, float z)> points)
        {
            if (points == null || points.Count == 0)
                return (0f, 0f);

            float sx = 0f;
            float sz = 0f;
            for (int i = 0; i < points.Count; i++)
            {
                sx += points[i].x;
                sz += points[i].z;
            }
            return (sx / points.Count, sz / points.Count);
        }

        public static (float x, float z) ComputeAwayDirection(
            (float x, float z) self,
            (float x, float z) anchor,
            (float x, float z) fallbackFacing)
        {
            float dx = self.x - anchor.x;
            float dz = self.z - anchor.z;
            float len = (float)Math.Sqrt(dx * dx + dz * dz);
            if (len > 0.001f)
                return (dx / len, dz / len);

            float fLen = (float)Math.Sqrt(fallbackFacing.x * fallbackFacing.x + fallbackFacing.z * fallbackFacing.z);
            if (fLen > 0.001f)
                return (-fallbackFacing.x / fLen, -fallbackFacing.z / fLen);

            return (0f, 1f);
        }

        public static List<(float x, float z)> GenerateCandidates(
            (float x, float z) self,
            (float x, float z) awayDir,
            float stepMeters = 7.0f)
        {
            var results = new List<(float x, float z)>(FanAnglesDegrees.Length);
            float clampedStep = Math.Max(2.0f, Math.Min(12.0f, stepMeters));

            for (int i = 0; i < FanAnglesDegrees.Length; i++)
            {
                double rad = FanAnglesDegrees[i] * Math.PI / 180.0;
                float cos = (float)Math.Cos(rad);
                float sin = (float)Math.Sin(rad);
                float rx = awayDir.x * cos - awayDir.z * sin;
                float rz = awayDir.x * sin + awayDir.z * cos;
                results.Add((self.x + rx * clampedStep, self.z + rz * clampedStep));
            }
            return results;
        }

        public static int PickSafestDestination(
            (float x, float z) anchor,
            IReadOnlyList<(float x, float z)> clampedCandidates,
            IReadOnlyList<(float x, float z)> unengagedAllyPositions,
            float currentDistanceToAnchor,
            float minGainMeters = MinGainMeters,
            float antiAggroRadiusMeters = DefaultAntiAggroRadiusMeters,
            IReadOnlyList<(float x, float z)> threats = null,
            (float x, float z)? origin = null)
        {
            if (clampedCandidates == null || clampedCandidates.Count == 0)
                return -1;

            float antiAggroSqr = antiAggroRadiusMeters * antiAggroRadiusMeters;
            int bestIndex = -1;
            float bestDistance = currentDistanceToAnchor + minGainMeters;

            for (int i = 0; i < clampedCandidates.Count; i++)
            {
                var pt = clampedCandidates[i];
                if (ApproachesIdleGroup(origin ?? anchor, pt, unengagedAllyPositions, antiAggroSqr))
                    continue;

                float dist = DistanceXZ(pt, anchor);
                if (threats != null)
                {
                    for (int j = 0; j < threats.Count; j++)
                        dist = Math.Min(dist, DistanceXZ(pt, threats[j]));
                }
                if (!float.IsInfinity(dist) && (bestIndex < 0 ? dist >= bestDistance : dist > bestDistance))
                {
                    bestDistance = dist;
                    bestIndex = i;
                }
            }

            return bestIndex;
        }

        public static float ClosestFraction((float x, float z) from, (float x, float z) to, (float x, float z) point)
        {
            float x = to.x - from.x;
            float z = to.z - from.z;
            float lengthSquared = x * x + z * z;
            if (lengthSquared < 0.000001f)
                return 0f;
            float t = ((point.x - from.x) * x + (point.z - from.z) * z) / lengthSquared;
            return Math.Max(0f, Math.Min(1f, t));
        }

        private static bool ApproachesIdleGroup(
            (float x, float z) origin,
            (float x, float z) pt,
            IReadOnlyList<(float x, float z)> unengagedAllyPositions,
            float antiAggroSqr)
        {
            if (unengagedAllyPositions == null || unengagedAllyPositions.Count == 0 || antiAggroSqr <= 0f)
                return false;

            for (int i = 0; i < unengagedAllyPositions.Count; i++)
            {
                var ally = unengagedAllyPositions[i];
                float t = ClosestFraction(origin, pt, ally);
                if (t <= 0f)
                    continue;
                float dx = origin.x + (pt.x - origin.x) * t - ally.x;
                float dz = origin.z + (pt.z - origin.z) * t - ally.z;
                if (dx * dx + dz * dz <= antiAggroSqr)
                    return true;
            }
            return false;
        }

        private static float DistanceXZ((float x, float z) a, (float x, float z) b)
        {
            float dx = a.x - b.x;
            float dz = a.z - b.z;
            return (float)Math.Sqrt(dx * dx + dz * dz);
        }
    }
}
