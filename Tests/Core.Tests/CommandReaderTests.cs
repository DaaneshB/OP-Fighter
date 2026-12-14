using OPFighter.Core.Input;
using Xunit;

namespace OPFighter.Core.Tests
{
    public class CommandReaderTests
    {
        private static Command Read(string script, ControlScheme scheme = ControlScheme.Classic, bool facingRight = true)
            => CommandReader.Read(InputScript.Buffer(script, facingRight), facingRight, scheme);

        [Fact]
        public void No_button_press_means_no_command()
        {
            Assert.Equal(CommandKind.None, Read("2 3 6").Kind);
            Assert.Equal(CommandKind.None, Read("6L 6L").Kind); // held, not pressed this frame
        }

        [Fact]
        public void Plain_button_is_a_normal_with_direction()
        {
            var c = Read("5 2M");
            Assert.Equal(CommandKind.Normal, c.Kind);
            Assert.Equal(Strength.Medium, c.Strength);
            Assert.Equal(2, c.Direction);
        }

        [Theory]
        [InlineData("2 3 6L", Motion.Qcf, Strength.Light)]
        [InlineData("2 1 4H", Motion.Qcb, Strength.Heavy)]
        [InlineData("6 2 3M", Motion.Dp, Strength.Medium)]
        [InlineData("4*40 6H", Motion.Charge, Strength.Heavy)]
        public void Classic_specials(string script, Motion motion, Strength strength)
        {
            var c = Read(script);
            Assert.Equal(CommandKind.Special, c.Kind);
            Assert.Equal(motion, c.Motion);
            Assert.Equal(strength, c.Strength);
            Assert.False(c.IsEx);
            Assert.False(c.IsSimplified);
        }

        [Fact]
        public void Dp_wins_over_qcf_when_both_fit()
        {
            // 6 2 3 6 contains both a DP (6 2 3) and a QCF (2 3 6). DP is checked first.
            Assert.Equal(Motion.Dp, Read("6 2 3 6L").Motion);
        }

        [Theory]
        [InlineData("2 3 6LM")]   // same frame
        [InlineData("2 3L 6LM")]  // one frame apart
        [InlineData("2 3 6M 6MH")]
        public void Two_attack_buttons_make_ex(string script)
        {
            var c = Read(script);
            Assert.Equal(CommandKind.Special, c.Kind);
            Assert.True(c.IsEx);
        }

        [Fact]
        public void Buttons_too_far_apart_are_not_ex()
        {
            var c = Read("5L 5 5 5 5 2 3 6M");
            Assert.Equal(CommandKind.Special, c.Kind);
            Assert.False(c.IsEx);
        }

        [Fact]
        public void Classic_super_is_double_qcf_plus_s()
        {
            var c = Read("2 3 6 2 3 6S");
            Assert.Equal(CommandKind.Super, c.Kind);
            Assert.False(c.IsSimplified);
        }

        [Fact]
        public void Specials_work_facing_left()
        {
            var c = Read("2 3 6L", facingRight: false);
            Assert.Equal(Motion.Qcf, c.Motion);
        }

        [Theory]
        [InlineData("5S", SimplifiedSlot.Neutral)]
        [InlineData("6S", SimplifiedSlot.Forward)]
        [InlineData("9S", SimplifiedSlot.Forward)]
        [InlineData("4S", SimplifiedSlot.Back)]
        [InlineData("2S", SimplifiedSlot.Down)]
        [InlineData("1S", SimplifiedSlot.Down)]
        [InlineData("8S", SimplifiedSlot.Neutral)]
        public void Simplified_s_plus_direction_picks_a_special(string script, SimplifiedSlot slot)
        {
            var c = Read(script, ControlScheme.Simplified);
            Assert.Equal(CommandKind.Special, c.Kind);
            Assert.Equal(slot, c.Slot);
            Assert.True(c.IsSimplified);
        }

        [Theory]
        [InlineData("5SH")]
        [InlineData("5S 5SH")]
        [InlineData("5H 5HS")]
        public void Simplified_super_is_s_plus_h(string script)
        {
            var c = Read(script, ControlScheme.Simplified);
            Assert.Equal(CommandKind.Super, c.Kind);
            Assert.True(c.IsSimplified);
        }

        [Fact]
        public void Simplified_ex_is_s_with_light_and_medium()
        {
            var c = Read("6LMS", ControlScheme.Simplified);
            Assert.Equal(CommandKind.Special, c.Kind);
            Assert.True(c.IsEx);
            Assert.Equal(SimplifiedSlot.Forward, c.Slot);
        }

        [Fact]
        public void Simplified_players_can_still_use_motions_and_normals()
        {
            Assert.Equal(Motion.Qcf, Read("2 3 6L", ControlScheme.Simplified).Motion);
            Assert.Equal(CommandKind.Normal, Read("5M", ControlScheme.Simplified).Kind);
        }

        [Fact]
        public void S_in_classic_is_not_a_special()
        {
            Assert.Equal(CommandKind.Normal, Read("6S").Kind);
        }
    }
}
