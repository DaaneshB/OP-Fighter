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

        public const int FirstMove = 100;

        public static bool IsGroundedActionable(int state)
            => state == Idle || state == WalkForward || state == WalkBack || state == Crouch;

        public static bool IsAirborne(int state) => state == Air;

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
                default: return state >= FirstMove ? $"Move{state}" : $"State{state}";
            }
        }
    }
}
