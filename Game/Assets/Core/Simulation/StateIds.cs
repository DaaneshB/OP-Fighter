namespace OPFighter.Core.Simulation
{
    /// <summary>
    /// Built-in movement states shared by every character. Attack moves loaded from data
    /// will use ids from <see cref="FirstMove"/> up.
    /// </summary>
    public static class StateIds
    {
        public const int Idle = 0;
        public const int WalkForward = 1;
        public const int WalkBack = 2;
        public const int Crouch = 3;
        /// <summary>Jump squat: still on the ground, about to leave it.</summary>
        public const int JumpStart = 4;
        public const int Air = 5;
        public const int Landing = 6;
        public const int DashForward = 7;
        public const int DashBack = 8;
        public const int Hitstun = 9;
        public const int Blockstun = 10;
        /// <summary>Hit in the air: falls, then lands in a knockdown.</summary>
        public const int AirHit = 11;
        public const int Knockdown = 12;
        /// <summary>Being thrown: helpless until the throw's knockdown.</summary>
        public const int Thrown = 13;

        public const int FirstMove = 100;

        public static bool IsGroundedActionable(int state)
            => state == Idle || state == WalkForward || state == WalkBack || state == Crouch;

        public static bool IsMove(int state) => state >= FirstMove;
        public static int MoveIndex(int state) => state - FirstMove;
        public static int ForMove(int index) => FirstMove + index;

        public static string Name(int state)
        {
            switch (state)
            {
                case Idle: return "Idle";
                case WalkForward: return "WalkForward";
                case WalkBack: return "WalkBack";
                case Crouch: return "Crouch";
                case JumpStart: return "JumpStart";
                case Air: return "Air";
                case Landing: return "Landing";
                case DashForward: return "DashForward";
                case DashBack: return "DashBack";
                case Hitstun: return "Hitstun";
                case Blockstun: return "Blockstun";
                case AirHit: return "AirHit";
                case Knockdown: return "Knockdown";
                case Thrown: return "Thrown";
                default: return state >= FirstMove ? $"Move{state}" : $"State{state}";
            }
        }
    }
}
