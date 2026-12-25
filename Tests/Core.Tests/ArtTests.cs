using System;
using System.IO;
using OPFighter.Core.Art;
using OPFighter.Core.Data;
using OPFighter.Core.Simulation;
using Xunit;

namespace OPFighter.Core.Tests
{
    public class ArtTests
    {
        private static readonly CharacterData D = TestData.Placeholder();

        private static string ShippedSprites(string id)
            => File.ReadAllText(Path.Combine(TestData.DataDir(), "..", "Art", "characters", id, "sprites.json"));

        private const string Tiny = @"{ ""sheet"": ""sheet"", ""width"": 64, ""height"": 32,
            ""frames"": [ { ""name"": ""a"", ""x"": 0, ""y"": 0, ""w"": 10, ""h"": 20, ""ax"": 5, ""ay"": 19 },
                          { ""name"": ""b"", ""x"": 11, ""y"": 0, ""w"": 10, ""h"": 20, ""ax"": 5, ""ay"": 19 } ],
            ""animations"": { ""idle"": { ""loop"": true, ""frames"": [[""a"", 3], [""b"", 2]] },
                              ""stand_light"": { ""frames"": [[""a"", 4]] } } }";

        [Fact]
        public void Looping_animation_wraps_and_one_shot_holds_last_frame()
        {
            var s = SpriteSet.FromJson(Tiny);
            var idle = s.Find("idle");
            Assert.Equal(5, idle.Length);
            Assert.Equal(new[] { 0, 0, 0, 1, 1, 0, 0 }, new[] { idle.CellAt(0), idle.CellAt(1), idle.CellAt(2), idle.CellAt(3), idle.CellAt(4), idle.CellAt(5), idle.CellAt(6) });
            var once = s.Find("stand_light");
            Assert.False(once.Loop);
            Assert.Equal(0, once.CellAt(50));
        }

        [Fact]
        public void Bad_sprite_data_is_rejected()
        {
            Assert.Throws<FormatException>(() => SpriteSet.FromJson(Tiny.Replace(@"""w"": 10, ""h"": 20, ""ax"": 5, ""ay"": 19 } ]", @"""w"": 60, ""h"": 20, ""ax"": 5, ""ay"": 19 } ]")));
            Assert.Throws<FormatException>(() => SpriteSet.FromJson(Tiny.Replace(@"[""b"", 2]", @"[""zzz"", 2]")));
            Assert.Throws<FormatException>(() => SpriteSet.FromJson(Tiny.Replace(@"[""b"", 2]", @"[""b"", 0]")));
        }

        [Fact]
        public void Missing_animations_fall_back_to_relatives_then_idle()
        {
            var s = SpriteSet.FromJson(Tiny);
            var f = new FighterState { StateId = StateIds.Blockstun };
            f.SetFlag(FighterState.FlagCrouching, true);
            Assert.Equal("crouch_blockstun", SpritePicker.AnimationName(f, D));
            Assert.Same(s.Find("idle"), SpritePicker.Resolve(f, D, s));
            f.StateId = StateIds.ForMove(D.FindById("stand_light"));
            Assert.Same(s.Find("stand_light"), SpritePicker.Resolve(f, D, s));
        }

        [Fact]
        public void Ex_move_without_its_own_art_uses_the_normal_version()
        {
            var s = SpriteSet.FromJson(Tiny.Replace("stand_light", "fireball"));
            var f = new FighterState { StateId = StateIds.ForMove(D.FindById("fireball_ex")) };
            Assert.Same(s.Find("fireball"), SpritePicker.Resolve(f, D, s));
        }

        [Fact]
        public void Shipped_placeholder_sprites_cover_every_state_and_match_move_timing()
        {
            var s = SpriteSet.FromJson(ShippedSprites("placeholder"));
            Assert.Empty(s.CheckAgainst(D));
        }

        [Fact]
        public void Move_animation_is_on_its_active_pose_during_active_frames()
        {
            // The stand-in art puts a distinct pose on exactly the active frames; the picture must follow StateFrame.
            var s = SpriteSet.FromJson(ShippedSprites("placeholder"));
            var move = D.Moves[D.FindById("stand_heavy")];
            var f = new FighterState { StateId = StateIds.ForMove(D.FindById("stand_heavy")) };
            int Cell(int moveFrame) { f.StateFrame = moveFrame - 1; return SpritePicker.Cell(f, D, s); }
            int active = Cell(move.Hits[0].ActiveStart);
            for (int fr = move.Hits[0].ActiveStart; fr <= move.Hits[0].ActiveEnd; fr++) Assert.Equal(active, Cell(fr));
            Assert.NotEqual(active, Cell(move.Hits[0].ActiveStart - 1));
            Assert.NotEqual(active, Cell(move.Hits[0].ActiveEnd + 1));
        }

        [Fact]
        public void Timing_mismatch_is_reported()
        {
            var s = SpriteSet.FromJson(Tiny);
            var problems = s.CheckAgainst(D);
            Assert.Contains(problems, p => p.Contains("'stand_light' lasts 4 frames"));
            Assert.Contains(problems, p => p.Contains("move 'fireball' has no animation"));
        }
    }
}
