namespace OPFighter.Core.Input
{
    /// <summary>
    /// The last <see cref="Capacity"/> frames of one player's raw input, newest last.
    /// Stored as raw screen input so it can be read against whatever facing the fighter has
    /// when a command is checked. Copyable with <see cref="CopyFrom"/> for saves and replays.
    /// </summary>
    public sealed class InputBuffer
    {
        public const int Capacity = 60;

        private readonly byte[] _frames = new byte[Capacity];
        private int _head;   // index of the newest frame
        private int _count;  // frames recorded so far, up to Capacity

        public int Count => _count;

        public void Push(byte input)
        {
            _head = (_head + 1) % Capacity;
            _frames[_head] = input;
            if (_count < Capacity) _count++;
        }

        /// <summary>Input from <paramref name="framesAgo"/> frames ago (0 = this frame). Neutral if older than the buffer.</summary>
        public byte Get(int framesAgo)
        {
            if (framesAgo < 0 || framesAgo >= _count) return 0;
            int i = (_head - framesAgo) % Capacity;
            if (i < 0) i += Capacity;
            return _frames[i];
        }

        public int Numpad(int framesAgo, bool facingRight) => FrameInput.ToNumpad(Get(framesAgo), facingRight);

        public bool Held(byte button, int framesAgo = 0) => (Get(framesAgo) & button) != 0;

        /// <summary>True if <paramref name="button"/> went from released to held exactly <paramref name="framesAgo"/> frames ago.</summary>
        public bool Pressed(byte button, int framesAgo = 0)
            => Held(button, framesAgo) && !Held(button, framesAgo + 1);

        /// <summary>Most recent frame (frames ago) within <paramref name="window"/> frames where <paramref name="button"/> was pressed, or -1.</summary>
        public int LastPress(byte button, int window)
        {
            for (int f = 0; f < window && f < _count; f++)
                if (Pressed(button, f)) return f;
            return -1;
        }

        public void Clear()
        {
            System.Array.Clear(_frames, 0, Capacity);
            _head = 0;
            _count = 0;
        }

        public void CopyFrom(InputBuffer other)
        {
            System.Array.Copy(other._frames, _frames, Capacity);
            _head = other._head;
            _count = other._count;
        }

        public void AddToHash(ref StateHash hash)
        {
            hash.Add(_count);
            for (int f = 0; f < _count; f++) hash.Add(Get(f));
        }
    }
}
