namespace OPFighter.Core.Simulation
{
    /// <summary>Super meter rules (requirement G7). Meter is 0 to 100.</summary>
    public static class Meter
    {
        public const int Max = 100;
        public const int ExCost = 50;
        public const int SuperCost = 100;

        public const int HitNormal = 3;
        public const int HitSpecial = 4;
        /// <summary>Attacker's gain when the hit is blocked (normals and specials alike).</summary>
        public const int Blocked = 1;
        public const int TakeHit = 2;
        public const int Block = 1;
        /// <summary>Starting a special that isn't EX, so whiffed specials still build meter.</summary>
        public const int SpecialStart = 2;
        public const int Parry = 4;

        public static void Add(ref FighterState f, int amount)
        {
            f.Meter += amount;
            if (f.Meter > Max) f.Meter = Max;
            if (f.Meter < 0) f.Meter = 0;
        }
    }
}
