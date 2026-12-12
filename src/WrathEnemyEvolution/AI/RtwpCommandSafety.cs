using Kingmaker.EntitySystem.Entities;
using Kingmaker.UnitLogic.Commands;
using Kingmaker.UnitLogic.Commands.Base;
using Kingmaker.UnitLogic.Parts;
using WrathEnemyEvolution.Core;

namespace WrathEnemyEvolution.AI
{
    /// <summary>
    /// Guards enemy RTwP command issuance against AnimationManager conflicts,
    /// getting-up animations, mounted rider state, and UnitCommands.Run vetoes/queues.
    /// </summary>
    public static class RtwpCommandSafety
    {
        public static bool IsUnitSafeForOverride(UnitEntityData unit)
        {
            if (unit?.View == null || !unit.State.CanAct || unit.IsSleeping || unit.Passive || unit.AiMovementForbidden
                || !unit.IsAIEnabled || unit.Get<UnitPartConfusion>()?.Cmd != null)
                return false;

            if (unit.View.IsGetUp || unit.Commands == null || unit.Commands.HasUniterrapitble())
                return false;

            if (unit.RiderPart != null || unit.SaddledPart != null)
                return false;

            var slots = unit.Commands?.Raw;
            if (slots != null)
            {
                for (int i = 0; i < slots.Length; i++)
                {
                    if (slots[i] is UnitUseAbility cast && cast.IsStarted && !cast.IsFinished && !cast.IsActed)
                        return false;
                }
            }

            return true;
        }

        public static SlotSnapshot BuildSlotSnapshot(UnitEntityData unit)
        {
            var snap = new SlotSnapshot();
            if (unit?.Commands == null)
                return snap;

            // Run() clears the entire queue, including scripted and third-party commands.
            snap.HasOwnQueuedCommand = unit.Commands.Queue.Count > 0;

            var raw = unit.Commands.Raw;
            if (raw != null)
            {
                snap.FreeBusy = IsActive(raw, (int)UnitCommand.CommandType.Free);

                var std = GetActive(raw, (int)UnitCommand.CommandType.Standard);
                if (std != null)
                {
                    snap.StandardBusy = true;
                    snap.StandardIsOwn = std.AiAction != null;
                    snap.StandardIsRunning = std.IsRunning;
                    snap.StandardApproaching = !std.IsStarted && !std.IsUnitCloseEnough();
                    snap.StandardIsAnimated = std is UnitUseAbility || std is UnitAttack;
                }

                var swift = GetActive(raw, (int)UnitCommand.CommandType.Swift);
                if (swift != null)
                {
                    snap.SwiftBusy = true;
                    snap.SwiftIsAnimated = swift is UnitUseAbility || swift is UnitAttack;
                }

                var move = GetActive(raw, (int)UnitCommand.CommandType.Move);
                if (move != null)
                {
                    snap.MoveBusy = true;
                    snap.MoveIsOwn = move.AiAction != null;
                    snap.MoveIsRunning = move.IsRunning;
                    snap.MoveApproaching = !move.IsStarted && !move.IsUnitCloseEnough();
                    snap.MoveIsAnimated = move is UnitUseAbility || move is UnitAttack;
                }
            }

            snap.StandardCooldownRemaining = unit.CombatState?.Cooldown?.StandardAction ?? 0f;
            return snap;
        }

        public static SlotConflict CheckConflict(UnitEntityData unit, ActionSlot requestedSlot, bool requestedIsAnimated)
        {
            return SlotConflictPolicy.CheckConflict(requestedSlot, requestedIsAnimated, BuildSlotSnapshot(unit));
        }

        public static bool RunVerified(UnitEntityData unit, UnitCommand command)
        {
            if (unit?.Commands == null || command == null)
                return false;

            unit.Commands.Run(command);
            return !command.IsFinished && unit.Commands.ContainsOrQueued(command);
        }

        private static UnitCommand GetActive(UnitCommand[] raw, int index)
        {
            if (index < 0 || index >= raw.Length)
                return null;
            var cmd = raw[index];
            return cmd != null && !cmd.IsFinished ? cmd : null;
        }

        private static bool IsActive(UnitCommand[] raw, int index) => GetActive(raw, index) != null;
    }
}
