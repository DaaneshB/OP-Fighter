namespace OPFighter.Core.Input
{
    public enum ControlScheme : byte
    {
        Classic = 0,
        Simplified = 1,
    }

    /// <summary>
    /// Turns a player's input buffer into the highest-priority command for this frame:
    /// super, then specials (EX before normal strength), then normals.
    /// A command only comes out on the frame its button is pressed; buffering across
    /// frames (for example during hitstop) is the state machine's job.
    /// </summary>
    public static class CommandReader
    {
        public static Command Read(InputBuffer buffer, bool facingRight, ControlScheme scheme)
        {
            if (buffer.Count == 0) return Command.None;
            byte pressedNow = 0;
            for (int b = 4; b < 8; b++)
            {
                byte bit = (byte)(1 << b);
                if (buffer.Pressed(bit, 0)) pressedNow |= bit;
            }
            if (pressedNow == 0) return Command.None;

            int dir = buffer.Numpad(0, facingRight);
            return scheme == ControlScheme.Simplified
                ? ReadSimplified(buffer, pressedNow, dir, facingRight)
                : ReadClassic(buffer, pressedNow, dir, facingRight);
        }

        private static Command ReadClassic(InputBuffer buffer, byte pressedNow, int dir, bool facingRight)
        {
            // Super: two quarter-circles forward + S.
            if ((pressedNow & FrameInput.S) != 0 && MotionDetector.Detect(buffer, Motion.DoubleQcf, facingRight))
                return new Command { Kind = CommandKind.Super, Motion = Motion.DoubleQcf, Strength = Strength.Special, Direction = dir };

            if ((pressedNow & FrameInput.AttackMask) != 0)
            {
                bool ex = TwoAttackButtonsTogether(buffer);
                Strength str = StrongestPressedNow(pressedNow);

                // DP before QCF so that 6-2-3 isn't read as a quarter-circle. Charge last.
                Motion found = Motion.None;
                if (MotionDetector.Detect(buffer, Motion.Dp, facingRight)) found = Motion.Dp;
                else if (MotionDetector.Detect(buffer, Motion.Qcf, facingRight)) found = Motion.Qcf;
                else if (MotionDetector.Detect(buffer, Motion.Qcb, facingRight)) found = Motion.Qcb;
                else if (MotionDetector.Detect(buffer, Motion.Charge, facingRight)) found = Motion.Charge;

                if (found != Motion.None)
                    return new Command { Kind = CommandKind.Special, Motion = found, Strength = str, Direction = dir, IsEx = ex };

                return new Command { Kind = CommandKind.Normal, Strength = str, Direction = dir };
            }

            // S alone in classic controls is a normal (character-specific use, for example a taunt or unique action).
            return new Command { Kind = CommandKind.Normal, Strength = Strength.Special, Direction = dir };
        }

        private static Command ReadSimplified(InputBuffer buffer, byte pressedNow, int dir, bool facingRight)
        {
            bool sNow = (pressedNow & FrameInput.S) != 0;
            bool hNow = (pressedNow & FrameInput.H) != 0;

            // Super: S + H pressed together (either one may be the later press).
            if ((sNow && buffer.LastPress(FrameInput.H, InputWindows.ButtonPair + 1) >= 0) ||
                (hNow && buffer.LastPress(FrameInput.S, InputWindows.ButtonPair + 1) >= 0))
                return new Command { Kind = CommandKind.Super, Strength = Strength.Special, Direction = dir, IsSimplified = true };

            if (sNow)
            {
                // EX in simplified controls: S with L and M held (S + H is the super).
                byte held = buffer.Get(0);
                bool ex = (held & FrameInput.L) != 0 && (held & FrameInput.M) != 0;
                return new Command
                {
                    Kind = CommandKind.Special,
                    Slot = SlotFor(dir),
                    Strength = Strength.Medium,
                    Direction = dir,
                    IsEx = ex,
                    IsSimplified = true,
                };
            }

            // Plain attack buttons still work as normals, and classic motions still work too.
            Command classic = ReadClassic(buffer, pressedNow, dir, facingRight);
            return classic;
        }

        public static SimplifiedSlot SlotFor(int numpad)
        {
            if (FrameInput.IsDown(numpad)) return SimplifiedSlot.Down;
            if (numpad == 6 || numpad == 9) return SimplifiedSlot.Forward;
            if (numpad == 4 || numpad == 7) return SimplifiedSlot.Back;
            return SimplifiedSlot.Neutral; // 5 and 8
        }

        /// <summary>Two of L, M, H pressed within <see cref="InputWindows.ButtonPair"/> frames of each other, the later one this frame.</summary>
        public static bool TwoAttackButtonsTogether(InputBuffer buffer)
        {
            int count = 0;
            if (buffer.LastPress(FrameInput.L, InputWindows.ButtonPair + 1) >= 0) count++;
            if (buffer.LastPress(FrameInput.M, InputWindows.ButtonPair + 1) >= 0) count++;
            if (buffer.LastPress(FrameInput.H, InputWindows.ButtonPair + 1) >= 0) count++;
            return count >= 2;
        }

        private static Strength StrongestPressedNow(byte pressed)
        {
            if ((pressed & FrameInput.H) != 0) return Strength.Heavy;
            if ((pressed & FrameInput.M) != 0) return Strength.Medium;
            if ((pressed & FrameInput.L) != 0) return Strength.Light;
            return Strength.None;
        }

    }
}
