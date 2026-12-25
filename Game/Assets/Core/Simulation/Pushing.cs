using OPFighter.Core.Data;

namespace OPFighter.Core.Simulation
{
    /// <summary>
    /// Step 6 (second half): keeps fighters from overlapping, inside the stage walls, close enough
    /// to share the screen, and facing each other when they are free to turn.
    /// </summary>
    public static class Pushing
    {
        public static bool IsAtWall(in FighterState f, CharacterData d) => AtWall(f, d);

        public static int WallLimit(CharacterData d)
            => GameConstants.PixelsToSubpixels(GameConstants.StageHalfWidthPx) - GameConstants.PixelsToSubpixels(d.PushWidth) / 2;

        /// <summary>Bottom and top of the pushbox in subpixels.</summary>
        public static void Vertical(in FighterState f, CharacterData d, out int bottom, out int top)
        {
            int sp = GameConstants.SubpixelsPerPixel;
            if (f.Airborne)
            {
                bottom = f.PosY + d.AirPushBottom * sp;
                top = bottom + d.AirPushHeight * sp;
            }
            else
            {
                bottom = f.PosY;
                bool crouched = f.StateId == StateIds.Crouch || f.HasFlag(FighterState.FlagCrouching);
                top = bottom + (crouched ? d.CrouchPushHeight : d.PushHeight) * sp;
            }
        }

        public static void Resolve(ref FighterState p1, ref FighterState p2, CharacterData d1, CharacterData d2)
        {
            ClampWall(ref p1, d1);
            ClampWall(ref p2, d2);
            Separate(ref p1, ref p2, d1, d2);
            LimitSpread(ref p1, ref p2, d1, d2);
            Face(ref p1, p2);
            Face(ref p2, p1);
        }

        private static void ClampWall(ref FighterState f, CharacterData d)
        {
            int limit = WallLimit(d);
            if (f.PosX > limit) f.PosX = limit;
            if (f.PosX < -limit) f.PosX = -limit;
        }

        private static bool AtWall(in FighterState f, CharacterData d)
        {
            int limit = WallLimit(d);
            return f.PosX >= limit || f.PosX <= -limit;
        }

        private static void Separate(ref FighterState p1, ref FighterState p2, CharacterData d1, CharacterData d2)
        {
            Vertical(p1, d1, out int b1, out int t1);
            Vertical(p2, d2, out int b2, out int t2);
            if (t1 <= b2 || t2 <= b1) return; // no vertical overlap: one is above the other

            int minGap = GameConstants.PixelsToSubpixels(d1.PushWidth + d2.PushWidth) / 2;
            int dx = p2.PosX - p1.PosX;
            int dist = dx < 0 ? -dx : dx;
            if (dist >= minGap) return;

            // Which side is P1 on? Equal positions fall back to P1's facing, so the result is always defined.
            bool p1Left = dx > 0 || (dx == 0 && p1.FacingRight);
            int overlap = minGap - dist;
            int half1 = overlap / 2;
            int half2 = overlap - half1;

            p1.PosX += p1Left ? -half1 : half1;
            p2.PosX += p1Left ? half2 : -half2;
            ClampWall(ref p1, d1);
            ClampWall(ref p2, d2);

            // If a wall stopped one of them, push the other the rest of the way.
            int gap = p1Left ? p2.PosX - p1.PosX : p1.PosX - p2.PosX;
            if (gap < minGap)
            {
                int rest = minGap - gap;
                if (AtWall(p1, d1)) p2.PosX += p1Left ? rest : -rest;
                else p1.PosX += p1Left ? -rest : rest;
                ClampWall(ref p1, d1);
                ClampWall(ref p2, d2);
            }
        }

        private static void LimitSpread(ref FighterState p1, ref FighterState p2, CharacterData d1, CharacterData d2)
        {
            int max = GameConstants.PixelsToSubpixels(GameConstants.MaxSpreadPx);
            int dx = p2.PosX - p1.PosX;
            int dist = dx < 0 ? -dx : dx;
            if (dist <= max) return;

            int excess = dist - max;
            int away1 = dx > 0 ? -p1.VelX : p1.VelX; // positive if P1 is moving away from P2
            int away2 = dx > 0 ? p2.VelX : -p2.VelX;
            int share1, share2;
            if (away1 > 0 && away2 <= 0) { share1 = excess; share2 = 0; }
            else if (away2 > 0 && away1 <= 0) { share1 = 0; share2 = excess; }
            else { share1 = excess / 2; share2 = excess - share1; }

            int toward = dx > 0 ? 1 : -1; // direction from P1 to P2
            p1.PosX += share1 * toward;
            p2.PosX -= share2 * toward;
        }

        private static void Face(ref FighterState f, in FighterState other)
        {
            bool canTurn = StateIds.IsGroundedActionable(f.StateId) || f.StateId == StateIds.Landing;
            if (!canTurn || other.PosX == f.PosX) return;
            f.FacingRight = other.PosX > f.PosX;
        }
    }
}
