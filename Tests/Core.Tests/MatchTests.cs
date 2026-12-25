using System;
using OPFighter.Core.Input;
using OPFighter.Core.Simulation;
using Xunit;

namespace OPFighter.Core.Tests
{
    public class MatchTests
    {
        private static readonly MatchSettings Settings = new MatchSettings
        {
            CharacterP1 = 0, CharacterP2 = 1,
            SchemeP1 = ControlScheme.Classic, SchemeP2 = ControlScheme.Simplified,
        };

        private static Match NewMatch()
        {
            var p2 = TestData.Placeholder();
            p2.Health = 990;
            return new Match(Settings, TestData.Placeholder(), p2);
        }

        /// <summary>Deterministic pseudo-random inputs (xorshift), so tests don't depend on System.Random.</summary>
        private static byte[] RandomInputs(uint seed, int frames)
        {
            var inputs = new byte[frames];
            uint x = seed;
            for (int i = 0; i < frames; i++)
            {
                x ^= x << 13; x ^= x >> 17; x ^= x << 5;
                inputs[i] = (byte)x;
            }
            return inputs;
        }

        private static uint Run(byte[] p1, byte[] p2)
        {
            var m = NewMatch();
            for (int i = 0; i < p1.Length; i++) m.Step(p1[i], p2[i]);
            return m.State.ComputeHash();
        }

        [Fact]
        public void New_match_starts_in_fight_with_full_timer_facing_each_other()
        {
            var m = NewMatch();
            Assert.Equal(MatchPhase.Fight, m.State.Phase);
            Assert.Equal(99 * 60, m.State.RoundTimer);
            Assert.True(m.State.P1.FacingRight);
            Assert.False(m.State.P2.FacingRight);
            Assert.True(m.State.P1.PosX < 0 && m.State.P2.PosX > 0);
            Assert.Equal(1000, m.State.P1.Health);
            Assert.Equal(990, m.State.P2.Health);
        }

        [Fact]
        public void Same_inputs_always_give_the_same_hash()
        {
            var p1 = RandomInputs(1, 3000);
            var p2 = RandomInputs(2, 3000);
            Assert.Equal(Run(p1, p2), Run(p1, p2));
        }

        [Fact]
        public void Different_inputs_give_a_different_hash()
        {
            var p1 = RandomInputs(1, 600);
            var p2 = RandomInputs(2, 600);
            var p2b = (byte[])p2.Clone();
            p2b[595] ^= FrameInput.L; // inside the 60-frame input buffer at the end
            Assert.NotEqual(Run(p1, p2), Run(p1, p2b));
        }

        [Fact]
        public void Saved_state_resumes_identically()
        {
            var p1 = RandomInputs(7, 1200);
            var p2 = RandomInputs(8, 1200);

            var a = NewMatch();
            for (int i = 0; i < 500; i++) a.Step(p1[i], p2[i]);
            var saved = a.State.Clone();
            for (int i = 500; i < 1200; i++) a.Step(p1[i], p2[i]);

            var b = NewMatch();
            b.State.CopyFrom(saved);
            for (int i = 500; i < 1200; i++) b.Step(p1[i], p2[i]);

            Assert.Equal(a.State.ComputeHash(), b.State.ComputeHash());
        }

        [Fact]
        public void Clone_is_independent_of_the_original()
        {
            var m = NewMatch();
            m.Step(0, 0);
            var saved = m.State.Clone();
            uint before = saved.ComputeHash();
            m.Step(FrameInput.L, FrameInput.S);
            Assert.Equal(before, saved.ComputeHash());
            Assert.NotEqual(before, m.State.ComputeHash());
        }

        [Fact]
        public void Round_times_out_after_99_seconds()
        {
            var m = NewMatch();
            for (int i = 0; i < 99 * 60 - 1; i++) m.Step(0, 0);
            Assert.Equal(MatchPhase.Fight, m.State.Phase);
            Assert.Equal(1, m.State.RoundTimer);
            m.Step(0, 0);
            Assert.Equal(MatchPhase.TimeOut, m.State.Phase);
            Assert.Equal(0, m.State.RoundTimer);
        }

        [Fact]
        public void Freeze_stops_the_timer_but_still_buffers_input()
        {
            var m = NewMatch();
            m.State.FreezeFrames = 3;
            int timer = m.State.RoundTimer;
            foreach (var raw in InputScript.Frames("2 3 6", true)) m.Step(raw, 0);
            Assert.Equal(timer, m.State.RoundTimer);
            Assert.Equal(0, m.State.FreezeFrames);
            Assert.Equal(3, m.State.Frame);

            // The motion entered during the freeze comes out on the first free frame.
            m.Step(InputScript.Raw(6, "L", true), 0);
            Assert.Equal(CommandKind.Special, m.State.P1.LastCommand.Kind);
            Assert.Equal(Motion.Qcf, m.State.P1.LastCommand.Motion);
            Assert.Equal(timer - 1, m.State.RoundTimer);
        }

        [Fact]
        public void Each_player_is_read_with_their_own_facing_and_scheme()
        {
            var m = NewMatch();
            var p1 = InputScript.Frames("5 2 3 6L", facingRight: true);
            var p2 = InputScript.Frames("5 5 5 6S", facingRight: false);
            using var e1 = p1.GetEnumerator();
            using var e2 = p2.GetEnumerator();
            while (e1.MoveNext() && e2.MoveNext()) m.Step(e1.Current, e2.Current);

            Assert.Equal(Motion.Qcf, m.State.P1.LastCommand.Motion);
            Assert.Equal(SimplifiedSlot.Forward, m.State.P2.LastCommand.Slot);
            Assert.True(m.State.P2.LastCommand.IsSimplified);
        }
    }
}
