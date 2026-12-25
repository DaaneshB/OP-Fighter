namespace OPFighter.Core
{
    /// <summary>
    /// Fixed numbers the whole simulation is built on. All game logic uses integers:
    /// time is counted in frames and distance in subpixels.
    /// </summary>
    public static class GameConstants
    {
        /// <summary>Simulation frames per second. Every timing in move data is in these frames.</summary>
        public const int FramesPerSecond = 60;

        /// <summary>Positions and velocities are stored in subpixels: 1 pixel = 100 subpixels.</summary>
        public const int SubpixelsPerPixel = 100;

        /// <summary>Native render resolution (16:9), scaled up by whole numbers.</summary>
        public const int NativeWidth = 384;
        public const int NativeHeight = 216;

        /// <summary>Half the stage width in pixels. Marineford is one and a half screens wide (576 px).</summary>
        public const int StageHalfWidthPx = 288;

        /// <summary>Most distance between the two fighters' centres, so both always fit on screen.</summary>
        public const int MaxSpreadPx = 320;

        /// <summary>Round timer length in seconds.</summary>
        public const int RoundSeconds = 99;

        /// <summary>Rounds needed to win a match (best of 3).</summary>
        public const int RoundsToWin = 2;

        public static int PixelsToSubpixels(int pixels) => pixels * SubpixelsPerPixel;

        /// <summary>Converts subpixels to whole pixels, rounding toward negative infinity so mirrored positions stay symmetric.</summary>
        public static int SubpixelsToPixels(int subpixels)
        {
            int q = subpixels / SubpixelsPerPixel;
            if (subpixels % SubpixelsPerPixel != 0 && subpixels < 0) q--;
            return q;
        }

        public static int SecondsToFrames(int seconds) => seconds * FramesPerSecond;
    }
}
