namespace OPFighter.Core.Simulation
{
    /// <summary>
    /// A projectile (later also Buggy's detached parts). Plain data in a fixed array in <see cref="MatchState"/>.
    /// Its numbers come from the owner's move: <see cref="MoveIndex"/> points at a move with a projectile block.
    /// </summary>
    public struct Entity
    {
        public const int Max = 8;

        public bool Active;
        /// <summary>0 for P1, 1 for P2.</summary>
        public int Owner;
        public int MoveIndex;
        public int PosX;
        public int PosY;
        public int VelX;
        public bool FacingRight;
        public int Life;
        public int HitsLeft;
        /// <summary>Frames until it can hit again (multi-hit projectiles).</summary>
        public int Cooldown;
        /// <summary>The owner's EX and simplified flags when it was thrown, for damage.</summary>
        public int Flags;

        public void AddToHash(ref StateHash h)
        {
            h.Add(Active);
            if (!Active) return;
            h.Add(Owner); h.Add(MoveIndex); h.Add(PosX); h.Add(PosY); h.Add(VelX); h.Add(FacingRight);
            h.Add(Life); h.Add(HitsLeft); h.Add(Cooldown); h.Add(Flags);
        }
    }
}
