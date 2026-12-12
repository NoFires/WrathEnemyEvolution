using WrathEnemyEvolution.Core;
using Xunit;

namespace WrathEnemyEvolution.Tests
{
    public sealed class RtwpTickScheduleTests
    {
        [Fact]
        public void StaggerReevaluationsButNeverBlockTheFirstAction()
        {
            var schedule = new RtwpTickSchedule();
            int ticks = 0;
            for (int frame = 0; frame < 10; frame++)
            {
                Assert.True(schedule.Allow("idle", false, true));
                if (schedule.Allow("busy", true, false))
                    ticks++;
                schedule.Advance();
            }
            Assert.Equal(1, ticks);
            Assert.Equal(2, schedule.ActiveCount);
        }

        [Fact]
        public void PersistentOverrunStillServesDeferredEnemiesOnceInOrder()
        {
            var schedule = new RtwpTickSchedule();
            Assert.False(schedule.Allow("first", true, true));
            Assert.False(schedule.Allow("first", true, true));
            Assert.False(schedule.Allow("second", true, true));
            Assert.Equal(2, schedule.DeferredCount);
            schedule.Advance();
            Assert.True(schedule.Allow("first", true, true));
            Assert.False(schedule.Allow("second", true, true));
            schedule.Advance();
            Assert.True(schedule.Allow("second", true, true));
            Assert.Equal(0, schedule.DeferredCount);
        }

        [Fact]
        public void OverflowLeavesTheNativeTickAvailable()
        {
            var schedule = new RtwpTickSchedule();
            for (int i = 0; i < 128; i++)
                Assert.False(schedule.Allow(i.ToString(), true, true));
            Assert.True(schedule.Allow("overflow", true, true));
            Assert.Equal(128, schedule.DeferredCount);
        }
    }
}
