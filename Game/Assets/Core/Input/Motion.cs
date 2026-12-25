namespace OPFighter.Core.Input
{
    /// <summary>Classic special-move motions, in numpad notation relative to facing.</summary>
    public enum Motion : byte
    {
        None = 0,
        /// <summary>Quarter-circle forward: 2 3 6.</summary>
        Qcf,
        /// <summary>Quarter-circle back: 2 1 4.</summary>
        Qcb,
        /// <summary>Dragon punch: 6 2 3.</summary>
        Dp,
        /// <summary>Hold back, then forward.</summary>
        Charge,
        /// <summary>Two quarter-circles forward: 2 3 6 2 3 6. Used for supers.</summary>
        DoubleQcf,
    }

    /// <summary>Input leniency, in frames. Tuned here only, never in the detector.</summary>
    public static class InputWindows
    {
        /// <summary>Frames from the first direction of a QCF or QCB to the button press.</summary>
        public const int Qcf = 12;
        public const int Qcb = 12;
        public const int Dp = 14;
        public const int DoubleQcf = 20;

        /// <summary>Back must be held this many frames in a row for a charge move.</summary>
        public const int ChargeHold = 40;

        /// <summary>Most frames allowed between releasing back and the button press.</summary>
        public const int ChargeRelease = 10;

        /// <summary>A button counts as pressed for a command if pressed this frame or this many frames before.</summary>
        public const int ButtonBuffer = 3;

        /// <summary>Two buttons count as pressed together if their presses are at most this many frames apart.</summary>
        public const int ButtonPair = 3;
    }
}
