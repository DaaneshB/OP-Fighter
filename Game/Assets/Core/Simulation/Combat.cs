using OPFighter.Core.Data;
using OPFighter.Core.Input;

namespace OPFighter.Core.Simulation
{
    /// <summary>A hit or throw found in step 8, applied in step 9.</summary>
    public struct HitEvent
    {
        public bool Valid;
        public bool IsThrow;
        public int MoveIndex;
        public int HitIndex;
    }

    /// <summary>
    /// Attacks, hits, blocks and stun: steps 3, 4, 8 and 9 of the frame for everything that isn't plain movement.
    /// </summary>
    public static class Combat
    {
        /// <summary>Minimum share of damage left after combo scaling, in percent.</summary>
        public const int MinComboScale = 30;
        /// <summary>Damage lost per earlier hit in the combo, in percent.</summary>
        public const int ComboScaleStep = 10;
        /// <summary>Pop-up speed when hit in the air, subpixels per frame.</summary>
        public const int AirHitLift = 500;
        public const int AirHitDrift = 250;

        // ---------- Step 3: start attacks ----------

        /// <summary>Starts a normal or throw if the command and state allow it. Returns true if a move started.</summary>
        public static bool ChooseAttack(ref FighterState f, InputBuffer input, Command cmd, CharacterData d)
        {
            if (cmd.Kind == CommandKind.None) return false;
            bool grounded = !f.Airborne && StateIds.IsGroundedActionable(f.StateId);
            bool air = f.Airborne && f.StateId == StateIds.Air && !f.HasFlag(FighterState.FlagAirAttackUsed);
            if (!grounded && !air) return false;

            // Throw: L and M together on the ground.
            if (grounded && LightAndMediumTogether(input))
            {
                int t = d.FindMove("throw");
                if (t >= 0) { StartMove(ref f, t, d); return true; }
            }

            string button;
            switch (cmd.Strength)
            {
                case Strength.Light: button = "L"; break;
                case Strength.Medium: button = "M"; break;
                case Strength.Heavy: button = "H"; break;
                default: return false; // S alone has no normal yet
            }
            string key = air ? "j" + button : FrameInput.IsDown(cmd.Direction) ? "2" + button : "5" + button;
            int idx = d.FindMove(key);
            if (idx < 0) return false;
            StartMove(ref f, idx, d);
            return true;
        }

        private static bool LightAndMediumTogether(InputBuffer input)
        {
            int l = input.LastPress(FrameInput.L, InputWindows.ButtonPair + 1);
            int m = input.LastPress(FrameInput.M, InputWindows.ButtonPair + 1);
            return l >= 0 && m >= 0 && (l == 0 || m == 0);
        }

        public static void StartMove(ref FighterState f, int index, CharacterData d)
        {
            var move = d.Moves[index];
            f.StateId = StateIds.ForMove(index);
            f.StateFrame = 0;
            f.HitMask = 0;
            f.SetFlag(FighterState.FlagCrouching, move.Input.StartsWith("2", System.StringComparison.Ordinal));
            if (f.Airborne) f.SetFlag(FighterState.FlagAirAttackUsed, true);
            else f.VelX = 0;
        }

        // ---------- Step 4: advance attacks and stun ----------

        /// <summary>True for the states this class advances (moves and every kind of stun).</summary>
        public static bool Handles(int state)
            => StateIds.IsMove(state) || state == StateIds.Hitstun || state == StateIds.Blockstun
               || state == StateIds.AirHit || state == StateIds.Knockdown || state == StateIds.Thrown;

        public static void Advance(ref FighterState f, CharacterData d, bool justEntered)
        {
            if (justEntered) return;
            f.StateFrame++;
            if (StateIds.IsMove(f.StateId) && !f.Airborne) f.VelX = 0;
            if (f.StateId == StateIds.Hitstun || f.StateId == StateIds.Blockstun || f.StateId == StateIds.Knockdown) f.VelX = 0;
            if (f.StateId == StateIds.Hitstun && f.Hitstun > 0) f.Hitstun--;
            if (f.StateId == StateIds.Blockstun && f.Blockstun > 0) f.Blockstun--;
        }

        /// <summary>
        /// End of the frame: a move whose last frame was just shown, or stun that just ran out, returns
        /// the fighter to a free state, so they can act on the very next frame. This keeps frame
        /// advantage exact: blockstun 10 against 9 frames of recovery is +1.
        /// </summary>
        public static void Finish(ref FighterState f, CharacterData d)
        {
            if (StateIds.IsMove(f.StateId))
            {
                var move = d.Moves[StateIds.MoveIndex(f.StateId)];
                if (f.StateFrame + 1 >= move.TotalFrames)
                    ToFree(ref f, f.Airborne ? StateIds.Air : StateIds.Idle);
                return;
            }
            switch (f.StateId)
            {
                case StateIds.Hitstun:
                    if (f.Hitstun <= 0) { EndCombo(ref f); ToFree(ref f, StateIds.Idle); }
                    break;
                case StateIds.Blockstun:
                    if (f.Blockstun <= 0) ToFree(ref f, StateIds.Idle);
                    break;
                case StateIds.Knockdown:
                    if (f.StateFrame + 1 >= d.KnockdownFrames) { EndCombo(ref f); ToFree(ref f, StateIds.Idle); }
                    break;
            }
        }

        private static void ToFree(ref FighterState f, int state)
        {
            f.StateId = state;
            f.StateFrame = 0;
            f.HitMask = 0;
            f.SetFlag(FighterState.FlagCrouching, false);
        }

        private static void EndCombo(ref FighterState f)
        {
            f.ComboHits = 0;
            f.JuggleCount = 0;
        }

        // ---------- Step 8: detect ----------

        /// <summary>The defender's hurtboxes this frame, for detection and for the training display.</summary>
        public static int Hurtboxes(in FighterState f, CharacterData d, Box[] into)
        {
            if (f.StateId == StateIds.Knockdown || f.StateId == StateIds.Thrown) return 0; // invulnerable on the floor
            int n = 0;
            bool crouched = f.StateId == StateIds.Crouch || f.HasFlag(FighterState.FlagCrouching);
            into[n++] = f.Airborne ? d.HurtAir : crouched ? d.HurtCrouch : d.HurtStand;
            if (StateIds.IsMove(f.StateId))
            {
                var move = d.Moves[StateIds.MoveIndex(f.StateId)];
                int frame = f.StateFrame + 1;
                foreach (var b in move.Hurtboxes)
                    if (frame >= b.Start && frame <= b.End && n < into.Length) into[n++] = b.Box;
            }
            return n;
        }

        /// <summary>The attacker's hitboxes that are active this frame (spent hits included), for the training display.</summary>
        public static int ActiveHitboxes(in FighterState f, CharacterData d, Box[] into)
        {
            if (!StateIds.IsMove(f.StateId)) return 0;
            var move = d.Moves[StateIds.MoveIndex(f.StateId)];
            int frame = f.StateFrame + 1, n = 0;
            foreach (var hit in move.Hits)
                if (frame >= hit.ActiveStart && frame <= hit.ActiveEnd && n < into.Length) into[n++] = hit.Box;
            return n;
        }

        private static readonly Box[] Scratch = new Box[16];

        public static HitEvent Detect(in FighterState att, CharacterData da, in FighterState def, CharacterData dd)
        {
            var none = new HitEvent();
            if (!StateIds.IsMove(att.StateId)) return none;
            int idx = StateIds.MoveIndex(att.StateId);
            var move = da.Moves[idx];
            int frame = att.StateFrame + 1;

            if (move.Throw != null)
            {
                var t = move.Throw;
                if (frame < t.ActiveStart || frame > t.ActiveEnd || (att.HitMask & 1) != 0) return none;
                if (!Throwable(def)) return none;
                int dx = def.PosX - att.PosX;
                if (dx < 0) dx = -dx;
                if (dx > GameConstants.PixelsToSubpixels(t.Range)) return none;
                return new HitEvent { Valid = true, IsThrow = true, MoveIndex = idx };
            }

            int n = Hurtboxes(def, dd, Scratch);
            if (n == 0) return none;
            for (int i = 0; i < move.Hits.Count; i++)
            {
                var hit = move.Hits[i];
                if (frame < hit.ActiveStart || frame > hit.ActiveEnd || (att.HitMask & (1 << i)) != 0) continue;
                for (int k = 0; k < n; k++)
                    if (Box.Overlap(hit.Box, att.PosX, att.PosY, att.FacingRight, Scratch[k], def.PosX, def.PosY, def.FacingRight))
                        return new HitEvent { Valid = true, MoveIndex = idx, HitIndex = i };
            }
            return none;
        }

        /// <summary>Throws only grab a grounded fighter who isn't already reeling.</summary>
        public static bool Throwable(in FighterState f)
            => !f.Airborne && f.StateId != StateIds.Hitstun && f.StateId != StateIds.Blockstun
               && f.StateId != StateIds.Knockdown && f.StateId != StateIds.AirHit && f.StateId != StateIds.Thrown
               && f.StateId != StateIds.JumpStart;

        // ---------- Step 9: apply ----------

        /// <summary>Can this fighter block right now, given the direction they hold (numpad, relative to their facing)?</summary>
        public static bool IsBlocking(in FighterState f, int dir, Guard guard)
        {
            if (f.Airborne) return false;
            bool canAct = StateIds.IsGroundedActionable(f.StateId) || f.StateId == StateIds.Blockstun;
            if (!canAct) return false;
            bool standBlock = dir == 4, crouchBlock = dir == 1;
            switch (guard)
            {
                case Guard.Mid: return standBlock || crouchBlock;
                case Guard.Low: return crouchBlock;
                case Guard.Overhead: return standBlock;
                default: return false;
            }
        }

        /// <summary>Applies one event. The thrower's held direction (attackerDir) picks a forward or back throw. Returns the hitstop it causes (both fighters freeze that many frames).</summary>
        public static int Apply(HitEvent ev, ref FighterState att, CharacterData da, ref FighterState def, CharacterData dd, int attackerDir, int defenderDir)
        {
            var move = da.Moves[ev.MoveIndex];
            int away = att.FacingRight ? 1 : -1; // direction from attacker toward defender

            if (ev.IsThrow)
            {
                var t = move.Throw;
                att.HitMask |= 1;
                bool backThrow = FrameInput.IsBack(attackerDir);
                def.Health -= Scaled(t.Damage, def.ComboHits);
                if (def.Health < 0) def.Health = 0;
                def.ComboHits++;
                Knock(ref def);
                int sp = GameConstants.SubpixelsPerPixel;
                int gap = (da.PushWidth + dd.PushWidth) / 2 * sp;
                if (backThrow)
                {
                    // Swing them over to the other side.
                    def.PosX = att.PosX - away * gap;
                    def.PushVel = -away * 400;
                }
                else
                {
                    def.PosX = att.PosX + away * gap;
                    def.PushVel = away * 400;
                }
                return t.Hitstop;
            }

            var hit = move.Hits[ev.HitIndex];
            att.HitMask |= 1 << ev.HitIndex;

            bool blocked = IsBlocking(def, defenderDir, hit.Guard);
            if (blocked)
            {
                int chip = (move.Type == MoveType.Special || move.Type == MoveType.Super) ? hit.Chip : 0;
                if (chip > 0) def.Health = def.Health - chip < 1 ? (def.Health > 1 ? 1 : def.Health) : def.Health - chip;
                def.StateId = StateIds.Blockstun;
                def.StateFrame = 0;
                def.Blockstun = hit.Blockstun;
                def.VelX = 0;
                def.SetFlag(FighterState.FlagCrouching, defenderDir == 1);
            }
            else
            {
                bool wasCrouching = def.StateId == StateIds.Crouch || def.HasFlag(FighterState.FlagCrouching);
                def.Health -= Scaled(hit.Damage, def.ComboHits);
                if (def.Health < 0) def.Health = 0;
                def.ComboHits++;
                def.HitMask = 0;

                if (def.Airborne)
                {
                    def.StateId = StateIds.AirHit;
                    def.StateFrame = 0;
                    def.VelY = AirHitLift;
                    def.VelX = away * AirHitDrift;
                    def.JuggleCount++;
                    def.SetFlag(FighterState.FlagCrouching, false);
                }
                else if (hit.Knockdown)
                {
                    Knock(ref def);
                }
                else
                {
                    def.StateId = StateIds.Hitstun;
                    def.StateFrame = 0;
                    def.Hitstun = hit.Hitstun;
                    def.VelX = 0;
                    def.SetFlag(FighterState.FlagCrouching, wasCrouching);
                }
            }

            // Pushback: the defender slides away, unless they are against the wall, then the attacker does.
            if (!def.Airborne)
            {
                bool defAtWall = Pushing.IsAtWall(def, dd) && ((away > 0 && def.PosX > 0) || (away < 0 && def.PosX < 0));
                if (defAtWall && !att.Airborne) att.PushVel = -away * hit.Knockback;
                else def.PushVel = away * hit.Knockback;
            }
            return hit.Hitstop;
        }

        private static void Knock(ref FighterState f)
        {
            f.StateId = StateIds.Knockdown;
            f.StateFrame = 0;
            f.VelX = 0;
            f.VelY = 0;
            f.Hitstun = 0;
            f.Blockstun = 0;
            f.HitMask = 0;
            f.SetFlag(FighterState.FlagCrouching, false);
        }

        public static int Scaled(int damage, int earlierHits)
        {
            int scale = 100 - ComboScaleStep * earlierHits;
            if (scale < MinComboScale) scale = MinComboScale;
            return damage * scale / 100;
        }
    }
}
