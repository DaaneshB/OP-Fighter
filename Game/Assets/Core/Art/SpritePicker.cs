using OPFighter.Core.Data;
using OPFighter.Core.Simulation;

namespace OPFighter.Core.Art
{
    /// <summary>
    /// Picks the sprite cell for a fighter from its simulation state alone, so the picture is a pure function of the
    /// state: rollback and replays show exactly what was simulated, and nothing in the art can change the game.
    /// </summary>
    public static class SpritePicker
    {
        public const string Fallback = "idle";

        /// <summary>Animations every character should have, one per non-move state.</summary>
        public static readonly string[] StateAnimations =
        {
            "idle", "walk_forward", "walk_back", "crouch", "jump_start", "air", "landing", "dash_forward", "dash_back",
            "hitstun", "crouch_hitstun", "blockstun", "crouch_blockstun", "air_hit", "knockdown", "thrown",
        };

        /// <summary>The animation a state plays, before fallbacks.</summary>
        public static string AnimationName(in FighterState f, CharacterData d)
        {
            bool crouching = f.HasFlag(FighterState.FlagCrouching);
            switch (f.StateId)
            {
                case StateIds.Idle: return "idle";
                case StateIds.WalkForward: return "walk_forward";
                case StateIds.WalkBack: return "walk_back";
                case StateIds.Crouch: return "crouch";
                case StateIds.JumpStart: return "jump_start";
                case StateIds.Air: return "air";
                case StateIds.Landing: return "landing";
                case StateIds.DashForward: return "dash_forward";
                case StateIds.DashBack: return "dash_back";
                case StateIds.Hitstun: return crouching ? "crouch_hitstun" : "hitstun";
                case StateIds.Blockstun: return crouching ? "crouch_blockstun" : "blockstun";
                case StateIds.AirHit: return "air_hit";
                case StateIds.Knockdown: return "knockdown";
                case StateIds.Thrown: return "thrown";
            }
            if (StateIds.IsMove(f.StateId))
            {
                int i = StateIds.MoveIndex(f.StateId);
                if (i >= 0 && i < d.Moves.Count) return d.Moves[i].Id;
            }
            return Fallback;
        }

        /// <summary>The animation actually played: the state's own, else a close relative, else idle.</summary>
        public static SpriteAnimation Resolve(in FighterState f, CharacterData d, SpriteSet s)
        {
            string name = AnimationName(f, d);
            var a = s.Find(name);
            if (a != null) return a;
            // Crouching variants fall back to the standing ones, EX moves to their normal version, then idle.
            if (name.StartsWith("crouch_")) a = s.Find(name.Substring("crouch_".Length));
            if (a == null && StateIds.IsMove(f.StateId))
            {
                var m = d.Moves[StateIds.MoveIndex(f.StateId)];
                if (m.ExOf != null) a = s.Find(m.ExOf);
            }
            if (a == null && f.StateId == StateIds.Landing) a = s.Find("crouch");
            return a ?? s.Find(Fallback);
        }

        /// <summary>The sprite cell to draw, or -1 when the set has no usable animation at all.</summary>
        public static int Cell(in FighterState f, CharacterData d, SpriteSet s)
        {
            var a = Resolve(f, d, s);
            return a == null ? -1 : a.CellAt(f.StateFrame);
        }
    }
}
