using System.Collections.Generic;
using OPFighter.Core.Data;
using OPFighter.Core.Presentation;
using OPFighter.Core.Simulation;
using Xunit;

namespace OPFighter.Core.Tests
{
    /// <summary>Frame events drive effects and sound: one event per contact, at the contact point.</summary>
    public class EventTests
    {
        private const int Px = GameConstants.SubpixelsPerPixel;
        private static readonly CharacterData D = TestData.Placeholder();

        private static Match NewMatch(int p1X = -25, int p2X = 25)
        {
            var m = new Match(new MatchSettings(), D, D);
            m.State.P1.PosX = p1X * Px;
            m.State.P2.PosX = p2X * Px;
            return m;
        }

        /// <summary>Runs the scripts and collects every event, as the game does each step.</summary>
        private static List<FrameEvent> Run(Match m, string p1, string p2 = "5")
        {
            var all = new List<FrameEvent>();
            var frame = new List<FrameEvent>();
            var before = m.State.Clone();
            var a = new List<byte>(InputScript.Frames(p1, m.State.P1.FacingRight));
            var b = new List<byte>(InputScript.Frames(p2, m.State.P2.FacingRight));
            int n = a.Count > b.Count ? a.Count : b.Count;
            for (int i = 0; i < n; i++)
            {
                before.CopyFrom(m.State);
                m.Step(a[i < a.Count ? i : a.Count - 1], b[i < b.Count ? i : b.Count - 1]);
                FrameEvents.Diff(before, m.State, D, D, frame);
                all.AddRange(frame);
            }
            return all;
        }

        [Fact]
        public void A_hit_gives_one_event_between_the_fighters_even_through_hitstop()
        {
            var m = NewMatch();
            var ev = Run(m, "5L 5*30");
            var hit = Assert.Single(ev, e => e.Kind == EventKind.Hit);
            Assert.Equal(1, hit.Player);
            Assert.InRange(hit.X, -25, 25);
            Assert.InRange(hit.Y, 50, 70); // the jab's height
            Assert.Equal(Weight.Light, hit.Weight);
            Assert.Equal("hit_light", hit.Cue);
        }

        [Fact]
        public void Heavy_hits_are_heavy()
        {
            var m = NewMatch();
            var ev = Run(m, "5H 5*40");
            Assert.Equal(Weight.Heavy, Assert.Single(ev, e => e.Kind == EventKind.Hit).Weight);
        }

        [Fact]
        public void A_blocked_hit_is_a_block_not_a_hit()
        {
            var m = NewMatch();
            var ev = Run(m, "5L 5*30", "4*31");
            Assert.Single(ev, e => e.Kind == EventKind.Block);
            Assert.DoesNotContain(ev, e => e.Kind == EventKind.Hit);
        }

        [Fact]
        public void A_parry_is_reported_for_the_defender()
        {
            var m = NewMatch();
            var ev = Run(m, "5L 5 5*20", "5 6 5*20");
            var p = Assert.Single(ev, e => e.Kind == EventKind.Parry);
            Assert.Equal(2, p.Player);
            Assert.DoesNotContain(ev, e => e.Kind == EventKind.Hit);
        }

        [Fact]
        public void A_super_flash_is_reported_once()
        {
            var m = NewMatch();
            m.State.P1.Meter = 100;
            var ev = Run(m, "2 3 6 2 3 6S 5*60");
            Assert.Single(ev, e => e.Kind == EventKind.Super);
            Assert.Contains(ev, e => e.Kind == EventKind.Hit);
        }

        [Fact]
        public void Gatling_gives_an_event_per_hit()
        {
            var l = TestData.Character("luffy");
            var m = new Match(new MatchSettings(), l, l);
            m.State.P1.PosX = -25 * Px; m.State.P2.PosX = 25 * Px;
            var all = new List<FrameEvent>(); var frame = new List<FrameEvent>(); var before = m.State.Clone();
            foreach (var raw in InputScript.Frames("2 1 4L 5*80", true))
            {
                before.CopyFrom(m.State);
                m.Step(raw, FrameInputNeutral);
                FrameEvents.Diff(before, m.State, l, l, frame);
                all.AddRange(frame);
            }
            Assert.Equal(l.Moves[l.FindById("gatling")].Hits.Count, all.FindAll(e => e.Kind == EventKind.Hit).Count);
        }

        private static readonly byte FrameInputNeutral = InputScript.Raw(5, "", false);
    }
}
