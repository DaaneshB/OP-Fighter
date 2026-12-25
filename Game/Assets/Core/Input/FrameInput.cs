namespace OPFighter.Core.Input
{
    /// <summary>
    /// One player's input for one frame, packed into a byte: 4 direction bits and 4 button bits.
    /// Directions are screen directions (left/right). They become back/forward only when read
    /// against the fighter's facing.
    /// </summary>
    public static class FrameInput
    {
        public const byte Up = 1 << 0;
        public const byte Down = 1 << 1;
        public const byte Left = 1 << 2;
        public const byte Right = 1 << 3;
        public const byte L = 1 << 4;
        public const byte M = 1 << 5;
        public const byte H = 1 << 6;
        public const byte S = 1 << 7;

        public const byte DirectionMask = Up | Down | Left | Right;
        public const byte ButtonMask = L | M | H | S;
        public const byte AttackMask = L | M | H;

        public static byte Make(bool up, bool down, bool left, bool right, bool l, bool m, bool h, bool s)
        {
            int v = 0;
            if (up) v |= Up;
            if (down) v |= Down;
            if (left) v |= Left;
            if (right) v |= Right;
            if (l) v |= L;
            if (m) v |= M;
            if (h) v |= H;
            if (s) v |= S;
            return (byte)v;
        }

        /// <summary>
        /// Converts screen directions to numpad notation relative to facing:
        /// 7 8 9 / 4 5 6 / 1 2 3, where 6 is forward and 4 is back.
        /// Opposite directions held together cancel out (left + right = neutral, up + down = neutral).
        /// </summary>
        public static int ToNumpad(byte input, bool facingRight)
        {
            bool up = (input & Up) != 0, down = (input & Down) != 0;
            bool left = (input & Left) != 0, right = (input & Right) != 0;

            int vertical = (up && !down) ? 1 : (down && !up) ? -1 : 0;
            int screenX = (right && !left) ? 1 : (left && !right) ? -1 : 0;
            int forward = facingRight ? screenX : -screenX;

            // Numpad: row (1 = bottom, 2 = middle, 3 = top), column (1 = back, 2 = neutral, 3 = forward).
            int row = vertical + 2;
            int col = forward + 2;
            return (row - 1) * 3 + col;
        }

        public static bool Has(byte input, byte flag) => (input & flag) != 0;

        public static bool IsDown(int numpad) => numpad == 1 || numpad == 2 || numpad == 3;
        public static bool IsUp(int numpad) => numpad == 7 || numpad == 8 || numpad == 9;
        public static bool IsForward(int numpad) => numpad == 3 || numpad == 6 || numpad == 9;
        public static bool IsBack(int numpad) => numpad == 1 || numpad == 4 || numpad == 7;
    }
}
