namespace WrathEnemyEvolution.Core
{
    public enum ActionSlot
    {
        Free = 0,
        Standard = 1,
        Swift = 2,
        Move = 3
    }

    public enum SlotConflict
    {
        None = 0,
        SameSlotBusy = 1,
        PairedStandardMoveOwn = 2,
        ApproachingOccupant = 3,
        OwnQueuedCommand = 4,
        AnimatedOverlap = 5,
        SwiftCooldownTooShort = 6,
        PairedSlotBusy = 7
    }

    public sealed class SlotSnapshot
    {
        public bool HasOwnQueuedCommand { get; set; }
        public bool FreeBusy { get; set; }
        public bool StandardBusy { get; set; }
        public bool StandardIsOwn { get; set; }
        public bool StandardIsRunning { get; set; }
        public bool StandardApproaching { get; set; }
        public bool StandardIsAnimated { get; set; }
        public float StandardCooldownRemaining { get; set; }
        public bool SwiftBusy { get; set; }
        public bool SwiftIsAnimated { get; set; }
        public bool MoveBusy { get; set; }
        public bool MoveIsOwn { get; set; }
        public bool MoveIsRunning { get; set; }
        public bool MoveApproaching { get; set; }
        public bool MoveIsAnimated { get; set; }
    }

    /// <summary>
    /// Models WOTR's RTwP command slot interactions (adapted cleanly from MIT Wrath Tactics semantics):
    /// Standard and Move are paired; UnitCommands.Run clears Commands.Queue; two animated commands
    /// cannot overlap without AnimationManager self-interrupting.
    /// </summary>
    public static class SlotConflictPolicy
    {
        public const float SwiftOverPendingStandardMinCooldownSeconds = 2.5f;

        public static SlotConflict CheckConflict(
            ActionSlot requestedSlot,
            bool requestedIsAnimated,
            SlotSnapshot state)
        {
            if (state == null)
                return SlotConflict.None;

            if (state.HasOwnQueuedCommand)
                return SlotConflict.OwnQueuedCommand;

            if (IsSameSlotBusy(requestedSlot, state))
                return SlotConflict.SameSlotBusy;

            if (requestedSlot == ActionSlot.Move && state.StandardBusy)
            {
                if (state.StandardIsOwn)
                    return SlotConflict.PairedStandardMoveOwn;
                if (state.StandardApproaching)
                    return SlotConflict.ApproachingOccupant;
                return state.StandardIsRunning && requestedIsAnimated && state.StandardIsAnimated
                    ? SlotConflict.AnimatedOverlap
                    : SlotConflict.PairedSlotBusy;
            }

            if (requestedSlot == ActionSlot.Standard && state.MoveBusy)
            {
                if (state.MoveIsOwn)
                    return SlotConflict.PairedStandardMoveOwn;
                if (state.MoveApproaching)
                    return SlotConflict.ApproachingOccupant;
                if (requestedIsAnimated && state.MoveIsAnimated && state.MoveIsRunning)
                    return SlotConflict.AnimatedOverlap;
                return SlotConflict.PairedSlotBusy;
            }

            if (requestedSlot == ActionSlot.Swift && state.StandardBusy)
            {
                if (state.StandardApproaching)
                    return SlotConflict.ApproachingOccupant;

                if (requestedIsAnimated && state.StandardIsAnimated)
                {
                    if (state.StandardIsRunning)
                        return SlotConflict.AnimatedOverlap;

                    if (state.StandardCooldownRemaining <= SwiftOverPendingStandardMinCooldownSeconds)
                        return SlotConflict.SwiftCooldownTooShort;
                }
            }

            if (requestedIsAnimated && requestedSlot != ActionSlot.Swift && state.SwiftBusy && state.SwiftIsAnimated)
            {
                return SlotConflict.AnimatedOverlap;
            }

            return SlotConflict.None;
        }

        private static bool IsSameSlotBusy(ActionSlot slot, SlotSnapshot state)
        {
            switch (slot)
            {
                case ActionSlot.Free:
                    return state.FreeBusy;
                case ActionSlot.Standard:
                    return state.StandardBusy;
                case ActionSlot.Swift:
                    return state.SwiftBusy;
                case ActionSlot.Move:
                    return state.MoveBusy;
                default:
                    return false;
            }
        }
    }
}
