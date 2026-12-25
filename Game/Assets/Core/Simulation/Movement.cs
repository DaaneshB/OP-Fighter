using OPFighter.Core.Data;
using OPFighter.Core.Input;

namespace OPFighter.Core.Simulation
{
    /// <summary>
    /// The movement half of the state machine: walking, crouching, dashing, jumping and landing.
    /// Attacks (phase 3) will be chosen before this and take priority.
    /// </summary>
    public static class Movement
    {
        /// <summary>Step 3: pick the next state from held directions. Returns true if the state changed.</summary>
        public static bool Choose(ref FighterState f, InputBuffer input, CharacterData d)
        {
            if (!StateIds.IsGroundedActionable(f.StateId)) return false;

            if (MotionDetector.DoubleTap(input, 6, f.FacingRight)) return Enter(ref f, StateIds.DashForward);
            if (MotionDetector.DoubleTap(input, 4, f.FacingRight)) return Enter(ref f, StateIds.DashBack);

            int dir = input.Numpad(0, f.FacingRight);
            if (FrameInput.IsUp(dir))
            {
                f.JumpDir = FrameInput.IsForward(dir) ? 1 : FrameInput.IsBack(dir) ? -1 : 0;
                return Enter(ref f, StateIds.JumpStart);
            }
            if (FrameInput.IsDown(dir)) return Enter(ref f, StateIds.Crouch);
            if (dir == 6) return Enter(ref f, StateIds.WalkForward);
            if (dir == 4) return Enter(ref f, StateIds.WalkBack);
            return Enter(ref f, StateIds.Idle);
        }

        /// <summary>Changes state if different, resetting the state's frame counter. Returns true if it changed.</summary>
        public static bool Enter(ref FighterState f, int state)
        {
            if (f.StateId == state) return false;
            f.StateId = state;
            f.StateFrame = 0;
            return true;
        }

        /// <summary>Step 4: advance the state's timeline and set this frame's velocity.</summary>
        public static void Advance(ref FighterState f, CharacterData d, bool justEntered)
        {
            if (!justEntered) f.StateFrame++;
            int facing = f.FacingRight ? 1 : -1;

            switch (f.StateId)
            {
                case StateIds.Idle:
                case StateIds.Crouch:
                    f.VelX = 0;
                    break;
                case StateIds.WalkForward:
                    f.VelX = d.WalkForward * facing;
                    break;
                case StateIds.WalkBack:
                    f.VelX = -d.WalkBack * facing;
                    break;
                case StateIds.DashForward:
                    if (DashOver(ref f, d.DashForward)) break;
                    f.VelX = f.StateFrame < d.DashForward.MoveFrames ? d.DashForward.Speed * facing : 0;
                    break;
                case StateIds.DashBack:
                    if (DashOver(ref f, d.DashBack)) break;
                    f.VelX = f.StateFrame < d.DashBack.MoveFrames ? -d.DashBack.Speed * facing : 0;
                    break;
                case StateIds.JumpStart:
                    f.VelX = 0;
                    if (f.StateFrame >= d.JumpStartup - 1)
                    {
                        Enter(ref f, StateIds.Air);
                        f.Airborne = true;
                        f.SetFlag(FighterState.FlagAirAttackUsed, false);
                        f.VelY = d.JumpVelocity;
                        int speed = f.JumpDir > 0 ? d.JumpForwardSpeed : f.JumpDir < 0 ? d.JumpBackSpeed : 0;
                        f.VelX = speed * f.JumpDir * facing;
                    }
                    break;
                case StateIds.Air:
                    // Velocity is ballistic; gravity is applied in Move.
                    break;
                case StateIds.Landing:
                    f.VelX = 0;
                    if (f.StateFrame >= d.JumpLanding) Enter(ref f, StateIds.Idle);
                    break;
            }
        }

        private static bool DashOver(ref FighterState f, DashData dash)
        {
            if (f.StateFrame < dash.Frames) return false;
            Enter(ref f, StateIds.Idle);
            f.VelX = 0;
            return true;
        }

        /// <summary>Step 6 (first half): apply velocity, pushback and gravity, and land.</summary>
        public static void Move(ref FighterState f, CharacterData d)
        {
            f.PosX += f.VelX + f.PushVel;
            f.PushVel -= f.PushVel / 8;
            if (f.PushVel > -8 && f.PushVel < 8) f.PushVel = 0;
            if (!f.Airborne) return;

            f.PosY += f.VelY;
            f.VelY -= d.Gravity;
            if (f.PosY <= 0)
            {
                f.PosY = 0;
                f.VelY = 0;
                f.VelX = 0;
                f.JumpDir = 0;
                f.Airborne = false;
                // Hit in the air: land in a knockdown. Anything else (jump, air attack): normal landing.
                if (f.StateId == StateIds.AirHit) Enter(ref f, StateIds.Knockdown);
                else Enter(ref f, d.JumpLanding > 0 ? StateIds.Landing : StateIds.Idle);
            }
        }
    }
}
