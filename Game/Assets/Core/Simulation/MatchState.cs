using OPFighter.Core.Input;

namespace OPFighter.Core.Simulation
{
    public enum MatchPhase : byte
    {
        Intro = 0,
        Fight,
        KO,
        TimeOut,
        MatchOver,
    }

    /// <summary>
    /// The complete state of a match on one frame. Copy it with <see cref="CopyFrom"/> to save
    /// (training reset, replays, future rollback); compare runs with <see cref="ComputeHash"/>.
    /// </summary>
    public sealed class MatchState
    {
        public int Frame;
        public MatchPhase Phase;
        /// <summary>Frames left on the round timer.</summary>
        public int RoundTimer;
        public int Round;
        public int WinsP1;
        public int WinsP2;
        /// <summary>Frames left in a global freeze (hitstop, parry freeze, super flash). Nothing moves while it is above zero.</summary>
        public int FreezeFrames;
        /// <summary>Frames spent in the current phase (round intro, round end).</summary>
        public int PhaseFrame;
        /// <summary>Frames actually simulated (not frozen). Frame data is measured in these.</summary>
        public int ActiveFrame;
        /// <summary>Set when the match is over: 1 or 2 for the winner, 3 for a draw.</summary>
        public int Winner;
        public TrainingOptions Training;
        public FrameData FrameData;

        /// <summary>1 or 2 while that player's super flash freezes the screen, else 0.</summary>
        public int FlashOwner;

        public FighterState P1;
        public FighterState P2;

        public readonly InputBuffer InputP1 = new InputBuffer();
        public readonly InputBuffer InputP2 = new InputBuffer();

        public ControlScheme SchemeP1;
        public ControlScheme SchemeP2;

        /// <summary>Projectiles and other things that move on their own. Fixed size so the state copies cheaply.</summary>
        public readonly Entity[] Entities = new Entity[Entity.Max];

        public void CopyFrom(MatchState other)
        {
            Frame = other.Frame;
            Phase = other.Phase;
            RoundTimer = other.RoundTimer;
            Round = other.Round;
            WinsP1 = other.WinsP1;
            WinsP2 = other.WinsP2;
            FreezeFrames = other.FreezeFrames;
            PhaseFrame = other.PhaseFrame;
            ActiveFrame = other.ActiveFrame;
            Winner = other.Winner;
            Training = other.Training;
            FrameData = other.FrameData;
            FlashOwner = other.FlashOwner;
            System.Array.Copy(other.Entities, Entities, Entity.Max);
            P1 = other.P1;
            P2 = other.P2;
            InputP1.CopyFrom(other.InputP1);
            InputP2.CopyFrom(other.InputP2);
            SchemeP1 = other.SchemeP1;
            SchemeP2 = other.SchemeP2;
        }

        public MatchState Clone()
        {
            var copy = new MatchState();
            copy.CopyFrom(this);
            return copy;
        }

        public uint ComputeHash()
        {
            var h = new StateHash();
            h.Add(Frame); h.Add((int)Phase); h.Add(RoundTimer); h.Add(Round);
            h.Add(WinsP1); h.Add(WinsP2); h.Add(FreezeFrames); h.Add(FlashOwner);
            h.Add(PhaseFrame); h.Add(ActiveFrame); h.Add(Winner);
            Training.AddToHash(ref h);
            FrameData.AddToHash(ref h);
            for (int i = 0; i < Entity.Max; i++) Entities[i].AddToHash(ref h);
            P1.AddToHash(ref h);
            P2.AddToHash(ref h);
            InputP1.AddToHash(ref h);
            InputP2.AddToHash(ref h);
            h.Add((int)SchemeP1); h.Add((int)SchemeP2);
            return h.Value;
        }
    }
}
