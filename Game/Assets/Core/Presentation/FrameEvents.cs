using System.Collections.Generic;
using OPFighter.Core.Data;
using OPFighter.Core.Simulation;

namespace OPFighter.Core.Presentation
{
    public enum EventKind : byte { Hit, Block, Parry, Throw, Super, KO, Fight }

    /// <summary>Hit weight, for spark size, screen shake and which sound plays.</summary>
    public enum Weight : byte { Light, Medium, Heavy }

    /// <summary>Something the player should see or hear on this frame. Position is world pixels (y up from the floor).</summary>
    public struct FrameEvent
    {
        public EventKind Kind;
        public Weight Weight;
        /// <summary>1 or 2: who caused it (the attacker, the parrying defender, the super's owner, the KO winner).</summary>
        public int Player;
        public int X, Y;
        /// <summary>True when the effect should face right (sparks fly away from the attacker).</summary>
        public bool FacingRight;

        /// <summary>Sound cue name: Resources/Audio/&lt;cue&gt; plays if it exists.</summary>
        public string Cue
        {
            get
            {
                switch (Kind)
                {
                    case EventKind.Hit: return Weight == Weight.Heavy ? "hit_heavy" : Weight == Weight.Medium ? "hit_medium" : "hit_light";
                    case EventKind.Block: return "block";
                    case EventKind.Parry: return "parry";
                    case EventKind.Throw: return "throw";
                    case EventKind.Super: return "super";
                    case EventKind.KO: return "ko";
                    default: return "fight";
                }
            }
        }
    }

    /// <summary>
    /// Finds the frame's events by comparing the state before and after a step. Effects and sound read the
    /// simulation and never write it, so they cannot change the game, and a replay shows the same effects.
    /// </summary>
    public static class FrameEvents
    {
        private static readonly Box[] Hits = new Box[16];
        private static readonly Box[] Hurts = new Box[16];

        public static void Diff(MatchState before, MatchState after, CharacterData d1, CharacterData d2, List<FrameEvent> into)
        {
            into.Clear();
            if (after.Phase == MatchPhase.Fight && before.Phase == MatchPhase.Intro)
                into.Add(new FrameEvent { Kind = EventKind.Fight });
            if (after.FlashOwner != 0 && before.FlashOwner == 0)
            {
                var f = after.FlashOwner == 1 ? after.P1 : after.P2;
                into.Add(new FrameEvent { Kind = EventKind.Super, Player = after.FlashOwner, X = Px(f.PosX), Y = Px(f.PosY) + 60, FacingRight = f.FacingRight });
            }
            Defender(before, after, before.P1, after.P1, d1, before.P2, d2, 2, into); // P1 hit by P2
            Defender(before, after, before.P2, after.P2, d2, before.P1, d1, 1, into); // P2 hit by P1
            if ((after.Phase == MatchPhase.KO) && before.Phase != MatchPhase.KO)
                into.Add(new FrameEvent { Kind = EventKind.KO, Player = after.P1.Health > after.P2.Health ? 1 : after.P2.Health > after.P1.Health ? 2 : 0 });
        }

        private static void Defender(MatchState before, MatchState after, in FighterState was, in FighterState now, CharacterData dd,
                                     in FighterState attacker, CharacterData da, int attackerNo, List<FrameEvent> into)
        {
            bool right = attacker.FacingRight;
            if (now.Parries > was.Parries)
            {
                Contact(was, dd, attacker, da, before, attackerNo, out int px, out int py);
                into.Add(new FrameEvent { Kind = EventKind.Parry, Player = 3 - attackerNo, X = px, Y = py, FacingRight = !right });
                return;
            }
            if (now.StateId == StateIds.Thrown && was.StateId != StateIds.Thrown)
            {
                into.Add(new FrameEvent { Kind = EventKind.Throw, Player = attackerNo, X = Px(now.PosX), Y = Px(now.PosY) + 50, FacingRight = right });
                return;
            }
            bool newBlock = now.StateId == StateIds.Blockstun && now.StateFrame == 0
                            && (was.StateId != StateIds.Blockstun || was.StateFrame != 0);
            bool hurt = now.Health < was.Health && now.StateId != StateIds.Blockstun && now.StateId != StateIds.Thrown;
            if (!newBlock && !hurt) return;
            Contact(was, dd, attacker, da, before, attackerNo, out int x, out int y);
            int damage = was.Health - now.Health;
            Weight w = after.FreezeFrames >= 12 || now.StateId == StateIds.Knockdown || damage >= 90 ? Weight.Heavy
                     : after.FreezeFrames >= 9 || damage >= 50 ? Weight.Medium : Weight.Light;
            into.Add(new FrameEvent { Kind = hurt ? EventKind.Hit : EventKind.Block, Weight = w, Player = attackerNo, X = x, Y = y, FacingRight = right });
        }

        /// <summary>Where the hit landed: the centre of the hitbox and hurtbox overlap, or a projectile, or the defender's front.</summary>
        private static void Contact(in FighterState def, CharacterData dd, in FighterState att, CharacterData da, MatchState before,
                                    int attackerNo, out int x, out int y)
        {
            int nh = Combat.ActiveHitboxes(att, da, Hits), nu = Combat.Hurtboxes(def, dd, Hurts);
            for (int i = 0; i < nh; i++)
            {
                Hits[i].World(att.PosX, att.PosY, att.FacingRight, out int al, out int ar, out int ab, out int at);
                for (int j = 0; j < nu; j++)
                {
                    Hurts[j].World(def.PosX, def.PosY, def.FacingRight, out int bl, out int br, out int bb, out int bt);
                    int l = al > bl ? al : bl, r = ar < br ? ar : br, b = ab > bb ? ab : bb, t = at < bt ? at : bt;
                    if (l < r && b < t) { x = Px((l + r) / 2); y = Px((b + t) / 2); return; }
                }
            }
            foreach (var e in before.Entities)
            {
                if (!e.Active || e.Owner != attackerNo - 1) continue;
                if (System.Math.Abs(e.PosX - def.PosX) < 60 * GameConstants.SubpixelsPerPixel) { x = Px(e.PosX); y = Px(e.PosY); return; }
            }
            int toward = att.PosX < def.PosX ? -1 : 1;
            x = Px(def.PosX) + toward * 14;
            y = Px(def.PosY) + 50;
        }

        private static int Px(int sp) => GameConstants.SubpixelsToPixels(sp);
    }
}
