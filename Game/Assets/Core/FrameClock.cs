namespace OPFighter.Core
{
    /// <summary>
    /// Turns real elapsed time into a whole number of fixed 60 FPS simulation steps.
    /// The Unity MatchRunner feeds it the time since the last rendered frame; it never
    /// affects game results, only how many times Match.Step is called.
    /// Time is in microseconds so the accumulator stays an integer.
    /// </summary>
    public sealed class FrameClock
    {
        /// <summary>Length of one frame in microseconds (1,000,000 / 60, rounded down).</summary>
        public const long MicrosecondsPerFrame = 1_000_000L / GameConstants.FramesPerSecond;

        /// <summary>Most steps run for one rendered frame. Beyond this the game slows down instead of freezing.</summary>
        public const int MaxStepsPerUpdate = 4;

        private long _accumulated;

        /// <summary>Time carried over toward the next step, in microseconds.</summary>
        public long Accumulated => _accumulated;

        /// <summary>Adds elapsed time and returns how many simulation steps to run now.</summary>
        public int Advance(long elapsedMicroseconds)
        {
            if (elapsedMicroseconds > 0) _accumulated += elapsedMicroseconds;

            int steps = 0;
            while (_accumulated >= MicrosecondsPerFrame && steps < MaxStepsPerUpdate)
            {
                _accumulated -= MicrosecondsPerFrame;
                steps++;
            }

            // After a long stall (debugger pause, tab in background), drop the backlog
            // rather than fast-forwarding the match.
            if (steps == MaxStepsPerUpdate && _accumulated >= MicrosecondsPerFrame)
                _accumulated = 0;

            return steps;
        }

        public void Reset() => _accumulated = 0;
    }
}
