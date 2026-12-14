using OPFighter.Core.Input;
using Xunit;

namespace OPFighter.Core.Tests
{
    public class MotionDetectorTests
    {
        private static bool Detect(string script, Motion m, bool facingRight = true)
            => MotionDetector.Detect(InputScript.Buffer(script, facingRight), m, facingRight);

        [Theory]
        [InlineData("2 3 6")]
        [InlineData("2*3 3*2 6*2")]
        [InlineData("1 3 6")]          // lenient start
        [InlineData("2 3 9")]          // lenient end (up-forward)
        [InlineData("5*20 2 3 6")]
        public void Qcf_is_detected(string script) => Assert.True(Detect(script, Motion.Qcf));

        [Theory]
        [InlineData("2 6")]            // diagonal skipped
        [InlineData("3*10")]           // just holding down-forward
        [InlineData("2 3")]            // never reached forward
        [InlineData("6 3 2")]          // backwards order
        [InlineData("2 3 6 5*12")]     // finished too long ago
        [InlineData("2*2 5*11 3 6")]   // too slow overall
        public void Qcf_is_not_detected(string script) => Assert.False(Detect(script, Motion.Qcf));

        [Fact]
        public void Qcf_follows_facing()
        {
            Assert.True(Detect("2 3 6", Motion.Qcf, facingRight: false));
            // Same screen inputs that are a QCF facing right are a QCB facing left.
            var b = InputScript.Buffer("2 3 6", facingRight: true);
            Assert.True(MotionDetector.Detect(b, Motion.Qcb, facingRight: false));
            Assert.False(MotionDetector.Detect(b, Motion.Qcf, facingRight: false));
        }

        [Theory]
        [InlineData("2 1 4", true)]
        [InlineData("3 1 7", true)]
        [InlineData("2 4", false)]
        public void Qcb(string script, bool expected) => Assert.Equal(expected, Detect(script, Motion.Qcb));

        [Theory]
        [InlineData("6 2 3", true)]
        [InlineData("6 5 2 3", true)]    // neutral between forward and down is allowed
        [InlineData("3 2 3", true)]      // shortcut: down-forward, down, down-forward
        [InlineData("6 3 2 3", true)]
        [InlineData("2 3 6", false)]     // a QCF is not a DP
        [InlineData("6 2*20 3", false)]  // too slow
        public void Dp(string script, bool expected) => Assert.Equal(expected, Detect(script, Motion.Dp));

        [Theory]
        [InlineData("2 3 6 2 3 6", true)]
        [InlineData("2 3 6 5 2 3 6", true)]
        [InlineData("2*5 3*5 6*5 2*5 3*5 6", false)] // first step ends 21 frames back: over the 20-frame window
        [InlineData("2 3 6", false)]
        public void Double_qcf(string script, bool expected) => Assert.Equal(expected, Detect(script, Motion.DoubleQcf));

        [Theory]
        [InlineData("4*40 6", true)]
        [InlineData("1*40 6", true)]       // down-back charges too
        [InlineData("4*40 5*5 6", true)]   // short gap through neutral
        [InlineData("4*39 6", false)]      // one frame short
        [InlineData("4*40 5*11 6", false)] // released too long before forward
        [InlineData("4*40 6 5*11", false)] // forward was too long ago
        [InlineData("6*40 4", false)]      // reversed
        public void Charge(string script, bool expected) => Assert.Equal(expected, Detect(script, Motion.Charge));

        [Fact]
        public void Charge_follows_facing()
        {
            Assert.True(Detect("4*45 6", Motion.Charge, facingRight: false));
        }
    }
}
