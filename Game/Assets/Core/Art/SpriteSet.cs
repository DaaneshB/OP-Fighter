using System;
using System.Collections.Generic;
using OPFighter.Core.Data;

namespace OPFighter.Core.Art
{
    /// <summary>
    /// One cell of a sprite sheet. X, Y, W, H locate it in the sheet (pixels, origin top-left). AnchorX, AnchorY are
    /// the fighter's foot point inside the cell (pixels from the cell's top-left): the game draws the cell so that this
    /// point lands on the fighter's position. Cells are drawn facing right and mirrored around the anchor.
    /// </summary>
    public struct SpriteFrame
    {
        public string Name;
        public int X, Y, W, H;
        public int AnchorX, AnchorY;
    }

    /// <summary>One frame of an animation: which cell, held for how many game frames.</summary>
    public struct AnimationKey
    {
        public int Frame;
        public int Duration;
    }

    public sealed class SpriteAnimation
    {
        public string Name;
        public bool Loop;
        public readonly List<AnimationKey> Keys = new List<AnimationKey>();

        /// <summary>Total length in game frames.</summary>
        public int Length { get { int n = 0; foreach (var k in Keys) n += k.Duration; return n; } }

        /// <summary>The cell shown <paramref name="time"/> frames after the animation started (0 = first frame).</summary>
        public int CellAt(int time)
        {
            int length = Length;
            if (time < 0) time = 0;
            if (Loop) time %= length;
            else if (time >= length) return Keys[Keys.Count - 1].Frame;
            foreach (var k in Keys)
            {
                if (time < k.Duration) return k.Frame;
                time -= k.Duration;
            }
            return Keys[Keys.Count - 1].Frame;
        }
    }

    /// <summary>
    /// A character's sprites: one sheet plus named animations, loaded from sprites.json (written by tools/art).
    /// Animation names are the state names in <see cref="SpritePicker"/> (idle, walk_forward, ...) or move ids
    /// (stand_light, fireball, ...).
    /// </summary>
    public sealed class SpriteSet
    {
        public string Sheet;
        public int SheetWidth, SheetHeight;
        public readonly List<SpriteFrame> Frames = new List<SpriteFrame>();
        public readonly Dictionary<string, SpriteAnimation> Animations = new Dictionary<string, SpriteAnimation>();

        public SpriteAnimation Find(string name) => name != null && Animations.TryGetValue(name, out var a) ? a : null;

        public static SpriteSet FromJson(string text)
        {
            var j = Json.Parse(text);
            var s = new SpriteSet
            {
                Sheet = j.StringOr("sheet", "sheet"),
                SheetWidth = j["width"].AsInt(),
                SheetHeight = j["height"].AsInt(),
            };
            var index = new Dictionary<string, int>();
            var frames = j["frames"];
            for (int i = 0; i < frames.Count; i++)
            {
                var f = frames[i];
                var frame = new SpriteFrame
                {
                    Name = f["name"].AsString(),
                    X = f["x"].AsInt(), Y = f["y"].AsInt(), W = f["w"].AsInt(), H = f["h"].AsInt(),
                    AnchorX = f["ax"].AsInt(), AnchorY = f["ay"].AsInt(),
                };
                if (index.ContainsKey(frame.Name)) throw new FormatException($"Sprite frame '{frame.Name}' appears twice");
                index[frame.Name] = s.Frames.Count;
                s.Frames.Add(frame);
            }
            var anims = j["animations"];
            if (anims.Kind != JsonKind.Object) throw new FormatException("\"animations\" must be an object");
            foreach (var pair in anims.Fields)
            {
                var a = new SpriteAnimation { Name = pair.Key, Loop = pair.Value.Has("loop") && pair.Value["loop"].AsBool() };
                var keys = pair.Value["frames"];
                for (int i = 0; i < keys.Count; i++)
                {
                    string name = keys[i][0].AsString();
                    if (!index.TryGetValue(name, out int cell)) throw new FormatException($"Animation '{a.Name}' uses unknown frame '{name}'");
                    a.Keys.Add(new AnimationKey { Frame = cell, Duration = keys[i][1].AsInt() });
                }
                s.Animations[a.Name] = a;
            }
            s.Validate();
            return s;
        }

        public void Validate()
        {
            if (SheetWidth <= 0 || SheetHeight <= 0) throw new FormatException("Sprite sheet size must be positive");
            foreach (var f in Frames)
            {
                if (f.W <= 0 || f.H <= 0 || f.X < 0 || f.Y < 0 || f.X + f.W > SheetWidth || f.Y + f.H > SheetHeight)
                    throw new FormatException($"Sprite frame '{f.Name}' lies outside the {SheetWidth}x{SheetHeight} sheet");
            }
            foreach (var a in Animations.Values)
            {
                if (a.Keys.Count == 0) throw new FormatException($"Animation '{a.Name}' has no frames");
                foreach (var k in a.Keys)
                    if (k.Duration < 1) throw new FormatException($"Animation '{a.Name}' has a frame shorter than 1 game frame");
            }
        }

        /// <summary>
        /// Problems between these sprites and the character's moves: a move animation must last exactly as long as
        /// the move, or the art and the hitboxes drift apart. Returns an empty list when everything lines up.
        /// </summary>
        public List<string> CheckAgainst(CharacterData d)
        {
            var problems = new List<string>();
            foreach (var name in SpritePicker.StateAnimations)
                if (Find(name) == null && name != SpritePicker.Fallback) problems.Add($"missing animation '{name}' (shows '{SpritePicker.Fallback}')");
            if (Find(SpritePicker.Fallback) == null) problems.Add($"missing animation '{SpritePicker.Fallback}', which every other state falls back to");
            foreach (var m in d.Moves)
            {
                var a = Find(m.Id);
                if (a == null) { problems.Add($"move '{m.Id}' has no animation"); continue; }
                if (a.Loop) problems.Add($"move animation '{m.Id}' must not loop");
                if (a.Length != m.TotalFrames) problems.Add($"move animation '{m.Id}' lasts {a.Length} frames, the move lasts {m.TotalFrames}");
            }
            return problems;
        }
    }
}
