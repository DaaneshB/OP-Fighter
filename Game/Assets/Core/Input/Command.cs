namespace OPFighter.Core.Input
{
    public enum CommandKind : byte
    {
        None = 0,
        /// <summary>A plain attack button (with the current direction, for standing, crouching and command normals).</summary>
        Normal,
        /// <summary>One of the character's 4 specials.</summary>
        Special,
        /// <summary>The character's super.</summary>
        Super,
    }

    /// <summary>Which of a character's 4 specials, in simplified-control terms (S plus a direction).</summary>
    public enum SimplifiedSlot : byte
    {
        None = 0,
        Neutral,
        Forward,
        Back,
        Down,
    }

    public enum Strength : byte
    {
        None = 0,
        Light,
        Medium,
        Heavy,
        Special,
    }

    /// <summary>
    /// What a player asked for this frame. Character data maps it to an actual move:
    /// classic specials by <see cref="Motion"/>, simplified specials by <see cref="Slot"/>.
    /// </summary>
    public struct Command
    {
        public CommandKind Kind;
        public Motion Motion;
        public SimplifiedSlot Slot;
        public Strength Strength;
        /// <summary>Numpad direction held when the command came out (for normals).</summary>
        public int Direction;
        /// <summary>Done with two attack buttons. Costs 50 meter and deals 20% more damage.</summary>
        public bool IsEx;
        /// <summary>Done with simplified controls. Deals 20% less damage.</summary>
        public bool IsSimplified;

        public static readonly Command None = default;

        public override string ToString()
            => $"{Kind} motion={Motion} slot={Slot} str={Strength} dir={Direction} ex={IsEx} simplified={IsSimplified}";
    }
}
