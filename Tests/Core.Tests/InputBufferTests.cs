using OPFighter.Core.Input;
using Xunit;

namespace OPFighter.Core.Tests
{
    public class InputBufferTests
    {
        [Theory]
        [InlineData(true, false, false, false, true, 8)]
        [InlineData(false, true, false, true, true, 3)]   // down + right facing right = down-forward
        [InlineData(false, true, false, true, false, 1)]  // down + right facing left = down-back
        [InlineData(false, false, true, true, true, 5)]   // left + right cancel out
        [InlineData(true, true, false, false, true, 5)]   // up + down cancel out
        [InlineData(false, false, true, false, true, 4)]
        public void Screen_directions_become_numpad_relative_to_facing(bool up, bool down, bool left, bool right, bool facingRight, int numpad)
        {
            byte input = FrameInput.Make(up, down, left, right, false, false, false, false);
            Assert.Equal(numpad, FrameInput.ToNumpad(input, facingRight));
        }

        [Fact]
        public void Script_round_trips_every_direction_both_facings()
        {
            for (int n = 1; n <= 9; n++)
            {
                Assert.Equal(n, FrameInput.ToNumpad(InputScript.Raw(n, "", true), true));
                Assert.Equal(n, FrameInput.ToNumpad(InputScript.Raw(n, "", false), false));
            }
        }

        [Fact]
        public void Get_reads_newest_first_and_neutral_past_the_end()
        {
            var b = InputScript.Buffer("2 3 6");
            Assert.Equal(6, b.Numpad(0, true));
            Assert.Equal(3, b.Numpad(1, true));
            Assert.Equal(2, b.Numpad(2, true));
            Assert.Equal(0, b.Get(3));
            Assert.Equal(0, b.Get(-1));
        }

        [Fact]
        public void Buffer_keeps_only_the_last_60_frames()
        {
            var b = InputScript.Buffer("2*10 6*60");
            Assert.Equal(InputBuffer.Capacity, b.Count);
            for (int f = 0; f < InputBuffer.Capacity; f++) Assert.Equal(6, b.Numpad(f, true));
        }

        [Fact]
        public void Pressed_is_only_the_first_frame_of_a_hold()
        {
            var b = InputScript.Buffer("5 5L 5L 5L");
            Assert.False(b.Pressed(FrameInput.L, 0));
            Assert.True(b.Pressed(FrameInput.L, 2));
            Assert.Equal(2, b.LastPress(FrameInput.L, 5));
            Assert.Equal(-1, b.LastPress(FrameInput.L, 2));
        }

        [Fact]
        public void CopyFrom_makes_an_identical_independent_buffer()
        {
            var a = InputScript.Buffer("2 3 6L");
            var b = new InputBuffer();
            b.CopyFrom(a);
            a.Push(0);
            Assert.Equal(6, b.Numpad(0, true));
            Assert.Equal(3, b.Count);
        }
    }
}
