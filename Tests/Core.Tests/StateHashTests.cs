using OPFighter.Core;
using Xunit;

namespace OPFighter.Core.Tests
{
    public class StateHashTests
    {
        [Fact]
        public void Same_values_give_same_hash()
        {
            var a = new StateHash();
            var b = new StateHash();
            foreach (int v in new[] { 1, -2, 300000, int.MinValue })
            {
                a.Add(v);
                b.Add(v);
            }
            Assert.Equal(a.Value, b.Value);
        }

        [Fact]
        public void Order_changes_the_hash()
        {
            var a = new StateHash();
            a.Add(1); a.Add(2);
            var b = new StateHash();
            b.Add(2); b.Add(1);
            Assert.NotEqual(a.Value, b.Value);
        }

        [Fact]
        public void Matches_known_fnv1a_value()
        {
            // FNV-1a of the 4 little-endian bytes of 0: four rounds of (h ^ 0) * prime.
            var h = new StateHash();
            h.Add(0);
            uint expected = 2166136261;
            unchecked { for (int i = 0; i < 4; i++) expected *= 16777619; }
            Assert.Equal(expected, h.Value);
        }
    }
}
