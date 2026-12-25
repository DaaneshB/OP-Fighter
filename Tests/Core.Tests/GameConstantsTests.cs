using OPFighter.Core;
using Xunit;

namespace OPFighter.Core.Tests
{
    public class GameConstantsTests
    {
        [Fact]
        public void Native_resolution_is_16_by_9()
        {
            Assert.Equal(GameConstants.NativeWidth * 9, GameConstants.NativeHeight * 16);
        }

        [Fact]
        public void Round_timer_is_99_seconds_of_frames()
        {
            Assert.Equal(5940, GameConstants.SecondsToFrames(GameConstants.RoundSeconds));
        }

        [Theory]
        [InlineData(0, 0)]
        [InlineData(150, 1)]
        [InlineData(199, 1)]
        [InlineData(200, 2)]
        [InlineData(-1, -1)]
        [InlineData(-100, -1)]
        [InlineData(-150, -2)]
        public void Subpixels_round_down_to_pixels(int subpixels, int pixels)
        {
            Assert.Equal(pixels, GameConstants.SubpixelsToPixels(subpixels));
        }

        [Fact]
        public void Pixels_round_trip_through_subpixels()
        {
            for (int px = -400; px <= 400; px++)
                Assert.Equal(px, GameConstants.SubpixelsToPixels(GameConstants.PixelsToSubpixels(px)));
        }
    }
}
