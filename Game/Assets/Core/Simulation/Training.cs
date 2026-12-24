using OPFighter.Core.Data;
using OPFighter.Core.Input;

namespace OPFighter.Core.Simulation
{
    /// <summary>What the training dummy (P2) does.</summary>
    public enum DummyMode : byte
    {
        /// <summary>P2's own controls work (a second player can play the dummy).</summary>
        Controlled = 0,
        Stand,
        Crouch,
        Jump,
        /// <summary>Blocks everything: holds back only while P1 attacks, crouching for lows.</summary>
        Block,
    }

    /// <summary>Training mode switches (requirement G13). Part of the match state so changes replay exactly.</summary>
    public struct TrainingOptions
    {
        public bool Enabled;
        public bool InfiniteHealth;
        public bool InfiniteMeter;
        public DummyMode Dummy;

        public static TrainingOptions Default => new TrainingOptions
        {
            Enabled = true, InfiniteHealth = true, InfiniteMeter = false, Dummy = DummyMode.Stand,
        };

        public void AddToHash(ref StateHash h)
        {
            h.Add(Enabled); h.Add(InfiniteHealth); h.Add(InfiniteMeter); h.Add((int)Dummy);
        }
    }

    /// <summary>
    /// Frame data for P1's last move, measured live: startup, and advantage once both fighters are free again
    /// (positive = P1 recovers first). Only frames that aren't frozen count.
    /// </summary>
    public struct FrameData
    {
        public int MoveIndex;      // -1 before any move
        public int Startup;
        public bool Connected;
        public bool Blocked;
        public bool HasAdvantage;
        public int Advantage;
        public int Damage;         // total damage of the last combo on P2

        internal int P1FreeAt, P2FreeAt;
        internal bool Measuring;

        public void AddToHash(ref StateHash h)
        {
            h.Add(MoveIndex); h.Add(Startup); h.Add(Connected); h.Add(Blocked); h.Add(HasAdvantage); h.Add(Advantage);
            h.Add(Damage); h.Add(P1FreeAt); h.Add(P2FreeAt); h.Add(Measuring);
        }
    }

    public static class Training
    {
        /// <summary>The dummy's input this frame, as raw bits, given its facing and what P1 is doing.</summary>
        public static byte DummyInput(DummyMode mode, in FighterState dummy, in FighterState p1, CharacterData p1Data, bool projectileComing)
        {
            bool back = true, down = false, up = false;
            switch (mode)
            {
                case DummyMode.Stand: return 0;
                case DummyMode.Crouch: back = false; down = true; break;
                case DummyMode.Jump: back = false; up = true; break;
                case DummyMode.Block:
                    // Standing still until there is something to block, so the dummy doesn't walk away.
                    if (!StateIds.IsMove(p1.StateId) && !projectileComing && dummy.StateId != StateIds.Blockstun) return 0;
                    down = NextGuard(p1, p1Data) == Guard.Low;
                    break;
                default: return 0;
            }
            bool left = back && dummy.FacingRight, right = back && !dummy.FacingRight;
            return FrameInput.Make(up, down, left, right, false, false, false, false);
        }

        /// <summary>The guard of P1's current or next hit (mid when there is none, or P1 is in the air).</summary>
        private static Guard NextGuard(in FighterState p1, CharacterData d)
        {
            if (p1.Airborne || !StateIds.IsMove(p1.StateId)) return Guard.Mid;
            var move = d.Moves[StateIds.MoveIndex(p1.StateId)];
            int frame = p1.StateFrame + 1;
            foreach (var h in move.Hits)
                if (h.ActiveEnd >= frame) return h.Guard;
            return Guard.Mid;
        }

        /// <summary>Refills health once a combo ends, and meter every frame, when those switches are on.</summary>
        public static void Refill(ref FighterState f, CharacterData d, TrainingOptions o)
        {
            if (o.InfiniteMeter) f.Meter = Meter.Max;
            if (o.InfiniteHealth && f.ComboHits == 0 && !Combat.Handles(f.StateId)) f.Health = d.Health;
        }

        /// <summary>Updates the frame data after a simulated (unfrozen) frame.</summary>
        public static void Track(ref FrameData fd, in FighterState p1, in FighterState p2, int p1HealthBefore, int p2HealthBefore,
                                 bool p1StartedMove, CharacterData d1, int activeFrame)
        {
            if (p1StartedMove && StateIds.IsMove(p1.StateId))
            {
                fd.MoveIndex = StateIds.MoveIndex(p1.StateId);
                fd.Startup = d1.Moves[fd.MoveIndex].Startup;
                fd.Connected = false;
                fd.Blocked = false;
                fd.HasAdvantage = false;
                fd.Measuring = true;
                fd.P1FreeAt = -1;
                fd.P2FreeAt = -1;
                if (p2.ComboHits == 0) fd.Damage = 0;
            }
            if (p2.Health < p2HealthBefore) fd.Damage += p2HealthBefore - p2.Health;
            if (!fd.Measuring) return;

            if (!fd.Connected && (p2.StateId == StateIds.Hitstun || p2.StateId == StateIds.Blockstun
                                  || p2.StateId == StateIds.Knockdown || p2.StateId == StateIds.AirHit))
            {
                fd.Connected = true;
                fd.Blocked = p2.StateId == StateIds.Blockstun;
            }
            if (!fd.Connected) return;
            if (fd.P1FreeAt < 0 && !Combat.Handles(p1.StateId)) fd.P1FreeAt = activeFrame;
            if (fd.P2FreeAt < 0 && !Combat.Handles(p2.StateId)) fd.P2FreeAt = activeFrame;
            if (fd.P1FreeAt >= 0 && fd.P2FreeAt >= 0)
            {
                fd.Advantage = fd.P2FreeAt - fd.P1FreeAt;
                fd.HasAdvantage = true;
                fd.Measuring = false;
            }
        }
    }
}
