using WrathEnemyEvolution.Core;
using Xunit;

namespace WrathEnemyEvolution.Tests
{
    public sealed class SlotConflictPolicyTests
    {
        [Fact]
        public void MoveCannotReplacePendingScriptedStandard()
        {
            var snap = new SlotSnapshot { StandardBusy = true };
            Assert.NotEqual(SlotConflict.None, SlotConflictPolicy.CheckConflict(ActionSlot.Move, false, snap));
        }

        [Fact]
        public void CheckConflict_OwnQueuedCommand_AlwaysBlocks()
        {
            var snap = new SlotSnapshot { HasOwnQueuedCommand = true };

            Assert.Equal(SlotConflict.OwnQueuedCommand, SlotConflictPolicy.CheckConflict(ActionSlot.Move, requestedIsAnimated: false, snap));
            Assert.Equal(SlotConflict.OwnQueuedCommand, SlotConflictPolicy.CheckConflict(ActionSlot.Swift, requestedIsAnimated: true, snap));
        }

        [Fact]
        public void CheckConflict_MoveOverOwnStandard_ReturnsPairedStandardMoveOwn()
        {
            var snap = new SlotSnapshot
            {
                StandardBusy = true,
                StandardIsOwn = true,
                StandardIsRunning = false,
                StandardIsAnimated = true
            };

            var conflict = SlotConflictPolicy.CheckConflict(ActionSlot.Move, requestedIsAnimated: false, snap);

            Assert.Equal(SlotConflict.PairedStandardMoveOwn, conflict);
        }

        [Fact]
        public void CheckConflict_ApproachingForeignStandard_BlocksMoveAndSwift()
        {
            var snap = new SlotSnapshot
            {
                StandardBusy = true,
                StandardIsOwn = false,
                StandardApproaching = true,
                StandardIsAnimated = true
            };

            Assert.Equal(SlotConflict.ApproachingOccupant, SlotConflictPolicy.CheckConflict(ActionSlot.Move, requestedIsAnimated: false, snap));
            Assert.Equal(SlotConflict.ApproachingOccupant, SlotConflictPolicy.CheckConflict(ActionSlot.Swift, requestedIsAnimated: true, snap));
        }

        [Fact]
        public void CheckConflict_SwiftOverPendingAnimatedStandard_ChecksCooldownThreshold()
        {
            var shortCd = new SlotSnapshot
            {
                StandardBusy = true,
                StandardIsRunning = false,
                StandardIsAnimated = true,
                StandardCooldownRemaining = 2.0f
            };
            var safeCd = new SlotSnapshot
            {
                StandardBusy = true,
                StandardIsRunning = false,
                StandardIsAnimated = true,
                StandardCooldownRemaining = 3.2f
            };

            Assert.Equal(SlotConflict.SwiftCooldownTooShort, SlotConflictPolicy.CheckConflict(ActionSlot.Swift, requestedIsAnimated: true, shortCd));
            Assert.Equal(SlotConflict.None, SlotConflictPolicy.CheckConflict(ActionSlot.Swift, requestedIsAnimated: true, safeCd));
        }

        [Fact]
        public void CheckConflict_TwoAnimatedCommandsRunning_ReturnsAnimatedOverlap()
        {
            var snap = new SlotSnapshot
            {
                StandardBusy = true,
                StandardIsRunning = true,
                StandardIsAnimated = true
            };

            Assert.Equal(SlotConflict.AnimatedOverlap, SlotConflictPolicy.CheckConflict(ActionSlot.Swift, requestedIsAnimated: true, snap));
        }

        [Fact]
        public void CheckConflict_FreeSlotWhenClear_ReturnsNone()
        {
            var snap = new SlotSnapshot();
            Assert.Equal(SlotConflict.None, SlotConflictPolicy.CheckConflict(ActionSlot.Standard, requestedIsAnimated: true, snap));
            Assert.Equal(SlotConflict.None, SlotConflictPolicy.CheckConflict(ActionSlot.Free, requestedIsAnimated: false, snap));
        }
    }
}
