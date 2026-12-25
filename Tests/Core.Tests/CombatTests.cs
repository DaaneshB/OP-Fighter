using OPFighter.Core.Data;
using OPFighter.Core.Input;
using OPFighter.Core.Simulation;
using Xunit;

namespace OPFighter.Core.Tests
{
    public class CombatTests
    {
        private const int Px = GameConstants.SubpixelsPerPixel;
        private static readonly CharacterData D = TestData.Placeholder();
        private static MoveData Move(string input) => D.Moves[D.FindMove(input)];

        private static Match NewMatch(int p1X = -25, int p2X = 25)
        {
            var m = new Match(new MatchSettings(), D, D);
            m.State.P1.PosX = p1X * Px;
            m.State.P2.PosX = p2X * Px;
            return m;
        }

        /// <summary>Steps both players with scripts relative to their own facing. The shorter script holds its last frame.</summary>
        private static void Run(Match m, string p1, string p2 = "5")
        {
            var a = new System.Collections.Generic.List<byte>(InputScript.Frames(p1, m.State.P1.FacingRight));
            var b = new System.Collections.Generic.List<byte>(InputScript.Frames(p2, m.State.P2.FacingRight));
            int n = a.Count > b.Count ? a.Count : b.Count;
            for (int i = 0; i < n; i++)
                m.Step(a[i < a.Count ? i : a.Count - 1], b[i < b.Count ? i : b.Count - 1]);
        }

        /// <summary>Steps until P2's health changes or P2 enters blockstun, up to a limit. Returns frames stepped.</summary>
        private static int RunUntilContact(Match m, string p1Hold, string p2Hold, int limit = 60)
        {
            int hp = m.State.P2.Health;
            for (int i = 1; i <= limit; i++)
            {
                Run(m, p1Hold, p2Hold);
                if (m.State.P2.Health != hp || m.State.P2.StateId == StateIds.Blockstun || m.State.P2.StateId == StateIds.Knockdown) return i;
            }
            return -1;
        }

        [Fact]
        public void Placeholder_has_all_ten_moves()
        {
            foreach (var input in new[] { "5L", "5M", "5H", "2L", "2M", "2H", "jL", "jM", "jH", "throw" })
                Assert.True(D.FindMove(input) >= 0, input);
        }

        [Fact]
        public void Standing_light_hits_on_its_first_active_frame()
        {
            var m = NewMatch();
            Run(m, "5L");
            Assert.Equal(StateIds.ForMove(D.FindMove("5L")), m.State.P1.StateId);
            int frames = 1 + RunUntilContact(m, "5", "5");
            Assert.Equal(Move("5L").Startup, frames);
            Assert.Equal(D.Health - Move("5L").Hits[0].Damage, m.State.P2.Health);
            Assert.Equal(StateIds.Hitstun, m.State.P2.StateId);
            Assert.Equal(Move("5L").Hits[0].Hitstop, m.State.FreezeFrames);
        }

        [Fact]
        public void Hitstop_freezes_both_fighters_and_the_timer()
        {
            var m = NewMatch();
            Run(m, "5L");
            RunUntilContact(m, "5", "5");
            var before = m.State.Clone();
            Run(m, "5*" + (Move("5L").Hits[0].Hitstop - 1));
            Assert.Equal(before.P1.StateFrame, m.State.P1.StateFrame);
            Assert.Equal(before.P2.PosX, m.State.P2.PosX);
            Assert.Equal(before.RoundTimer, m.State.RoundTimer);
            Run(m, "5*2");
            Assert.NotEqual(before.P1.StateFrame, m.State.P1.StateFrame);
        }

        [Fact]
        public void A_move_hits_only_once()
        {
            var m = NewMatch();
            Run(m, "5L");
            RunUntilContact(m, "5", "5");
            Run(m, "5*30");
            Assert.Equal(D.Health - Move("5L").Hits[0].Damage, m.State.P2.Health);
        }

        [Fact]
        public void Light_is_plus_four_on_hit_and_plus_one_on_block()
        {
            Assert.Equal(4, Advantage(block: false));
            Assert.Equal(1, Advantage(block: true));
        }

        /// <summary>Frames between P1 becoming free and P2 becoming free after a 5L.</summary>
        private static int Advantage(bool block)
        {
            var m = NewMatch();
            string hold = block ? "4" : "5";
            Run(m, "5L", hold);
            RunUntilContact(m, "5", hold);
            Run(m, "5*" + Move("5L").Hits[0].Hitstop, hold);
            int p1Free = -1, p2Free = -1;
            for (int i = 1; i <= 40 && (p1Free < 0 || p2Free < 0); i++)
            {
                Run(m, "5", hold);
                if (p1Free < 0 && !Combat.Handles(m.State.P1.StateId)) p1Free = i;
                if (p2Free < 0 && !Combat.Handles(m.State.P2.StateId)) p2Free = i;
            }
            return p2Free - p1Free;
        }

        [Fact]
        public void Holding_back_blocks_a_mid_with_no_damage()
        {
            var m = NewMatch();
            Run(m, "5M", "4");
            RunUntilContact(m, "5", "4");
            Assert.Equal(StateIds.Blockstun, m.State.P2.StateId);
            Assert.Equal(D.Health, m.State.P2.Health);
            Assert.Equal(Move("5M").Hits[0].Blockstun, m.State.P2.Blockstun);
        }

        [Fact]
        public void Lows_must_be_blocked_crouching()
        {
            var standing = NewMatch();
            Run(standing, "2L", "4");
            RunUntilContact(standing, "2", "4");
            Assert.Equal(StateIds.Hitstun, standing.State.P2.StateId);

            var crouching = NewMatch();
            Run(crouching, "2L", "1");
            RunUntilContact(crouching, "2", "1");
            Assert.Equal(StateIds.Blockstun, crouching.State.P2.StateId);
            Assert.Equal(D.Health, crouching.State.P2.Health);
        }

        [Fact]
        public void Overheads_must_be_blocked_standing()
        {
            Assert.Equal(StateIds.Hitstun, JumpInHeavy("1"));
            Assert.Equal(StateIds.Blockstun, JumpInHeavy("4"));
        }

        private static int JumpInHeavy(string p2Hold)
        {
            // Jump from far enough that jH comes out low, on the way down.
            var m = NewMatch(-110, 30);
            Run(m, "9*28", "5");
            Run(m, "9H", "5");
            Assert.True(StateIds.IsMove(m.State.P1.StateId));
            Assert.True(RunUntilContact(m, "5", p2Hold) > 0, "jump-in never connected");
            return m.State.P2.StateId;
        }

        [Fact]
        public void Pushback_separates_the_fighters()
        {
            var m = NewMatch();
            int gap0 = m.State.P2.PosX - m.State.P1.PosX;
            Run(m, "5L");
            RunUntilContact(m, "5", "5");
            Run(m, "5*30");
            Assert.True(m.State.P2.PosX - m.State.P1.PosX > gap0);
        }

        [Fact]
        public void Pushback_moves_the_attacker_when_the_defender_is_cornered()
        {
            int wall = GameConstants.StageHalfWidthPx;
            var m = NewMatch(wall - 70, wall - 20);
            Run(m, "5*2");
            int p2x = m.State.P2.PosX, p1x = m.State.P1.PosX;
            Run(m, "5L");
            RunUntilContact(m, "5", "5");
            Run(m, "5*30");
            Assert.Equal(p2x, m.State.P2.PosX);
            Assert.True(m.State.P1.PosX < p1x);
        }

        [Fact]
        public void Combo_damage_scales_down()
        {
            Assert.Equal(100, Combat.Scaled(100, 0));
            Assert.Equal(80, Combat.Scaled(100, 2));
            Assert.Equal(30, Combat.Scaled(100, 7));
            Assert.Equal(30, Combat.Scaled(100, 20));
        }

        [Fact]
        public void Link_after_light_is_scaled_and_counted()
        {
            var m = NewMatch();
            Run(m, "5L");
            RunUntilContact(m, "5", "5");
            int afterFirst = m.State.P2.Health;
            Run(m, "5*" + Move("5L").Hits[0].Hitstop);
            // Wait for P1 to recover, then link a second light while P2 is still in hitstun.
            while (Combat.Handles(m.State.P1.StateId)) Run(m, "5");
            Assert.Equal(StateIds.Hitstun, m.State.P2.StateId);
            Run(m, "5L");
            RunUntilContact(m, "5", "5");
            Assert.Equal(afterFirst - Combat.Scaled(Move("5L").Hits[0].Damage, 1), m.State.P2.Health);
            Assert.Equal(2, m.State.P2.ComboHits);
        }

        [Fact]
        public void Combo_count_resets_once_hitstun_ends()
        {
            var m = NewMatch();
            Run(m, "5L");
            RunUntilContact(m, "5", "5");
            Run(m, "5*40");
            Assert.Equal(StateIds.Idle, m.State.P2.StateId);
            Assert.Equal(0, m.State.P2.ComboHits);
        }

        [Fact]
        public void Sweep_knocks_down_and_the_floor_is_invulnerable()
        {
            var m = NewMatch();
            Run(m, "2H");
            RunUntilContact(m, "2", "5");
            Assert.Equal(StateIds.Knockdown, m.State.P2.StateId);
            Assert.Equal(0, Combat.Hurtboxes(m.State.P2, D, new Box[4]));
            Run(m, "5*" + (Move("2H").Hits[0].Hitstop + D.KnockdownFrames + 2));
            Assert.Equal(StateIds.Idle, m.State.P2.StateId);
        }

        [Fact]
        public void Air_hit_falls_into_a_knockdown()
        {
            // P2 jumps into a standing heavy just as it becomes active.
            var m = NewMatch();
            Run(m, "5H 5*4", "5");
            Run(m, "5", "8");
            Assert.True(RunUntilContact(m, "5", "5") > 0, "5H never caught the jump");
            Assert.Equal(StateIds.AirHit, m.State.P2.StateId);
            for (int i = 0; i < 120 && m.State.P2.StateId == StateIds.AirHit; i++) Run(m, "5");
            Assert.Equal(StateIds.Knockdown, m.State.P2.StateId);
            Assert.False(m.State.P2.Airborne);
        }

        [Fact]
        public void Air_attack_only_once_per_jump()
        {
            var m = NewMatch(-150, 150);
            Run(m, "8*6");
            Run(m, "8L");
            Assert.True(StateIds.IsMove(m.State.P1.StateId));
            Run(m, "5*" + Move("jL").TotalFrames);
            Assert.True(m.State.P1.Airborne);
            Assert.Equal(StateIds.Air, m.State.P1.StateId);
            Run(m, "5M");
            Assert.Equal(StateIds.Air, m.State.P1.StateId);
        }

        [Fact]
        public void Throw_grabs_a_standing_opponent()
        {
            var m = NewMatch();
            Run(m, "5LM");
            Assert.Equal(StateIds.ForMove(D.FindMove("throw")), m.State.P1.StateId);
            RunUntilContact(m, "5", "5");
            Assert.Equal(StateIds.Knockdown, m.State.P2.StateId);
            Assert.Equal(D.Health - Move("throw").Throw.Damage, m.State.P2.Health);
        }

        [Fact]
        public void Back_throw_swaps_sides()
        {
            var m = NewMatch();
            Run(m, "5LM");
            RunUntilContact(m, "4", "5");
            Assert.True(m.State.P2.PosX < m.State.P1.PosX);
        }

        [Fact]
        public void Throw_misses_out_of_range_and_whiffs_into_recovery()
        {
            var m = NewMatch(-60, 60);
            Run(m, "5LM");
            Assert.Equal(-1, RunUntilContact(m, "5", "5", Move("throw").TotalFrames));
            Assert.Equal(D.Health, m.State.P2.Health);
        }

        [Fact]
        public void Throws_cannot_grab_a_jumping_opponent()
        {
            var m = NewMatch();
            Run(m, "5LM", "8");
            Assert.Equal(-1, RunUntilContact(m, "5", "8", Move("throw").TotalFrames));
        }

        [Fact]
        public void Trades_hit_both_fighters()
        {
            var m = NewMatch();
            Run(m, "5L", "5L");
            RunUntilContact(m, "5", "5");
            Assert.Equal(D.Health - Move("5L").Hits[0].Damage, m.State.P1.Health);
            Assert.Equal(D.Health - Move("5L").Hits[0].Damage, m.State.P2.Health);
        }

        [Fact]
        public void Health_reaching_zero_is_a_KO_and_stops_the_timer()
        {
            var m = NewMatch();
            m.State.P2.Health = 10;
            Run(m, "5L");
            RunUntilContact(m, "5", "5");
            Assert.Equal(0, m.State.P2.Health);
            Assert.Equal(MatchPhase.KO, m.State.Phase);
            int timer = m.State.RoundTimer;
            Run(m, "5*30");
            Assert.Equal(timer, m.State.RoundTimer);
        }

        [Fact]
        public void Fight_with_hits_is_deterministic()
        {
            string p1 = "5L 5*20 2M 5*30 6*10 5LM 5*30 9*8 9H 5*40 2H 5*60";
            string p2 = "5*10 4*30 1*20 8 5*30 5L 5*40 1*60";
            var a = NewMatch();
            var b = NewMatch();
            Run(a, p1, p2);
            Run(b, p1, p2);
            Assert.Equal(a.State.ComputeHash(), b.State.ComputeHash());
            Assert.True(a.State.P1.Health < D.Health || a.State.P2.Health < D.Health, "script never landed a hit");
        }

        [Fact]
        public void Active_hitboxes_show_only_during_active_frames()
        {
            var m = NewMatch(-150, 150);
            var boxes = new Box[4];
            Run(m, "5L");
            int startup = Move("5L").Startup;
            for (int frame = 1; frame <= Move("5L").TotalFrames; frame++)
            {
                bool active = frame >= startup && frame <= Move("5L").Hits[0].ActiveEnd;
                Assert.Equal(active ? 1 : 0, Combat.ActiveHitboxes(m.State.P1, D, boxes));
                Run(m, "5");
            }
        }
    }
}
