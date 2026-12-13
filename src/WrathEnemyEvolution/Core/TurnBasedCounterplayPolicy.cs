using System;

namespace WrathEnemyEvolution.Core
{
    public enum TurnBasedModeTransition
    {
        None = 0,
        EnteredTurnBased = 1,
        ExitedTurnBased = 2
    }

    public enum TurnBasedPrepKind
    {
        None = 0,
        BossTelegraph = 1,
        BossShadowHunt = 2,
        EliteApexTrample = 3,
        EliteDeathEmbers = 4
    }

    public enum TurnBasedResolutionAction
    {
        Wait = 0,
        Resolve = 1,
        InterruptWithPayoff = 2,
        CancelSilently = 3
    }

    public readonly struct TurnBasedPrepTicket
    {
        public TurnBasedPrepTicket(
            TurnBasedPrepKind kind,
            string ownerUnitId,
            int armedRound,
            int waveNumber = 1,
            int totalWaves = 1,
            bool armedDuringOwnerTurn = false)
        {
            Kind = kind;
            OwnerUnitId = ownerUnitId ?? string.Empty;
            ArmedRound = armedRound;
            WaveNumber = waveNumber;
            TotalWaves = totalWaves;
            ArmedDuringOwnerTurn = armedDuringOwnerTurn;
        }

        public TurnBasedPrepKind Kind { get; }
        public string OwnerUnitId { get; }
        public int ArmedRound { get; }
        public int WaveNumber { get; }
        public int TotalWaves { get; }
        public bool ArmedDuringOwnerTurn { get; }
    }

    public readonly struct TurnBasedResolutionDecision
    {
        public TurnBasedResolutionDecision(
            TurnBasedResolutionAction action,
            bool awardPayoff,
            bool cancelFollowUpWaves,
            string reasonCode)
        {
            Action = action;
            AwardPayoff = awardPayoff;
            CancelFollowUpWaves = cancelFollowUpWaves;
            ReasonCode = reasonCode ?? string.Empty;
        }

        public TurnBasedResolutionAction Action { get; }
        public bool AwardPayoff { get; }
        public bool CancelFollowUpWaves { get; }
        public string ReasonCode { get; }
    }

    /// <summary>
    /// Pure, engine-free Turn-Based equivalent counterplay policy.
    /// Governs RTwP/TB mode transitions, 1-round prep tickets, mid-round interrupt checks,
    /// owner-turn resolution, and round-start ignition without real-time countdown timers.
    /// </summary>
    public static class TurnBasedCounterplayPolicy
    {
        public const float PrepBuffSafetyDurationSeconds = 12.0f;

        public static TurnBasedModeTransition ReconcileModeSwitch(bool? previousTurnBased, bool currentTurnBased)
        {
            if (!previousTurnBased.HasValue || previousTurnBased.Value == currentTurnBased)
                return TurnBasedModeTransition.None;

            return currentTurnBased
                ? TurnBasedModeTransition.EnteredTurnBased
                : TurnBasedModeTransition.ExitedTurnBased;
        }

        public static bool ShouldClearActiveZoneOnTransition(TurnBasedModeTransition transition, bool zoneIsTurnBased)
        {
            switch (transition)
            {
                case TurnBasedModeTransition.EnteredTurnBased:
                    return !zoneIsTurnBased;
                case TurnBasedModeTransition.ExitedTurnBased:
                    return zoneIsTurnBased;
                default:
                    return false;
            }
        }

        public static bool ShouldUseTurnBasedFlow(bool isTurnBasedCombat, bool enableTurnBasedCounterplay)
        {
            return isTurnBasedCombat && enableTurnBasedCounterplay;
        }

        public static bool AllowEliteGroundAffix(bool isTurnBasedCombat, bool enableTurnBasedCounterplay)
        {
            return !isTurnBasedCombat || enableTurnBasedCounterplay;
        }

        public static TurnBasedPrepTicket CreateTicket(
            TurnBasedPrepKind kind,
            string ownerUnitId,
            int currentRound,
            int waveNumber = 1,
            int totalWaves = 1,
            bool armedDuringOwnerTurn = false)
        {
            int safeRound = Math.Max(0, currentRound);
            int safeTotal = Math.Max(1, totalWaves);
            int safeWave = Math.Max(1, Math.Min(safeTotal, waveNumber));
            string safeId = ownerUnitId ?? string.Empty;
            return new TurnBasedPrepTicket(kind, safeId, safeRound, safeWave, safeTotal, armedDuringOwnerTurn);
        }

        public static TurnBasedResolutionDecision EvaluateMidRoundTick(
            TurnBasedPrepTicket ticket,
            bool enabled,
            bool ownerFighting,
            bool ownerCanAct,
            bool ownerInsideTelegraph = true)
        {
            if (ticket.Kind == TurnBasedPrepKind.None)
            {
                return new TurnBasedResolutionDecision(
                    TurnBasedResolutionAction.CancelSilently,
                    awardPayoff: false,
                    cancelFollowUpWaves: false,
                    reasonCode: "invalid_ticket");
            }

            if (!enabled)
            {
                return new TurnBasedResolutionDecision(
                    TurnBasedResolutionAction.CancelSilently,
                    awardPayoff: false,
                    cancelFollowUpWaves: ticket.Kind == TurnBasedPrepKind.BossTelegraph,
                    reasonCode: "disabled");
            }

            switch (ticket.Kind)
            {
                case TurnBasedPrepKind.EliteDeathEmbers:
                    return new TurnBasedResolutionDecision(
                        TurnBasedResolutionAction.Wait,
                        awardPayoff: false,
                        cancelFollowUpWaves: false,
                        reasonCode: "wait_next_round");

                case TurnBasedPrepKind.BossShadowHunt:
                    if (!ownerFighting)
                    {
                        return new TurnBasedResolutionDecision(
                            TurnBasedResolutionAction.CancelSilently,
                            awardPayoff: false,
                            cancelFollowUpWaves: false,
                            reasonCode: "owner_not_fighting");
                    }

                    return new TurnBasedResolutionDecision(
                        TurnBasedResolutionAction.Wait,
                        awardPayoff: false,
                        cancelFollowUpWaves: false,
                        reasonCode: "wait_owner_turn");

                case TurnBasedPrepKind.BossTelegraph:
                    if (!ownerFighting)
                    {
                        return new TurnBasedResolutionDecision(
                            TurnBasedResolutionAction.CancelSilently,
                            awardPayoff: false,
                            cancelFollowUpWaves: true,
                            reasonCode: "owner_not_fighting");
                    }

                    if (!ownerCanAct)
                    {
                        return new TurnBasedResolutionDecision(
                            TurnBasedResolutionAction.InterruptWithPayoff,
                            awardPayoff: true,
                            cancelFollowUpWaves: true,
                            reasonCode: "cc_interrupt");
                    }

                    return new TurnBasedResolutionDecision(
                        TurnBasedResolutionAction.Wait,
                        awardPayoff: false,
                        cancelFollowUpWaves: false,
                        reasonCode: "wait_owner_turn");

                case TurnBasedPrepKind.EliteApexTrample:
                    if (!ownerFighting)
                    {
                        return new TurnBasedResolutionDecision(
                            TurnBasedResolutionAction.CancelSilently,
                            awardPayoff: false,
                            cancelFollowUpWaves: false,
                            reasonCode: "owner_not_fighting");
                    }

                    if (!ownerCanAct)
                    {
                        return new TurnBasedResolutionDecision(
                            TurnBasedResolutionAction.InterruptWithPayoff,
                            awardPayoff: true,
                            cancelFollowUpWaves: false,
                            reasonCode: "cc_interrupt");
                    }

                    if (!ownerInsideTelegraph)
                    {
                        return new TurnBasedResolutionDecision(
                            TurnBasedResolutionAction.InterruptWithPayoff,
                            awardPayoff: true,
                            cancelFollowUpWaves: false,
                            reasonCode: "pushed_out");
                    }

                    return new TurnBasedResolutionDecision(
                        TurnBasedResolutionAction.Wait,
                        awardPayoff: false,
                        cancelFollowUpWaves: false,
                        reasonCode: "wait_owner_turn");

                default:
                    return new TurnBasedResolutionDecision(
                        TurnBasedResolutionAction.CancelSilently,
                        awardPayoff: false,
                        cancelFollowUpWaves: false,
                        reasonCode: "invalid_ticket");
            }
        }

        public static TurnBasedResolutionDecision EvaluateOwnerTurnStart(
            TurnBasedPrepTicket ticket,
            string actingUnitId,
            bool enabled,
            bool ownerFighting,
            bool ownerCanAct,
            bool ownerInsideTelegraph = true)
        {
            if (ticket.Kind != TurnBasedPrepKind.BossTelegraph
                && ticket.Kind != TurnBasedPrepKind.BossShadowHunt
                && ticket.Kind != TurnBasedPrepKind.EliteApexTrample)
            {
                return new TurnBasedResolutionDecision(
                    TurnBasedResolutionAction.Wait,
                    awardPayoff: false,
                    cancelFollowUpWaves: false,
                    reasonCode: "not_turn_driven");
            }

            if (string.IsNullOrWhiteSpace(ticket.OwnerUnitId)
                || !string.Equals(ticket.OwnerUnitId, actingUnitId, StringComparison.Ordinal))
            {
                return new TurnBasedResolutionDecision(
                    TurnBasedResolutionAction.Wait,
                    awardPayoff: false,
                    cancelFollowUpWaves: false,
                    reasonCode: "other_unit_turn");
            }

            if (!enabled || !ownerFighting)
            {
                return new TurnBasedResolutionDecision(
                    TurnBasedResolutionAction.CancelSilently,
                    awardPayoff: false,
                    cancelFollowUpWaves: ticket.Kind == TurnBasedPrepKind.BossTelegraph,
                    reasonCode: !enabled ? "disabled" : "owner_not_fighting");
            }

            switch (ticket.Kind)
            {
                case TurnBasedPrepKind.BossShadowHunt:
                    return new TurnBasedResolutionDecision(
                        TurnBasedResolutionAction.Resolve,
                        awardPayoff: false,
                        cancelFollowUpWaves: false,
                        reasonCode: "evaluate_shadow_hunt");

                case TurnBasedPrepKind.BossTelegraph:
                    if (!ownerCanAct)
                    {
                        return new TurnBasedResolutionDecision(
                            TurnBasedResolutionAction.InterruptWithPayoff,
                            awardPayoff: true,
                            cancelFollowUpWaves: true,
                            reasonCode: "cc_interrupt");
                    }

                    return new TurnBasedResolutionDecision(
                        TurnBasedResolutionAction.Resolve,
                        awardPayoff: false,
                        cancelFollowUpWaves: false,
                        reasonCode: "owner_turn_resolve");

                case TurnBasedPrepKind.EliteApexTrample:
                    if (!ownerCanAct)
                    {
                        return new TurnBasedResolutionDecision(
                            TurnBasedResolutionAction.InterruptWithPayoff,
                            awardPayoff: true,
                            cancelFollowUpWaves: false,
                            reasonCode: "cc_interrupt");
                    }

                    if (!ownerInsideTelegraph)
                    {
                        return new TurnBasedResolutionDecision(
                            TurnBasedResolutionAction.InterruptWithPayoff,
                            awardPayoff: true,
                            cancelFollowUpWaves: false,
                            reasonCode: "pushed_out");
                    }

                    return new TurnBasedResolutionDecision(
                        TurnBasedResolutionAction.Resolve,
                        awardPayoff: false,
                        cancelFollowUpWaves: false,
                        reasonCode: "owner_turn_resolve");

                default:
                    return new TurnBasedResolutionDecision(
                        TurnBasedResolutionAction.Wait,
                        awardPayoff: false,
                        cancelFollowUpWaves: false,
                        reasonCode: "not_turn_driven");
            }
        }

        public static TurnBasedResolutionDecision EvaluateRoundStart(
            TurnBasedPrepTicket ticket,
            int newRound,
            bool enabled)
        {
            if (ticket.Kind != TurnBasedPrepKind.EliteDeathEmbers)
            {
                return new TurnBasedResolutionDecision(
                    TurnBasedResolutionAction.Wait,
                    awardPayoff: false,
                    cancelFollowUpWaves: false,
                    reasonCode: "not_round_driven");
            }

            if (!enabled)
            {
                return new TurnBasedResolutionDecision(
                    TurnBasedResolutionAction.CancelSilently,
                    awardPayoff: false,
                    cancelFollowUpWaves: false,
                    reasonCode: "disabled");
            }

            if (newRound > ticket.ArmedRound)
            {
                return new TurnBasedResolutionDecision(
                    TurnBasedResolutionAction.Resolve,
                    awardPayoff: false,
                    cancelFollowUpWaves: false,
                    reasonCode: "round_start_ignition");
            }

            return new TurnBasedResolutionDecision(
                TurnBasedResolutionAction.Wait,
                awardPayoff: false,
                cancelFollowUpWaves: false,
                reasonCode: "same_or_earlier_round");
        }

        public static (string Cn, string En) GetPrepPrompt(TurnBasedPrepKind kind)
        {
            switch (kind)
            {
                case TurnBasedPrepKind.BossTelegraph:
                    return (
                        "回合制蓄力预警：将在首领下回合生效，本回合撤出预警区、硬控或用克制元素打断！",
                        "TB Telegraph Prep: Resolves on the boss's next turn. Evacuate, CC-interrupt, or hit elemental counters this round!");

                case TurnBasedPrepKind.BossShadowHunt:
                    return (
                        "暗影狩猎预警：将在欢愉黑暗下回合结算，本回合派队友靠近 3 米内护卫或切断视线！",
                        "Shadow Hunt Prep: Resolves on Playful Darkness's next turn. Guard within 3m with an ally or break LOS this round!");

                case TurnBasedPrepKind.EliteApexTrample:
                    return (
                        "领主践踏蓄力：将在精英下回合爆发，本回合硬控或将其推出预警圈可打断！",
                        "Apex Trample Prep: Resolves on the elite's next turn. Incapacitate or push it out of the circle to interrupt!");

                case TurnBasedPrepKind.EliteDeathEmbers:
                    return (
                        "余烬预警：将在下轮开始时引燃灼烧地面池，本回合及时调整站位！",
                        "Death Embers Prep: Ignites a burning pool at the start of next round. Reposition before the round ends!");

                default:
                    return (string.Empty, string.Empty);
            }
        }
    }
}
