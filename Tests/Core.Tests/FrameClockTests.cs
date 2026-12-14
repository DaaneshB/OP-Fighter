using OPFighter.Core;
using Xunit;

namespace OPFighter.Core.Tests
{
    public class FrameClockTests
    {
        [Fact]
        public void Less_than_one_frame_runs_no_steps()
        {
            var clock = new FrameClock();
            Assert.Equal(0, clock.Advance(FrameClock.MicrosecondsPerFrame - 1));
        }

        [Fact]
        public void Exactly_one_frame_runs_one_step()
        {
            var clock = new FrameClock();
            Assert.Equal(1, clock.Advance(FrameClock.MicrosecondsPerFrame));
            Assert.Equal(0, clock.Accumulated);
        }

        [Fact]
        public void Leftover_time_carries_into_the_next_update()
        {
            var clock = new FrameClock();
            long half = FrameClock.MicrosecondsPerFrame / 2;
            Assert.Equal(0, clock.Advance(half));
            Assert.Equal(1, clock.Advance(FrameClock.MicrosecondsPerFrame - half));
        }

        [Fact]
        public void One_second_of_updates_at_144hz_runs_60_steps()
        {
            var clock = new FrameClock();
            int steps = 0;
            long elapsed = 0;
            // 144 rendered frames spread across one second, integer-rounded.
            for (int i = 1; i <= 144; i++)
            {
                long now = 1_000_000L * i / 144;
                steps += clock.Advance(now - elapsed);
                elapsed = now;
            }
            Assert.InRange(steps, 59, 60);
        }

        [Fact]
        public void Long_stall_is_capped_and_backlog_dropped()
        {
            var clock = new FrameClock();
            Assert.Equal(FrameClock.MaxStepsPerUpdate, clock.Advance(1_000_000));
            Assert.Equal(0, clock.Accumulated);
        }

        [Fact]
        public void Negative_time_is_ignored()
        {
            var clock = new FrameClock();
            Assert.Equal(0, clock.Advance(-5000));
            Assert.Equal(0, clock.Accumulated);
        }
    }
}
