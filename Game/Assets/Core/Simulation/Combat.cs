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

        /// <summary>Frames after a move's last active frame during which a connected move can still be cancelled.</summary>
        public const int CancelGrace = 10;

        // ---------- Step 3: start attacks ----------

        /// <summary>
        /// Starts a super, special, throw or normal if the command and state allow it, spending meter where needed.
        /// Specials and supers can also cancel a move that has made contact. flash is the super-flash freeze to apply
        /// (0 if none). Returns true if a move started.
        /// </summary>
        public static bool ChooseAttack(ref FighterState f, InputBuffer input, Command cmd, CharacterData d, out int flash)
        {
            flash = 0;
            if (cmd.Kind == CommandKind.None) return false;
            bool grounded = !f.Airborne && StateIds.IsGroundedActionable(f.StateId);
            bool air = f.Airborne && f.StateId == StateIds.Air && !f.HasFlag(FighterState.FlagAirAttackUsed);

            if (cmd.Kind == CommandKind.Super)
            {
                if (!grounded && !CanCancel(f, d, CancelInto.Super)) return false;
                int s = d.FindSuper();
                if (s < 0 || f.Meter < Meter.SuperCost) return false;
                Meter.Add(ref f, -Meter.SuperCost);
                StartMove(ref f, s, d, 0);
                flash = d.Moves[s].SuperFlash;
                return true;
            }

            if (cmd.Kind == CommandKind.Special && (grounded || CanCancel(f, d, CancelInto.Special)))
            {
                bool ex = cmd.IsEx && f.Meter >= Meter.ExCost; // not enough meter: the plain version comes out
                int s = d.FindSpecial(cmd, ex);
                if (s >= 0)
                {
                    ex = ex && d.Moves[s].ExOf != null; // a special with no EX version costs nothing extra
                    int flags = (ex ? FighterState.FlagEx : 0) | (cmd.IsSimplified ? FighterState.FlagSimplified : 0);
                    Meter.Add(ref f, ex ? -Meter.ExCost : Meter.SpecialStart);
                    StartMove(ref f, s, d, flags);
                    return true;
                }
                if (cmd.IsSimplified) return false; // S + direction with no special in that slot does nothing
            }

            if (!grounded && !air) return false;

            // Throw: L and M together on the ground.
            if (grounded && LightAndMediumTogether(input))
            {
                int t = d.FindMove("throw");
                if (t >= 0) { StartMove(ref f, t, d, 0); return true; }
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
            StartMove(ref f, idx, d, 0);
            return true;
        }

        /// <summary>Can the current move be cancelled into this kind of move right now?</summary>
        public static bool CanCancel(in FighterState f, CharacterData d, CancelInto into)
        {
            if (f.Airborne || !StateIds.IsMove(f.StateId) || (f.HitMask & HitBits) == 0) return false;
            var move = d.Moves[StateIds.MoveIndex(f.StateId)];
            if (move.Cancel == CancelInto.None) return false;
            if (into == CancelInto.Special && move.Cancel != CancelInto.Special) return false;
            int lastActive = 0;
            foreach (var h in move.Hits) if (h.ActiveEnd > lastActive) lastActive = h.ActiveEnd;
            return f.StateFrame + 1 <= lastActive + CancelGrace;
        }

        /// <summary>HitMask bits that mean "this hit connected"; bit 30 is spare.</summary>
        private const int HitBits = 0x7FFFFFFF;

        private static bool LightAndMediumTogether(InputBuffer input)
        {
            int l = input.LastPress(FrameInput.L, InputWindows.ButtonPair + 1);
            int m = input.LastPress(FrameInput.M, InputWindows.ButtonPair + 1);
            return l >= 0 && m >= 0 && (l == 0 || m == 0);
        }

        public static void StartMove(ref FighterState f, int index, CharacterData d, int modFlags)
        {
            var move = d.Moves[index];
            f.StateId = StateIds.ForMove(index);
            f.StateFrame = 0;
            f.HitMask = 0;
            f.SetFlag(FighterState.FlagEx | FighterState.FlagSimplified, false);
            f.Flags |= modFlags & (FighterState.FlagEx | FighterState.FlagSimplified);
            f.SetFlag(FighterState.FlagCrouching, move.Input.StartsWith("2", System.StringComparison.Ordinal));
            if (f.Airborne) f.SetFlag(FighterState.FlagAirAttackUsed, true);
            else f.VelX = 0;
        }

        // ---------- Parry ----------

        /// <summary>Frames a parry tap stays live (requirement G6: 10 on the ground).</summary>
        public const int ParryWindowFrames = 10;
        /// <summary>Frames before another tap counts, so mashing forward doesn't keep the window open.</summary>
        public const int ParryLockoutFrames = 20;
        /// <summary>Both fighters freeze this long on a parry; the defender then acts first.</summary>
        public const int ParryFreeze = 16;

        /// <summary>Counts parry windows down and opens one on a fresh tap of forward (mids, overheads) or down (lows).</summary>
        public static void UpdateParry(ref FighterState f, InputBuffer input)
        {
            if (f.ParryWindow > 0) f.ParryWindow--;
            if (f.ParryLowWindow > 0) f.ParryLowWindow--;
            if (f.ParryLockout > 0) f.ParryLockout--;
            if (f.Airborne || f.ParryLockout > 0 || input.Count < 2) return;
            if (!StateIds.IsGroundedActionable(f.StateId)) return;
            int now = input.Numpad(0, f.FacingRight), prev = input.Numpad(1, f.FacingRight);
            if (now == 6 && !FrameInput.IsForward(prev)) { f.ParryWindow = ParryWindowFrames; f.ParryLockout = ParryLockoutFrames; }
            else if (now == 2 && !FrameInput.IsDown(prev)) { f.ParryLowWindow = ParryWindowFrames; f.ParryLockout = ParryLockoutFrames; }
        }

        private static bool TryParry(ref FighterState def, Guard guard)
        {
            if (def.Airborne || guard == Guard.Unblockable || !StateIds.IsGroundedActionable(def.StateId)) return false;
            bool ok = guard == Guard.Low ? def.ParryLowWindow > 0 : def.ParryWindow > 0;
            if (!ok) return false;
            def.ParryWindow = 0;
            def.ParryLowWindow = 0;
            def.ParryLockout = 0;
            def.StateId = StateIds.Idle;
            def.StateFrame = 0;
            def.VelX = 0;
            def.PushVel = 0;
            def.Parries++;
            Meter.Add(ref def, Meter.Parry);
            return true;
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
            if (StateIds.IsMove(f.StateId) && !f.Airborne)
            {
                int speed = d.Moves[StateIds.MoveIndex(f.StateId)].StepSpeed(f.StateFrame + 1);
                f.VelX = f.FacingRight ? speed : -speed;
            }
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
            if (StateIds.IsMove(f.StateId) && d.Moves[StateIds.MoveIndex(f.StateId)].IsInvulnerable(f.StateFrame + 1)) return 0;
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
                if (!Throwable(def) || Hurtboxes(def, dd, Scratch) == 0) return none;
                int dx = def.PosX - att.PosX;
                if (dx < 0) dx = -dx;
                if (dx > GameConstants.PixelsToSubpixels(t.Range)) return none;
                return new HitEvent { Valid = true, IsThrow = true, MoveIndex = idx };
            }

            if (JuggleSpent(def, dd)) return none;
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

        /// <summary>A falling juggled fighter who has taken the character's juggle limit can't be hit again.</summary>
        public static bool JuggleSpent(in FighterState def, CharacterData dd)
            => def.StateId == StateIds.AirHit && def.JuggleCount >= dd.JuggleLimit;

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
            return ApplyHit(hit, move.Type, att.Flags, ref att, ref def, dd, defenderDir, away, false);
        }

        /// <summary>
        /// Applies one hit (from a move or a projectile) to the defender: parry, block or hit, meter, pushback.
        /// modFlags carries the EX and simplified flags of the move that made it. away is +1 when the hit pushes
        /// the defender right. Returns the freeze it causes.
        /// </summary>
        public static int ApplyHit(HitData hit, MoveType type, int modFlags, ref FighterState att, ref FighterState def,
                                   CharacterData dd, int defenderDir, int away, bool projectile)
        {
            if (TryParry(ref def, hit.Guard)) return ParryFreeze;

            bool special = type == MoveType.Special || type == MoveType.Super;
            bool blocked = IsBlocking(def, defenderDir, hit.Guard);
            if (blocked)
            {
                int chip = special ? Modified(hit.Chip, modFlags) : 0;
                if (chip > 0) def.Health = def.Health - chip < 1 ? (def.Health > 1 ? 1 : def.Health) : def.Health - chip;
                def.StateId = StateIds.Blockstun;
                def.StateFrame = 0;
                def.Blockstun = hit.Blockstun;
                def.VelX = 0;
                def.SetFlag(FighterState.FlagCrouching, defenderDir == 1);
                if (type != MoveType.Super) Meter.Add(ref att, Meter.Blocked);
                Meter.Add(ref def, Meter.Block);
            }
            else
            {
                bool wasCrouching = def.StateId == StateIds.Crouch || def.HasFlag(FighterState.FlagCrouching);
                def.Health -= Scaled(Modified(hit.Damage, modFlags), def.ComboHits);
                if (def.Health < 0) def.Health = 0;
                def.ComboHits++;
                def.HitMask = 0;
                if (type == MoveType.Normal) Meter.Add(ref att, Meter.HitNormal);
                else if (type == MoveType.Special) Meter.Add(ref att, Meter.HitSpecial);
                Meter.Add(ref def, Meter.TakeHit);

                if (def.Airborne || hit.Launch > 0)
                {
                    bool launch = !def.Airborne;
                    def.Airborne = true;
                    def.StateId = StateIds.AirHit;
                    def.StateFrame = 0;
                    def.VelY = launch ? hit.Launch : AirHitLift;
                    def.VelX = away * AirHitDrift;
                    def.JuggleCount = launch ? 1 : def.JuggleCount + 1;
                    def.Hitstun = 0;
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

            // Pushback: the defender slides away. Against the wall a melee attacker is pushed back instead;
            // a projectile's owner never is.
            if (!def.Airborne)
            {
                bool defAtWall = Pushing.IsAtWall(def, dd) && ((away > 0 && def.PosX > 0) || (away < 0 && def.PosX < 0));
                if (defAtWall && !projectile && !att.Airborne) att.PushVel = -away * hit.Knockback;
                else def.PushVel = away * hit.Knockback;
            }
            return hit.Hitstop;
        }

        /// <summary>EX specials deal 20% more, simplified specials 20% less (requirements G4 and G7).</summary>
        public static int Modified(int damage, int modFlags)
        {
            if ((modFlags & FighterState.FlagEx) != 0) damage = damage * 120 / 100;
            if ((modFlags & FighterState.FlagSimplified) != 0) damage = damage * 80 / 100;
            return damage;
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
