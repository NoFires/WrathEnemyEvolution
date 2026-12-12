using System;

namespace WrathEnemyEvolution.Core
{
    public enum DistanceBand
    {
        Melee = 0,
        Mid = 1,
        Far = 2
    }

    public enum SwitchDecisionReason
    {
        NoExistingLock = 0,
        SameTarget = 1,
        LockExpired = 2,
        AntiKiteBreakout = 3,
        ScoreHysteresisExceeded = 4,
        HoldCurrentLock = 5,
        CandidateNotHigher = 6
    }

    public sealed class LockedTargetState
    {
        public LockedTargetState(string targetId, float lockedAtSeconds, DistanceBand bandAtLock)
        {
            TargetId = targetId;
            LockedAtSeconds = lockedAtSeconds;
            BandAtLock = bandAtLock;
        }

        public string TargetId { get; }
        public float LockedAtSeconds { get; }
        public DistanceBand BandAtLock { get; }
    }

    public readonly struct TargetSwitchDecision
    {
        public TargetSwitchDecision(bool shouldSwitch, SwitchDecisionReason reason)
        {
            ShouldSwitch = shouldSwitch;
            Reason = reason;
        }

        public bool ShouldSwitch { get; }
        public SwitchDecisionReason Reason { get; }
    }

    /// <summary>
    /// RTwP target lock hysteresis: stabilizes targeting within the same distance band,
    /// allows instant anti-kite breakout when a locked target pulls >8m away while a
    /// non-fodder target is in melee reach (<=2.5m), and enforces low-AC backline dive quotas.
    /// </summary>
    public static class TargetHysteresisPolicy
    {
        public static DistanceBand ClassifyDistanceBand(float distanceMeters)
        {
            if (distanceMeters <= 2.5f)
                return DistanceBand.Melee;
            if (distanceMeters <= 8.0f)
                return DistanceBand.Mid;
            return DistanceBand.Far;
        }

        public static TargetSwitchDecision EvaluateSwitch(
            LockedTargetState currentLock,
            string candidateId,
            float candidateScore,
            float currentTargetScore,
            float currentTargetDistance,
            float candidateDistance,
            float nowSeconds,
            bool candidateIsSummonFodder = false,
            float lockDurationSeconds = 4.0f,
            float hysteresisFactor = 1.35f)
        {
            if (currentLock == null || string.IsNullOrEmpty(currentLock.TargetId))
                return new TargetSwitchDecision(true, SwitchDecisionReason.NoExistingLock);

            if (string.Equals(currentLock.TargetId, candidateId, StringComparison.Ordinal))
                return new TargetSwitchDecision(false, SwitchDecisionReason.SameTarget);

            float elapsed = nowSeconds - currentLock.LockedAtSeconds;
            if (elapsed < 0f || elapsed >= lockDurationSeconds)
            {
                return candidateScore > currentTargetScore
                    ? new TargetSwitchDecision(true, SwitchDecisionReason.LockExpired)
                    : new TargetSwitchDecision(false, SwitchDecisionReason.CandidateNotHigher);
            }

            if (currentTargetDistance > 8.0f && candidateDistance <= 2.5f && !candidateIsSummonFodder)
                return new TargetSwitchDecision(true, SwitchDecisionReason.AntiKiteBreakout);

            var currentBand = ClassifyDistanceBand(currentTargetDistance);
            var candidateBand = ClassifyDistanceBand(candidateDistance);

            if (currentBand == candidateBand)
            {
                return candidateScore >= currentTargetScore * hysteresisFactor
                    ? new TargetSwitchDecision(true, SwitchDecisionReason.ScoreHysteresisExceeded)
                    : new TargetSwitchDecision(false, SwitchDecisionReason.HoldCurrentLock);
            }

            return candidateScore > currentTargetScore
                ? new TargetSwitchDecision(true, SwitchDecisionReason.ScoreHysteresisExceeded)
                : new TargetSwitchDecision(false, SwitchDecisionReason.CandidateNotHigher);
        }

        // Apply a relative penalty before the engine picks its winner. BestScore may
        // belong to a different action and the locked unit may not have been scored yet.
        public static float CandidateWeight(LockedTargetState currentLock, string candidateId,
            float lockedDistance, float candidateDistance, float now, float duration, bool summon)
        {
            var decision = EvaluateSwitch(currentLock, candidateId, 1f, 1f, lockedDistance,
                candidateDistance, now, summon, duration);
            if (decision.Reason == SwitchDecisionReason.HoldCurrentLock)
                return 1f / 1.35f;
            if (decision.Reason == SwitchDecisionReason.AntiKiteBreakout)
                return 1.3f;
            return 1f;
        }

        public static bool CanAssignBacklineDiver(int currentDiversOnTarget, int maxDiversAllowed, bool alreadyAssigned)
        {
            if (alreadyAssigned)
                return true;
            if (maxDiversAllowed <= 0)
                return false;
            return currentDiversOnTarget < maxDiversAllowed;
        }
    }
}
