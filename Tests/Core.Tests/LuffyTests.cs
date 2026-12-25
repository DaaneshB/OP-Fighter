using OPFighter.Core.Art;
using OPFighter.Core.Data;
using OPFighter.Core.Input;
using OPFighter.Core.Simulation;
using Xunit;

namespace OPFighter.Core.Tests
{
    /// <summary>Phase 8: Luffy's kit from the requirements doc, checked against the real data files.</summary>
    public class LuffyTests
    {
        private const int Px = GameConstants.SubpixelsPerPixel;
        private static readonly CharacterData L = TestData.Character("luffy");
        private static MoveData Move(string id) => L.Moves[L.FindById(id)];
        private static int MoveState(string id) => StateIds.ForMove(L.FindById(id));

        private static Match NewMatch(int p1X, int p2X, ControlScheme s1 = ControlScheme.Classic, int meter = 0)
        {
            var m = new Match(new MatchSettings { SchemeP1 = s1 }, L, L);
            m.State.P1.PosX = p1X * Px;
            m.State.P2.PosX = p2X * Px;
            m.State.P1.Meter = meter;
            return m;
        }

        private static void Run(Match m, string p1, string p2 = "5")
        {
            var a = new System.Collections.Generic.List<byte>(InputScript.Frames(p1, m.State.P1.FacingRight));
            var b = new System.Collections.Generic.List<byte>(InputScript.Frames(p2, m.State.P2.FacingRight));
            int n = a.Count > b.Count ? a.Count : b.Count;
            for (int i = 0; i < n; i++) m.Step(a[i < a.Count ? i : a.Count - 1], b[i < b.Count ? i : b.Count - 1]);
        }

        /// <summary>Runs until P2 is hit or blocks, or the limit passes. True on contact.</summary>
        private static bool Contact(Match m, string p2 = "5", int limit = 90)
        {
            int hp = m.State.P2.Health;
            for (int i = 0; i < limit; i++)
            {
                Run(m, "5", p2);
                int s = m.State.P2.StateId;
                if (m.State.P2.Health != hp || s == StateIds.Blockstun || s == StateIds.Hitstun || s == StateIds.Knockdown || s == StateIds.AirHit) return true;
            }
            return false;
        }

        [Fact]
        public void Luffy_loads_with_his_health_and_full_kit()
        {
            Assert.Equal(1000, L.Health);
            foreach (var id in new[] { "pistol_l", "pistol_m", "pistol_h", "pistol_ex", "gatling", "gatling_ex", "rocket", "rocket_ex",
                                       "whip", "whip_ex", "gigant_bazooka", "throw" })
                Assert.True(L.FindById(id) >= 0, id);
            Assert.Equal(L.FindById("gigant_bazooka"), L.FindSuper());
        }

        [Fact]
        public void Rubber_limbs_reach_far_but_recover_slowly()
        {
            var jab = Move("stand_light"); var med = Move("stand_medium"); var heavy = Move("stand_heavy");
            int Reach(MoveData mv) => mv.Hits[0].Box.X + mv.Hits[0].Box.W;
            Assert.True(Reach(med) > Reach(jab) * 1.5 && Reach(heavy) > Reach(med));
            Assert.True(med.TotalFrames - med.Hits[0].ActiveEnd >= 18, "5M recovery");
            Assert.True(heavy.TotalFrames - heavy.Hits[0].ActiveEnd >= 25, "5H recovery");
            // The stretched limb stays hittable after the hit ends, so a whiff can be punished at range.
            foreach (var mv in new[] { med, heavy, Move("crouch_medium"), Move("pistol_h") })
            {
                var arm = mv.Hurtboxes[mv.Hurtboxes.Count - 1];
                Assert.True(arm.End > mv.Hits[0].ActiveEnd + 5 && arm.Box.X + arm.Box.W >= Reach(mv) - 4, mv.Id);
            }
        }

        [Fact]
        public void Whiffed_heavy_is_punished_on_its_arm_from_out_of_range()
        {
            var m = NewMatch(-70, 70); // 140 px apart: the hammer reaches 114, short of P2's body
            Run(m, "5H");
            Run(m, "5*14");
            Assert.Equal(1000, m.State.P2.Health); // the hammer fell short
            Run(m, "5", "5H"); // P2 sticks out its own heavy at the stretched arm
            Run(m, "5*20");
            Assert.True(m.State.P1.Health < 1000, "the arm should be hittable");
        }

        [Theory]
        [InlineData("L", "pistol_l")]
        [InlineData("M", "pistol_m")]
        [InlineData("H", "pistol_h")]
        public void Pistol_strength_sets_its_range(string button, string id)
        {
            var m = NewMatch(-120, 60);
            Run(m, "2 3 6" + button);
            Assert.Equal(MoveState(id), m.State.P1.StateId);
            Assert.True(Move("pistol_l").Hits[0].Box.W < Move("pistol_m").Hits[0].Box.W
                     && Move("pistol_m").Hits[0].Box.W < Move("pistol_h").Hits[0].Box.W);
        }

        [Fact]
        public void Heavy_pistol_hits_at_long_range_and_light_does_not()
        {
            var far = NewMatch(-80, 70); // 150 px
            Run(far, "2 3 6H");
            Assert.True(Contact(far));
            var near = NewMatch(-80, 70);
            Run(near, "2 3 6L");
            Assert.False(Contact(near, "5", Move("pistol_l").TotalFrames));
        }

        [Fact]
        public void Any_strength_EX_pistol_is_gear_second()
        {
            foreach (var buttons in new[] { "LM", "MH", "LH" })
            {
                var m = NewMatch(-80, 60, meter: 100);
                Run(m, "2 3 6" + buttons);
                Assert.Equal(MoveState("pistol_ex"), m.State.P1.StateId);
                Assert.Equal(50, m.State.P1.Meter);
            }
        }

        [Fact]
        public void Simplified_slots_map_to_luffys_specials()
        {
            foreach (var (dir, id) in new[] { ("6", "pistol_m"), ("4", "gatling"), ("2", "rocket"), ("5", "whip") })
            {
                var m = NewMatch(-80, 60, ControlScheme.Simplified);
                Run(m, dir + "S");
                Assert.Equal(MoveState(id), m.State.P1.StateId);
            }
        }

        [Fact]
        public void Gatling_lands_every_hit_up_close_and_knocks_down()
        {
            var m = NewMatch(-25, 25);
            Run(m, "2 1 4L");
            Assert.Equal(MoveState("gatling"), m.State.P1.StateId);
            int hits = 0, hp = m.State.P2.Health;
            for (int i = 0; i < 120 && m.State.P1.StateId == MoveState("gatling"); i++)
            {
                Run(m, "5");
                if (m.State.P2.Health < hp) { hits++; hp = m.State.P2.Health; }
            }
            Assert.Equal(Move("gatling").Hits.Count, hits);
            Run(m, "5*4");
            Assert.Equal(StateIds.Knockdown, m.State.P2.StateId);
        }

        [Fact]
        public void Rocket_is_invulnerable_at_startup_and_launches()
        {
            var m = NewMatch(-25, 25);
            // P2's 5H is active from frame 12; the Rocket starts on frame 12, so the heavy meets its invulnerable frames.
            Run(m, "5*9", "5H");
            Run(m, "6 2 3H", "5");
            Assert.Equal(MoveState("rocket"), m.State.P1.StateId);
            Run(m, "5*12");
            Assert.Equal(1000, m.State.P1.Health);
            Assert.True(m.State.P2.Health < 1000);
            Assert.Equal(StateIds.AirHit, m.State.P2.StateId);
        }

        [Fact]
        public void Whip_is_a_low_knockdown_from_charge()
        {
            var w = Move("whip");
            Assert.Equal(Guard.Low, w.Hits[0].Guard);
            Assert.True(w.Hits[0].Knockdown);
            var m = NewMatch(-40, 40);
            Run(m, "1*45 6L"); // charge down-back so Luffy stays put
            Assert.Equal(MoveState("whip"), m.State.P1.StateId);
            Run(m, "5", "4*30"); // standing block does not stop a low
            Assert.True(m.State.P2.Health < 1000 || Contact(m, "4"));
            Assert.True(m.State.P2.Health < 1000);
        }

        [Fact]
        public void Gigant_bazooka_takes_a_full_meter_and_hits_for_300()
        {
            var m = NewMatch(-60, 40, meter: 100);
            Run(m, "2 3 6 2 3 6S");
            Assert.Equal(MoveState("gigant_bazooka"), m.State.P1.StateId);
            Assert.Equal(0, m.State.P1.Meter);
            Assert.True(Contact(m, "5", 140));
            Assert.Equal(1000 - 300, m.State.P2.Health);
        }

        [Fact]
        public void Shipped_luffy_sprites_match_his_moves()
        {
            var s = SpriteSet.FromJson(System.IO.File.ReadAllText(System.IO.Path.Combine(
                TestData.DataDir(), "..", "Art", "characters", "luffy", "sprites.json")));
            Assert.Empty(s.CheckAgainst(L));
        }
    }
}
