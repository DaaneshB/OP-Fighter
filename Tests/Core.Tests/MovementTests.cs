using System.Collections.Generic;
using OPFighter.Core.Data;
using OPFighter.Core.Input;
using OPFighter.Core.Simulation;
using Xunit;

namespace OPFighter.Core.Tests
{
    public class MovementTests
    {
        private const int Px = GameConstants.SubpixelsPerPixel;
        private static readonly CharacterData D = TestData.Placeholder();

        private static Match NewMatch(int p1X = -70, int p2X = 70)
        {
            var m = new Match(new MatchSettings(), D, D);
            m.State.P1.PosX = p1X * Px;
            m.State.P2.PosX = p2X * Px;
            return m;
        }

        /// <summary>Runs P1's script (relative to P1's facing at the start); P2 stands still.</summary>
        private static void Run(Match m, string p1Script)
        {
            foreach (var raw in InputScript.Frames(p1Script, m.State.P1.FacingRight)) m.Step(raw, 0);
        }

        private static void Idle(Match m, int frames) { for (int i = 0; i < frames; i++) m.Step(0, 0); }

        [Fact]
        public void Walking_forward_and_back_use_data_speeds()
        {
            var m = NewMatch();
            int x0 = m.State.P1.PosX;
            Run(m, "6*10");
            Assert.Equal(StateIds.WalkForward, m.State.P1.StateId);
            Assert.Equal(x0 + 10 * D.WalkForward, m.State.P1.PosX);

            Run(m, "4*10");
            Assert.Equal(x0 + 10 * D.WalkForward - 10 * D.WalkBack, m.State.P1.PosX);
        }

        [Fact]
        public void Crouching_stops_movement()
        {
            var m = NewMatch();
            int x0 = m.State.P1.PosX;
            Run(m, "3*10 2*5");
            Assert.Equal(StateIds.Crouch, m.State.P1.StateId);
            Assert.Equal(x0, m.State.P1.PosX);
            Run(m, "5");
            Assert.Equal(StateIds.Idle, m.State.P1.StateId);
        }

        [Fact]
        public void Forward_dash_covers_its_distance_then_returns_to_idle()
        {
            var m = NewMatch(-150, 150);
            int x0 = m.State.P1.PosX;
            Run(m, "6 5 6");
            Assert.Equal(StateIds.DashForward, m.State.P1.StateId);
            Idle(m, D.DashForward.Frames + 1);
            Assert.Equal(StateIds.Idle, m.State.P1.StateId);
            // One frame of walking from the first tap, then the dash's moving frames.
            Assert.Equal(x0 + D.WalkForward + D.DashForward.MoveFrames * D.DashForward.Speed, m.State.P1.PosX);
        }

        [Fact]
        public void Back_dash_moves_away()
        {
            var m = NewMatch(-100, 100);
            int x0 = m.State.P1.PosX;
            Run(m, "4 5 4");
            Assert.Equal(StateIds.DashBack, m.State.P1.StateId);
            Idle(m, D.DashBack.Frames + 1);
            Assert.True(m.State.P1.PosX < x0 - D.DashBack.MoveFrames * D.DashBack.Speed);
        }

        [Fact]
        public void Slow_double_tap_is_not_a_dash()
        {
            var m = NewMatch();
            Run(m, "6 5*12 6");
            Assert.Equal(StateIds.WalkForward, m.State.P1.StateId);
        }

        [Fact]
        public void Neutral_jump_arc_is_symmetric_and_lands_where_it_started()
        {
            var m = NewMatch();
            int x0 = m.State.P1.PosX;
            Run(m, "8");
            var heights = new List<int>();
            int startup = 1;
            while (m.State.P1.StateId == StateIds.JumpStart) { m.Step(0, 0); startup++; }
            Assert.Equal(D.JumpStartup, startup);
            while (m.State.P1.StateId == StateIds.Air)
            {
                heights.Add(m.State.P1.PosY);
                m.Step(0, 0);
            }
            Assert.Equal(StateIds.Landing, m.State.P1.StateId);
            Assert.Equal(0, m.State.P1.PosY);
            Assert.Equal(x0, m.State.P1.PosX);

            // Apex is the jump velocity squared over twice gravity, within one frame of rounding.
            int apex = 0;
            foreach (int h in heights) if (h > apex) apex = h;
            int expected = D.JumpVelocity * D.JumpVelocity / (2 * D.Gravity);
            Assert.InRange(apex, expected - D.JumpVelocity, expected + D.JumpVelocity);

            // Air time is about 2 * velocity / gravity frames.
            Assert.InRange(heights.Count, 2 * D.JumpVelocity / D.Gravity - 2, 2 * D.JumpVelocity / D.Gravity + 2);

            Idle(m, D.JumpLanding);
            Assert.Equal(StateIds.Idle, m.State.P1.StateId);
        }

        [Fact]
        public void Forward_and_back_jumps_travel_their_speed_for_the_whole_air_time()
        {
            var m = NewMatch(-150, 150);
            int x0 = m.State.P1.PosX;
            int air = AirFrames(m, "9");
            Assert.Equal(x0 + air * D.JumpForwardSpeed, m.State.P1.PosX);

            var b = NewMatch(-50, 150);
            x0 = b.State.P1.PosX;
            air = AirFrames(b, "7");
            Assert.Equal(x0 - air * D.JumpBackSpeed, b.State.P1.PosX);
        }

        /// <summary>Jumps and counts the frames that moved: from the take-off frame to the landing frame.</summary>
        private static int AirFrames(Match m, string jump)
        {
            Run(m, jump);
            int frames = 0;
            while (m.State.P1.StateId != StateIds.Landing)
            {
                m.Step(0, 0);
                if (m.State.P1.StateId == StateIds.Air || m.State.P1.StateId == StateIds.Landing) frames++;
            }
            return frames;
        }

        [Fact]
        public void Jump_direction_is_locked_at_take_off()
        {
            var m = NewMatch(-150, 150);
            Run(m, "9 5*3");
            Assert.Equal(StateIds.Air, m.State.P1.StateId);
            int velX = m.State.P1.VelX;
            Run(m, "4*10");
            Assert.Equal(velX, m.State.P1.VelX);
        }

        [Fact]
        public void Walls_stop_walking()
        {
            var m = NewMatch(-250, -100);
            Run(m, "4*200");
            Assert.Equal(-Pushing.WallLimit(D), m.State.P1.PosX);
        }

        [Fact]
        public void Fighters_cannot_walk_through_each_other()
        {
            var m = NewMatch(-60, 60);
            Run(m, "6*200");
            int gap = m.State.P2.PosX - m.State.P1.PosX;
            Assert.Equal(D.PushWidth * Px, gap);
            Assert.True(m.State.P1.FacingRight);
        }

        [Fact]
        public void Walking_into_a_cornered_opponent_stops_at_the_pushbox()
        {
            int limit = Pushing.WallLimit(D) / Px;
            var m = NewMatch(limit - 100, limit);
            Run(m, "6*200");
            Assert.Equal(Pushing.WallLimit(D), m.State.P2.PosX);
            Assert.Equal(Pushing.WallLimit(D) - D.PushWidth * Px, m.State.P1.PosX);
        }

        [Fact]
        public void Forward_jump_crosses_over_a_close_opponent_and_turns_around_on_landing()
        {
            var m = NewMatch(-50, 50);
            Run(m, "9");
            while (m.State.P1.StateId != StateIds.Landing) m.Step(0, 0);
            Assert.True(m.State.P1.PosX > m.State.P2.PosX, "P1 should land on the other side");
            Assert.False(m.State.P1.FacingRight, "P1 turns to face P2 once landed");
            Assert.True(m.State.P2.FacingRight, "P2 turns to face P1");
        }

        [Fact]
        public void Fighters_cannot_be_farther_apart_than_the_screen_allows()
        {
            var m = NewMatch(-150, 150);
            for (int i = 0; i < 300; i++)
                m.Step(InputScript.Raw(4, "", true), InputScript.Raw(4, "", false));
            int dist = m.State.P2.PosX - m.State.P1.PosX;
            Assert.Equal(GameConstants.MaxSpreadPx * Px, dist);
        }

        [Fact]
        public void Walking_away_alone_is_stopped_by_the_spread_limit_without_dragging_the_opponent()
        {
            var m = NewMatch(-150, 150);
            int p2x = m.State.P2.PosX;
            Run(m, "4*300");
            Assert.Equal(p2x, m.State.P2.PosX);
            Assert.Equal(p2x - GameConstants.MaxSpreadPx * Px, m.State.P1.PosX);
        }

        [Fact]
        public void Movement_is_deterministic_under_random_inputs()
        {
            uint Run2()
            {
                var m = NewMatch();
                uint x = 12345;
                for (int i = 0; i < 5000; i++)
                {
                    x ^= x << 13; x ^= x >> 17; x ^= x << 5;
                    m.Step((byte)(x & FrameInput.DirectionMask), (byte)((x >> 8) & FrameInput.DirectionMask));
                    int limit = Pushing.WallLimit(D);
                    Assert.InRange(m.State.P1.PosX, -limit, limit);
                    Assert.InRange(m.State.P2.PosX, -limit, limit);
                    Assert.True(m.State.P1.PosY >= 0 && m.State.P2.PosY >= 0);
                }
                return m.State.ComputeHash();
            }
            Assert.Equal(Run2(), Run2());
        }
    }
}
