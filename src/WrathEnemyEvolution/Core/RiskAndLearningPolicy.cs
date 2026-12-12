using System;

namespace WrathEnemyEvolution.Core
{
    public sealed class TargetCombatEvidence
    {
        public bool KnownImmune { get; set; }
        public bool UncounteredConcealment { get; set; }
        public int MirrorImagesRemaining { get; set; }
        public float HpRatio { get; set; } = 1.0f;
        public bool ObservedWeakSaveMatch { get; set; }
        public bool ObservedAcKnown { get; set; }
        public float ObservedHitChance { get; set; } = 0.5f;
        public bool LowAcSquishyCaster { get; set; }
        public int ActiveBuffCount { get; set; }
    }

    /// <summary>
    /// Cleanly models combat observation learning curves (by Intelligence), PF1e hit probability,
    /// and target score multipliers inspired by MIT ArdubsEnemyIntelligence.
    /// </summary>
    public static class RiskAndLearningPolicy
    {
        public static float Clamp(float value, float min, float max)
        {
            if (value < min) return min;
            if (value > max) return max;
            return value;
        }

        public static float ComputeLearnChance(int intelligence, int observedCount)
        {
            if (observedCount <= 0)
                return 0.05f;

            // INT <= 6 (animal/mindless) starts very low (~0.10-0.18); INT >= 16 learns quickly.
            float intFactor = Clamp((intelligence - 2) / 18f, 0.05f, 1.0f);
            float obsBoost = 1f - (float)Math.Pow(0.55, observedCount);
            float raw = 0.08f + (0.90f * intFactor * obsBoost);
            return Clamp(raw, 0.05f, 0.98f);
        }

        public static bool HasLearned(string actorId, string targetId, float chance)
        {
            // One stable roll per pair, independent of target iteration and the game's RNG.
            if (string.IsNullOrEmpty(actorId) || string.IsNullOrEmpty(targetId))
                return false;
            uint hash = unchecked((uint)(actorId.GetHashCode() * 397 ^ targetId.GetHashCode()));
            return (hash & 0xffff) < Clamp(chance, 0f, 1f) * 65536f;
        }

        public static float ComputeHitProbability(int attackBonus, int targetAc)
        {
            // PF1e d20: roll needed = targetAc - attackBonus; nat 1 misses, nat 20 hits.
            int needed = targetAc - attackBonus;
            float chance = (21 - needed) / 20f;
            return Clamp(chance, 0.05f, 0.95f);
        }

        public static bool? EnergyImmunity(bool bypassed, bool immune, int finalDamage)
        {
            // An absorbed chip hit and a caster's immunity bypass say nothing about other spells.
            if (bypassed || (!immune && finalDamage <= 0))
                return null;
            return immune;
        }

        public const float StrongSaveEstimate = 0.7f;
        public const float WeakSaveEstimate = 0.85f;

        public static float SaveScore(int difficultyClass, int observedBonus)
        {
            // A tie passes. Natural 1 fails and natural 20 passes even at extreme DCs.
            float failure = Clamp((difficultyClass - observedBonus - 1f) / 20f, 0.05f, 0.95f);
            return 0.4f + 0.6f * failure;
        }

        public static float AreaScore(int targets, int minimum, bool friendlyFire)
        {
            if (friendlyFire || targets <= 0)
                return 0f;
            return targets < minimum ? 0.1f : Math.Min(1f, 0.6f + targets * 0.13f);
        }

        public static float ApproachWeight(float movementMeters, int opportunityAttacks)
        {
            float distanceCost = Clamp(1f - movementMeters * 0.025f, 0.5f, 1f);
            return distanceCost / (1f + Math.Max(0, opportunityAttacks) * 0.7f);
        }

        public static float EvaluateTargetMultiplier(
            TargetCombatEvidence evidence,
            bool isSummonFodder,
            float baseScore = 1.0f)
        {
            if (evidence == null)
                return Math.Max(0.01f, baseScore);

            float mult = Math.Max(0.01f, baseScore);

            if (evidence.KnownImmune)
            {
                mult *= 0.08f;
            }

            if (isSummonFodder)
            {
                // Avoid wasting primary focus on disposable summon walls when real threats exist.
                mult *= 0.15f;
            }

            if (evidence.UncounteredConcealment)
            {
                mult *= 0.65f;
            }

            if (evidence.MirrorImagesRemaining > 0)
            {
                float imagePenalty = Clamp(1f - evidence.MirrorImagesRemaining * 0.08f, 0.45f, 0.92f);
                mult *= imagePenalty;
            }

            if (evidence.ObservedAcKnown)
            {
                // Scale gently with observed hit probability so 95% hit beats 5% hit without zeroing score.
                mult *= Clamp(0.55f + evidence.ObservedHitChance * 0.9f, 0.55f, 1.45f);
            }

            if (evidence.ObservedWeakSaveMatch)
            {
                mult *= 1.35f;
            }

            if (evidence.LowAcSquishyCaster && !isSummonFodder)
            {
                mult *= 1.25f;
            }

            // Finish wounded non-summon threats.
            float clampedHp = Clamp(evidence.HpRatio, 0f, 1f);
            if (!isSummonFodder && clampedHp < 0.45f)
            {
                mult *= 1.2f + (0.45f - clampedHp) * 0.6f;
            }

            return Clamp(mult, 0.02f, 4.0f);
        }
    }
}
