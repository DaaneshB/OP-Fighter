namespace OPFighter.Core.Input
{
    /// <summary>
    /// Finds classic motions in an <see cref="InputBuffer"/>.
    ///
    /// The buffer is first reduced to direction changes (holding down-forward is one event, not many),
    /// then each motion's steps are matched newest-first. Steps are lenient: a cardinal step
    /// (2, 4, 6) also accepts the diagonals next to it, so 1-3-6 still counts as a quarter-circle.
    /// Diagonal steps (1, 3) must be exact.
    /// </summary>
    public static class MotionDetector
    {
        private static readonly int[] QcfSteps = { 2, 3, 6 };
        private static readonly int[] QcbSteps = { 2, 1, 4 };
        private static readonly int[] DpSteps = { 6, 2, 3 };
        private static readonly int[] DoubleQcfSteps = { 2, 3, 6, 2, 3, 6 };

        /// <summary>True if <paramref name="motion"/> was completed within its window, ending at or before <paramref name="endFramesAgo"/>.</summary>
        public static bool Detect(InputBuffer buffer, Motion motion, bool facingRight, int endFramesAgo = 0)
        {
            switch (motion)
            {
                case Motion.Qcf: return Match(buffer, QcfSteps, InputWindows.Qcf, facingRight, endFramesAgo);
                case Motion.Qcb: return Match(buffer, QcbSteps, InputWindows.Qcb, facingRight, endFramesAgo);
                case Motion.Dp: return Match(buffer, DpSteps, InputWindows.Dp, facingRight, endFramesAgo);
                case Motion.DoubleQcf: return Match(buffer, DoubleQcfSteps, InputWindows.DoubleQcf, facingRight, endFramesAgo);
                case Motion.Charge: return Charge(buffer, facingRight, endFramesAgo);
                default: return false;
            }
        }

        /// <summary>Frames allowed between the two taps of a dash.</summary>
        public const int DashTapWindow = 12;

        /// <summary>
        /// A dash: forward (or back) pressed this frame, released, and pressed before within
        /// <see cref="DashTapWindow"/> frames. Only the exact cardinal direction counts, so
        /// rolling through down-forward doesn't dash.
        /// </summary>
        public static bool DoubleTap(InputBuffer buffer, int direction, bool facingRight)
        {
            if (buffer.Count < 3) return false;
            if (buffer.Numpad(0, facingRight) != direction || buffer.Numpad(1, facingRight) == direction) return false;
            for (int f = 2; f <= DashTapWindow && f < buffer.Count; f++)
                if (buffer.Numpad(f, facingRight) == direction) return true;
            return false;
        }

        /// <summary>Does a buffered direction satisfy a motion step?</summary>
        public static bool StepMatches(int step, int dir)
        {
            if (step == dir) return true;
            switch (step)
            {
                case 2: return dir == 1 || dir == 3;
                case 4: return dir == 1 || dir == 7;
                case 6: return dir == 3 || dir == 9;
                case 8: return dir == 7 || dir == 9;
                default: return false;
            }
        }

        private static bool Match(InputBuffer buffer, int[] steps, int window, bool facingRight, int end)
        {
            int step = steps.Length - 1;
            int f = end;
            int last = end + window; // oldest frame (frames ago) the motion may start on
            int prevDir = -1;

            // Walk back through direction-change events, newest first.
            while (f <= last && f < buffer.Count)
            {
                int dir = buffer.Numpad(f, facingRight);
                // Only the newest frame of each held direction is an event.
                bool isEvent = dir != prevDir;
                prevDir = dir;

                if (isEvent && StepMatches(steps[step], dir))
                {
                    step--;
                    if (step < 0) return true;
                    // The next (earlier) step must be a different event, so skip the rest of this hold.
                    while (f + 1 <= last && f + 1 < buffer.Count && buffer.Numpad(f + 1, facingRight) == dir) f++;
                }
                f++;
            }
            return false;
        }

        private static bool Charge(InputBuffer buffer, bool facingRight, int end)
        {
            // Find forward within the release window.
            int fwd = -1;
            for (int f = end; f <= end + InputWindows.ChargeRelease && f < buffer.Count; f++)
            {
                if (FrameInput.IsForward(buffer.Numpad(f, facingRight))) { fwd = f; break; }
            }
            if (fwd < 0) return false;

            // Find the newest back frame before that forward, still inside the release window.
            int backEnd = -1;
            for (int f = fwd + 1; f <= end + InputWindows.ChargeRelease + 1 && f < buffer.Count; f++)
            {
                if (FrameInput.IsBack(buffer.Numpad(f, facingRight))) { backEnd = f; break; }
            }
            if (backEnd < 0) return false;

            // Count consecutive back frames from there.
            int held = 0;
            for (int f = backEnd; f < buffer.Count && FrameInput.IsBack(buffer.Numpad(f, facingRight)); f++)
                held++;
            return held >= InputWindows.ChargeHold;
        }
    }
}
