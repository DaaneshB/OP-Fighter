namespace OPFighter.Core.Data
{
    /// <summary>
    /// A rectangle in pixels relative to a fighter's feet, drawn for a fighter facing right:
    /// X is the left edge (positive = in front), Y is the bottom edge (positive = up).
    /// </summary>
    public struct Box
    {
        public int X, Y, W, H;

        public Box(int x, int y, int w, int h) { X = x; Y = y; W = w; H = h; }

        public static Box FromJson(JsonValue j) => new Box(j["x"].AsInt(), j["y"].AsInt(), j["w"].AsInt(), j["h"].AsInt());

        public bool IsEmpty => W <= 0 || H <= 0;

        /// <summary>World-space bounds in subpixels for a fighter at (posX, posY) with the given facing.</summary>
        public void World(int posX, int posY, bool facingRight, out int left, out int right, out int bottom, out int top)
        {
            int sp = GameConstants.SubpixelsPerPixel;
            if (facingRight)
            {
                left = posX + X * sp;
                right = left + W * sp;
            }
            else
            {
                right = posX - X * sp;
                left = right - W * sp;
            }
            bottom = posY + Y * sp;
            top = bottom + H * sp;
        }

        public static bool Overlap(Box a, int ax, int ay, bool aRight, Box b, int bx, int by, bool bRight)
        {
            if (a.IsEmpty || b.IsEmpty) return false;
            a.World(ax, ay, aRight, out int al, out int ar, out int ab, out int at);
            b.World(bx, by, bRight, out int bl, out int br, out int bb, out int bt);
            return al < br && bl < ar && ab < bt && bb < at;
        }
    }
}
