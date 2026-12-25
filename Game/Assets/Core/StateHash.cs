namespace OPFighter.Core
{
    /// <summary>
    /// FNV-1a hash over integers. Used to check that the same inputs always produce
    /// the same match state (replay and determinism tests).
    /// </summary>
    public struct StateHash
    {
        private const uint OffsetBasis = 2166136261;
        private const uint Prime = 16777619;

        private uint _value;
        private bool _started;

        public uint Value => _started ? _value : OffsetBasis;

        public void Add(int number)
        {
            if (!_started) { _value = OffsetBasis; _started = true; }
            unchecked
            {
                uint n = (uint)number;
                for (int i = 0; i < 4; i++)
                {
                    _value ^= n & 0xFF;
                    _value *= Prime;
                    n >>= 8;
                }
            }
        }

        public void Add(bool flag) => Add(flag ? 1 : 0);
    }
}
