using OPFighter.Core.Input;

namespace OPFighter.Core.Simulation
{
    /// <summary>
    /// Everything about one fighter that changes during a match. A plain struct of integers,
    /// so copying it copies the fighter. Fields used by later phases start at zero.
    /// </summary>
    public struct FighterState
    {
        public int CharacterId;
        public int StateId;
        public int StateFrame;

        /// <summary>Position in subpixels. X = 0 is the stage centre, Y = 0 is the floor.</summary>
        public int PosX;
        public int PosY;
        public int VelX;
        public int VelY;
        public bool FacingRight;
        /// <summary>Off the ground: gravity applies, and landing ends the current state.</summary>
        public bool Airborne;
        /// <summary>Pushback from hits and blocks, subpixels per frame. Slows by an eighth each frame.</summary>
        public int PushVel;
        /// <summary>Bit i set = hit i of the current move has already connected (or been blocked).</summary>
        public int HitMask;
        /// <summary>Direction of the current jump: 1 forward, 0 straight up, -1 back (relative to facing at take-off).</summary>
        public int JumpDir;

        public int Health;
        public int Meter;
        public int Hitstun;
        public int Blockstun;
        public int JuggleCount;
        public int ComboHits;
        public int ComboScale;
        /// <summary>Successful parries this round (training display and tests).</summary>
        public int Parries;
        /// <summary>Frames left to parry a mid or overhead (set by tapping forward).</summary>
        public int ParryWindow;
        /// <summary>Frames left to parry a low (set by tapping down).</summary>
        public int ParryLowWindow;
        /// <summary>Frames before another parry attempt registers. A successful parry clears it.</summary>
        public int ParryLockout;
        public int Flags;

        public const int FlagCrouching = 1 << 0;   // hit or blocked while crouching: use the crouch hurtbox
        public const int FlagAirAttackUsed = 1 << 1; // one air normal per jump
        public const int FlagEx = 1 << 2;          // current move is an EX special: +20% damage
        public const int FlagSimplified = 1 << 3;  // current move is a simplified-input special: -20% damage

        public bool HasFlag(int flag) => (Flags & flag) != 0;
        public void SetFlag(int flag, bool on) { if (on) Flags |= flag; else Flags &= ~flag; }

        /// <summary>Four integers each character script may use (for example the Ifrit Jambe timer).</summary>
        public int Script0, Script1, Script2, Script3;

        /// <summary>The command read this frame (step 3), kept for the state machine and for tests.</summary>
        public Command LastCommand;
        /// <summary>A special or super entered during a freeze, used on the first frame after it.</summary>
        public Command BufferedCommand;

        public void AddToHash(ref StateHash h)
        {
            h.Add(CharacterId); h.Add(StateId); h.Add(StateFrame);
            h.Add(PosX); h.Add(PosY); h.Add(VelX); h.Add(VelY); h.Add(FacingRight); h.Add(JumpDir); h.Add(Airborne); h.Add(PushVel); h.Add(HitMask);
            h.Add(Health); h.Add(Meter); h.Add(Hitstun); h.Add(Blockstun);
            h.Add(JuggleCount); h.Add(ComboHits); h.Add(ComboScale); h.Add(Parries); h.Add(ParryWindow); h.Add(ParryLowWindow); h.Add(ParryLockout); h.Add(Flags);
            h.Add(Script0); h.Add(Script1); h.Add(Script2); h.Add(Script3);
            h.Add((int)LastCommand.Kind); h.Add((int)LastCommand.Motion); h.Add((int)LastCommand.Slot);
            h.Add((int)LastCommand.Strength); h.Add(LastCommand.Direction);
            h.Add(LastCommand.IsEx); h.Add(LastCommand.IsSimplified);
            h.Add((int)BufferedCommand.Kind); h.Add((int)BufferedCommand.Motion); h.Add((int)BufferedCommand.Slot);
            h.Add((int)BufferedCommand.Strength); h.Add(BufferedCommand.IsEx); h.Add(BufferedCommand.IsSimplified);
        }
    }
}
