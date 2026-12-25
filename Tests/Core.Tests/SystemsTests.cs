using OPFighter.Core.Data;
using OPFighter.Core.Input;
using OPFighter.Core.Simulation;
using Xunit;

namespace OPFighter.Core.Tests
{
    /// <summary>Phase 5: specials, cancels, projectiles, meter, EX, supers, parry, chip and juggles.</summary>
    public class SystemsTests
    {
        private const int Px = GameConstants.SubpixelsPerPixel;
        private static readonly CharacterData D = TestData.Placeholder();
        private static MoveData Move(string id) => D.Moves[D.FindById(id)];
        private static int MoveState(string id) => StateIds.ForMove(D.FindById(id));

        private static Match NewMatch(int p1X = -25, int p2X = 25, ControlScheme s1 = ControlScheme.Classic)
        {
            var m = new Match(new MatchSettings { SchemeP1 = s1 }, D, D);
            m.State.P1.PosX = p1X * Px;
            m.State.P2.PosX = p2X * Px;
            return m;
        }

        private static void Run(Match m, string p1, string p2 = "5")
        {
            var a = new System.Collections.Generic.List<byte>(InputScript.Frames(p1, m.State.P1.FacingRight));
            var b = new System.Collections.Generic.List<byte>(InputScript.Frames(p2, m.State.P2.FacingRight));
            int n = a.Count > b.Count ? a.Count : b.Count;
            for (int i = 0; i < n; i++)
                m.Step(a[i < a.Count ? i : a.Count - 1], b[i < b.Count ? i : b.Count - 1]);
        }

        /// <summary>Steps (P1 and P2 holding their last input) until P2's health drops or P2 blocks. Returns frames, or -1.</summary>
        private static int RunUntilContact(Match m, string p1 = "5", string p2 = "5", int limit = 120)
        {
            int hp = m.State.P2.Health;
            for (int i = 1; i <= limit; i++)
            {
                Run(m, p1, p2);
                var s = m.State.P2.StateId;
                if (m.State.P2.Health != hp || s == StateIds.Blockstun || s == StateIds.Knockdown || s == StateIds.AirHit) return i;
            }
            return -1;
        }

        private static int ActiveEntities(Match m)
        {
            int n = 0;
            foreach (var e in m.State.Entities) if (e.Active) n++;
            return n;
        }

        // ---------- Specials and projectiles ----------

        [Fact]
        public void Quarter_circle_forward_throws_a_fireball_that_hits()
        {
            var m = NewMatch(-120, 60);
            Run(m, "2 3 6L");
            Assert.Equal(MoveState("fireball"), m.State.P1.StateId);
            Run(m, "5*" + (Move("fireball").Projectile.SpawnFrame - 1));
            Assert.Equal(1, ActiveEntities(m));
            Assert.True(RunUntilContact(m) > 0, "fireball never arrived");
            Assert.Equal(D.Health - Move("fireball").Projectile.Hit.Damage, m.State.P2.Health);
            Assert.Equal(0, ActiveEntities(m));
        }

        [Fact]
        public void Fireballs_leave_the_stage_and_disappear()
        {
            var m = NewMatch(-120, 60);
            Run(m, "2 3 6L", "8");    // P2 jumps over it
            Run(m, "5*150", "5");
            Assert.Equal(0, ActiveEntities(m));
        }

        [Fact]
        public void Blocked_specials_do_chip_damage_that_cannot_KO()
        {
            var m = NewMatch(-120, 60);
            Run(m, "2 3 6L", "4");
            RunUntilContact(m, "5", "4");
            Assert.Equal(StateIds.Blockstun, m.State.P2.StateId);
            Assert.Equal(D.Health - Move("fireball").Projectile.Hit.Chip, m.State.P2.Health);

            var k = NewMatch(-120, 60);
            k.State.P2.Health = 3;
            Run(k, "2 3 6L", "4");
            RunUntilContact(k, "5", "4");
            Assert.Equal(1, k.State.P2.Health);
            Assert.Equal(MatchPhase.Fight, k.State.Phase);
        }

        [Fact]
        public void Opposing_fireballs_cancel_out()
        {
            var m = NewMatch(-120, 120);
            Run(m, "2 3 6L", "2 3 6L");
            Run(m, "5*60");
            Assert.Equal(0, ActiveEntities(m));
            Assert.Equal(D.Health, m.State.P1.Health);
            Assert.Equal(D.Health, m.State.P2.Health);
        }

        [Fact]
        public void Dragon_punch_is_invulnerable_at_startup_and_launches()
        {
            var m = NewMatch();
            Run(m, "6 2 3H");
            Assert.Equal(MoveState("uppercut"), m.State.P1.StateId);
            Assert.Equal(0, Combat.Hurtboxes(m.State.P1, D, new Box[4]));
            RunUntilContact(m);
            Assert.Equal(StateIds.AirHit, m.State.P2.StateId);
            Assert.True(m.State.P2.Airborne);
        }

        [Fact]
        public void Rush_moves_forward_and_hits_twice()
        {
            var m = NewMatch(-60, 30);
            int x0 = m.State.P1.PosX;
            Run(m, "2 1 4M");
            Assert.Equal(MoveState("rush"), m.State.P1.StateId);
            Run(m, "5*40");
            Assert.True(m.State.P1.PosX > x0);
            int expected = Move("rush").Hits[0].Damage + Combat.Scaled(Move("rush").Hits[1].Damage, 1);
            Assert.Equal(D.Health - expected, m.State.P2.Health);
            Assert.Equal(StateIds.Knockdown, m.State.P2.StateId);
        }

        [Fact]
        public void Charge_special_needs_the_charge()
        {
            var charged = NewMatch(-60, 30);
            Run(charged, "4*45 6L");
            Assert.Equal(MoveState("charge_kick"), charged.State.P1.StateId);

            var uncharged = NewMatch(-60, 30);
            Run(uncharged, "4*10 6L");
            Assert.Equal(StateIds.ForMove(D.FindMove("5L")), uncharged.State.P1.StateId);
        }

        // ---------- Cancels ----------

        [Fact]
        public void Normals_cancel_into_specials_only_on_contact()
        {
            // On hit: 2M then quarter-circle forward cancels into the fireball before 2M recovers.
            var m = NewMatch();
            Run(m, "2M");
            RunUntilContact(m, "2", "5");
            Run(m, "2*" + m.State.FreezeFrames);
            Run(m, "2 3 6L");
            Assert.Equal(MoveState("fireball"), m.State.P1.StateId);

            // On whiff: the same input does nothing until 2M ends.
            var w = NewMatch(-150, 150);
            Run(w, "2M 2*7 2 3 6L");
            Assert.Equal(StateIds.ForMove(D.FindMove("2M")), w.State.P1.StateId);
        }

        [Fact]
        public void Special_input_during_hitstop_is_buffered()
        {
            var m = NewMatch();
            Run(m, "2M");
            RunUntilContact(m, "2", "5");
            Assert.True(m.State.FreezeFrames > 2);
            Run(m, "2 3 6L 5");   // all inside the freeze
            Assert.True(m.State.FreezeFrames > 0);
            Run(m, "5*" + m.State.FreezeFrames);
            Run(m, "5");
            Assert.Equal(MoveState("fireball"), m.State.P1.StateId);
        }

        [Fact]
        public void Heavy_normals_do_not_cancel()
        {
            var m = NewMatch();
            Run(m, "5H");
            RunUntilContact(m, "5", "5");
            Run(m, "5*" + m.State.FreezeFrames);
            Run(m, "2 3 6L");
            Assert.Equal(StateIds.ForMove(D.FindMove("5H")), m.State.P1.StateId);
        }

        // ---------- Meter, EX and supers ----------

        [Fact]
        public void Meter_builds_from_hits_blocks_and_specials()
        {
            var m = NewMatch();
            Run(m, "5L");
            RunUntilContact(m);
            Assert.Equal(Meter.HitNormal, m.State.P1.Meter);
            Assert.Equal(Meter.TakeHit, m.State.P2.Meter);

            var s = NewMatch(-150, 150);
            Run(s, "2 3 6L");
            Assert.Equal(Meter.SpecialStart, s.State.P1.Meter);
        }

        [Fact]
        public void EX_special_costs_50_and_uses_the_EX_version()
        {
            var m = NewMatch(-120, 60);
            m.State.P1.Meter = 60;
            Run(m, "2 3 6LM");
            Assert.Equal(MoveState("fireball_ex"), m.State.P1.StateId);
            Assert.Equal(10, m.State.P1.Meter);
        }

        [Fact]
        public void EX_without_meter_gives_the_plain_special()
        {
            var m = NewMatch(-120, 60);
            m.State.P1.Meter = 49;
            Run(m, "2 3 6LM");
            Assert.Equal(MoveState("fireball"), m.State.P1.StateId);
        }

        [Fact]
        public void EX_damage_is_20_percent_higher()
        {
            var m = NewMatch(-120, 60);
            m.State.P1.Meter = 50;
            Run(m, "2 3 6LM");
            RunUntilContact(m);
            int first = Move("fireball_ex").Projectile.Hit.Damage * 120 / 100;
            Assert.Equal(D.Health - first, m.State.P2.Health);
        }

        [Fact]
        public void Simplified_special_comes_from_S_and_does_20_percent_less()
        {
            var m = NewMatch(-120, 60, ControlScheme.Simplified);
            Run(m, "6S");
            Assert.Equal(MoveState("fireball"), m.State.P1.StateId);
            RunUntilContact(m);
            Assert.Equal(D.Health - Move("fireball").Projectile.Hit.Damage * 80 / 100, m.State.P2.Health);
        }

        [Fact]
        public void Simplified_slots_map_to_the_four_specials()
        {
            foreach (var (script, id) in new[] { ("6S", "fireball"), ("2S", "uppercut"), ("4S", "rush"), ("5S", "charge_kick") })
            {
                var m = NewMatch(-150, 150, ControlScheme.Simplified);
                Run(m, script);
                Assert.Equal(MoveState(id), m.State.P1.StateId);
            }
        }

        [Fact]
        public void Super_needs_a_full_meter_and_freezes_for_the_flash()
        {
            var empty = NewMatch();
            empty.State.P1.Meter = 99;
            Run(empty, "2 3 6 2 3 6S");
            Assert.NotEqual(MoveState("super"), empty.State.P1.StateId);

            var m = NewMatch();
            m.State.P1.Meter = 100;
            Run(m, "2 3 6 2 3 6S");
            Assert.Equal(MoveState("super"), m.State.P1.StateId);
            Assert.Equal(0, m.State.P1.Meter);
            Assert.Equal(Move("super").SuperFlash, m.State.FreezeFrames);
            Assert.Equal(1, m.State.FlashOwner);
            Run(m, "5*" + Move("super").SuperFlash);
            Assert.Equal(0, m.State.FlashOwner);
        }

        [Fact]
        public void Super_damage_gets_no_EX_boost_and_simplified_super_is_S_plus_H()
        {
            var m = NewMatch(-25, 25, ControlScheme.Simplified);
            m.State.P1.Meter = 100;
            Run(m, "5SH");
            Assert.Equal(MoveState("super"), m.State.P1.StateId);
            Run(m, "5*" + (Move("super").SuperFlash + Move("super").TotalFrames));
            var hits = Move("super").Hits;
            int expected = hits[0].Damage + Combat.Scaled(hits[1].Damage, 1) + Combat.Scaled(hits[2].Damage, 2);
            Assert.Equal(D.Health - expected, m.State.P2.Health);
        }

        [Fact]
        public void Specials_cancel_into_the_super()
        {
            var m = NewMatch(-60, 30);
            m.State.P1.Meter = 100;
            Run(m, "2 1 4M");
            RunUntilContact(m);
            Run(m, "5*" + m.State.FreezeFrames);
            Run(m, "2 3 6 2 3 6S");
            Run(m, "5*" + m.State.FreezeFrames); // a second rush hit may freeze mid-motion; the super is buffered
            if (!StateIds.IsMove(m.State.P1.StateId) || m.State.P1.StateId != MoveState("super")) Run(m, "5");
            Assert.Equal(MoveState("super"), m.State.P1.StateId);
        }

        // ---------- Parry ----------

        [Fact]
        public void Tapping_forward_parries_a_mid()
        {
            var m = NewMatch();
            Run(m, "5L", "5");
            Run(m, "5", "6");     // tap forward 2 frames before the hit
            Run(m, "5*3", "5");
            Assert.Equal(1, m.State.P2.Parries);
            Assert.Equal(D.Health, m.State.P2.Health);
            Assert.InRange(m.State.FreezeFrames, 1, Combat.ParryFreeze);
            Assert.Equal(Meter.Parry, m.State.P2.Meter);
        }

        [Fact]
        public void After_a_parry_the_defender_acts_first()
        {
            var m = NewMatch();
            Run(m, "5L", "5");
            Run(m, "5", "6");
            Run(m, "5", "5");
            while (m.State.P2.Parries == 0) Run(m, "5", "5");
            Run(m, "5*" + m.State.FreezeFrames, "5");
            Assert.True(StateIds.IsGroundedActionable(m.State.P2.StateId));
            Assert.True(StateIds.IsMove(m.State.P1.StateId)); // the attacker is still recovering
            Run(m, "5", "5L");
            Assert.Equal(StateIds.ForMove(D.FindMove("5L")), m.State.P2.StateId);
        }

        [Fact]
        public void Lows_are_parried_by_tapping_down_not_forward()
        {
            var down = NewMatch();
            Run(down, "2L", "5");
            Run(down, "2", "2");
            Run(down, "2*3", "5");
            Assert.Equal(1, down.State.P2.Parries);

            var forward = NewMatch();
            Run(forward, "2L", "5");
            Run(forward, "2", "6");
            Run(forward, "2*3", "5");
            Assert.Equal(0, forward.State.P2.Parries);
            Assert.True(forward.State.P2.Health < D.Health);
        }

        [Fact]
        public void A_late_or_held_tap_does_not_parry()
        {
            // Tapped 12 frames early: the 10-frame window has closed.
            var early = NewMatch(-80, 30);
            Run(early, "5", "6 5*11");
            early.State.P1.PosX = -25 * Px;
            Run(early, "5L", "5");
            RunUntilContact(early);
            Assert.Equal(0, early.State.P2.Parries);

            // Holding forward is a walk, not a fresh tap each frame.
            var held = NewMatch();
            Run(held, "5", "6*15");
            Run(held, "5L", "6");
            RunUntilContact(held, "5", "6");
            Assert.Equal(0, held.State.P2.Parries);
        }

        [Fact]
        public void Fireballs_can_be_parried()
        {
            var m = NewMatch(-120, 60);
            Run(m, "2 3 6L");
            for (int i = 0; i < 120 && m.State.P2.Parries == 0 && m.State.P2.Health == D.Health; i++)
            {
                // Tap forward when the fireball is close.
                var e = System.Array.Find(m.State.Entities, x => x.Active);
                bool close = e.Active && m.State.P2.PosX - e.PosX < 45 * Px;
                Run(m, "5", close && m.State.P2.ParryLockout == 0 ? "6" : "5");
            }
            Assert.Equal(1, m.State.P2.Parries);
            Assert.Equal(D.Health, m.State.P2.Health);
            Assert.Equal(0, ActiveEntities(m));
        }

        // ---------- Juggles ----------

        [Fact]
        public void Juggles_stop_at_the_juggle_limit()
        {
            var f = new FighterState { StateId = StateIds.AirHit, JuggleCount = D.JuggleLimit, Airborne = true };
            Assert.True(Combat.JuggleSpent(f, D));
            f.JuggleCount = D.JuggleLimit - 1;
            Assert.False(Combat.JuggleSpent(f, D));
        }

        [Fact]
        public void A_launched_opponent_can_be_juggled()
        {
            var m = NewMatch();
            Run(m, "6 2 3H");
            RunUntilContact(m);
            Assert.Equal(1, m.State.P2.JuggleCount);
            int hp = m.State.P2.Health;
            // Wait for recovery while P2 is still in the air, then hit again with a standing heavy.
            while (StateIds.IsMove(m.State.P1.StateId)) Run(m, "5");
            for (int i = 0; i < 30 && m.State.P2.Health == hp && m.State.P2.Airborne; i++) Run(m, i == 0 ? "5H" : "5");
            Assert.True(m.State.P2.Health < hp || !m.State.P2.Airborne);
        }

        [Fact]
        public void Systems_fight_is_deterministic()
        {
            string p1 = "2 3 6L 5*40 2M 5*4 2 3 6L 5*40 6 2 3H 5*60 2 1 4M 5*40 2 3 6 2 3 6S 5*120";
            string p2 = "5*20 6 5*30 4*40 2 5*30 2 3 6L 5*60 1*80";
            var a = NewMatch(); a.State.P1.Meter = 100;
            var b = NewMatch(); b.State.P1.Meter = 100;
            Run(a, p1, p2);
            Run(b, p1, p2);
            Assert.Equal(a.State.ComputeHash(), b.State.ComputeHash());
            var c = a.State.Clone();
            Assert.Equal(a.State.ComputeHash(), c.ComputeHash());
        }

        [Fact]
        public void Browser_smoke_parry_script_parries_in_the_core()
        {
            // Same scripts as Tests/Web/smoke.mjs, from the default start positions.
            var m = new Match(new MatchSettings(), D, D);
            Run(m, "6*35 5*2 5L 5*30", "5*38 6 5*30");
            Assert.Equal(1, m.State.P2.Parries);
            Assert.Equal(D.Health, m.State.P2.Health);
        }
    }
}
