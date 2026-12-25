using System;
using System.Collections.Generic;

namespace OPFighter.Core.Data
{
    public enum MoveType : byte { Normal, Throw, Special, Super }

    /// <summary>How the defender must block: mid (standing or crouching), low (crouching only), overhead (standing only).</summary>
    public enum Guard : byte { Mid, Low, Overhead, Unblockable }

    /// <summary>
    /// One move, loaded from Data/characters/&lt;id&gt;/moves/*.json. Frame numbers are 1-based,
    /// as in frame data: a move with "activeStart": 4 has 3 frames of startup and hits on its 4th frame.
    /// </summary>
    public sealed class MoveData
    {
        public string Id;
        public string Name;
        public MoveType Type;
        /// <summary>
        /// Input key for normals and throws: "5L"/"5M"/"5H" standing, "2L"/"2M"/"2H" crouching,
        /// "jL"/"jM"/"jH" in the air, "throw" for L+M on the ground.
        /// </summary>
        public string Input;
        public int TotalFrames;
        public bool Air;
        public List<HitData> Hits = new List<HitData>();
        public List<FrameBox> Hurtboxes = new List<FrameBox>();
        public ThrowData Throw;

        /// <summary>Frames before the first active frame.</summary>
        public int Startup => Hits.Count > 0 ? Hits[0].ActiveStart : (Throw != null ? Throw.ActiveStart : 0);

        public static MoveData FromJson(JsonValue j)
        {
            var m = new MoveData
            {
                Id = j["id"].AsString(),
                Name = j.StringOr("name", j["id"].AsString()),
                Type = ParseType(j.StringOr("type", "normal")),
                Input = j["input"].AsString(),
                TotalFrames = j["totalFrames"].AsInt(),
            };
            m.Air = m.Input.StartsWith("j", StringComparison.Ordinal);
            var hits = j.Get("hits");
            if (hits != null) for (int i = 0; i < hits.Count; i++) m.Hits.Add(HitData.FromJson(hits[i]));
            var hurts = j.Get("hurtboxes");
            if (hurts != null) for (int i = 0; i < hurts.Count; i++) m.Hurtboxes.Add(FrameBox.FromJson(hurts[i]));
            var thr = j.Get("throw");
            if (thr != null) m.Throw = ThrowData.FromJson(thr);
            m.Validate();
            return m;
        }

        private static MoveType ParseType(string s)
        {
            switch (s)
            {
                case "normal": return MoveType.Normal;
                case "throw": return MoveType.Throw;
                case "special": return MoveType.Special;
                case "super": return MoveType.Super;
                default: throw new FormatException($"Unknown move type '{s}'");
            }
        }

        public void Validate()
        {
            if (TotalFrames < 1) Fail("totalFrames must be at least 1");
            foreach (var h in Hits)
            {
                if (h.ActiveStart < 1 || h.ActiveEnd < h.ActiveStart || h.ActiveEnd > TotalFrames)
                    Fail($"hit frames {h.ActiveStart}-{h.ActiveEnd} must be inside 1-{TotalFrames}");
                if (h.Box.IsEmpty) Fail("hitbox must have a size");
                if (h.Damage < 0 || h.Chip < 0 || h.Hitstun < 0 || h.Blockstun < 0 || h.Hitstop < 0) Fail("hit numbers can't be negative");
            }
            foreach (var b in Hurtboxes)
                if (b.Start < 1 || b.End < b.Start || b.End > TotalFrames) Fail($"hurtbox frames {b.Start}-{b.End} must be inside 1-{TotalFrames}");
            if (Type == MoveType.Throw && Throw == null) Fail("a throw move needs a \"throw\" block");
            if (Hits.Count > 31) Fail("at most 31 hits per move");
        }

        private void Fail(string message) => throw new FormatException($"Move '{Id}': {message}");
    }

    public sealed class HitData
    {
        public int ActiveStart;
        public int ActiveEnd;
        public Box Box;
        public int Damage;
        public int Chip;
        public int Hitstun;
        public int Blockstun;
        public int Hitstop;
        /// <summary>Starting pushback speed on hit or block, subpixels per frame. It slows down each frame.</summary>
        public int Knockback;
        public Guard Guard;
        public bool Knockdown;

        public static HitData FromJson(JsonValue j) => new HitData
        {
            ActiveStart = j["active"][0].AsInt(),
            ActiveEnd = j["active"][1].AsInt(),
            Box = Box.FromJson(j["box"]),
            Damage = j["damage"].AsInt(),
            Chip = j.IntOr("chip", 0),
            Hitstun = j["hitstun"].AsInt(),
            Blockstun = j["blockstun"].AsInt(),
            Hitstop = j["hitstop"].AsInt(),
            Knockback = j.IntOr("knockback", 0),
            Guard = ParseGuard(j.StringOr("guard", "mid")),
            Knockdown = j.Get("knockdown") != null && j["knockdown"].AsBool(),
        };

        private static Guard ParseGuard(string s)
        {
            switch (s)
            {
                case "mid": return Guard.Mid;
                case "low": return Guard.Low;
                case "overhead": return Guard.Overhead;
                case "unblockable": return Guard.Unblockable;
                default: throw new FormatException($"Unknown guard '{s}'");
            }
        }
    }

    /// <summary>A hurtbox that exists from frame Start to End (1-based, inclusive).</summary>
    public struct FrameBox
    {
        public int Start, End;
        public Box Box;

        public static FrameBox FromJson(JsonValue j) => new FrameBox
        {
            Start = j["frames"][0].AsInt(),
            End = j["frames"][1].AsInt(),
            Box = Box.FromJson(j),
        };
    }

    public sealed class ThrowData
    {
        public int ActiveStart;
        public int ActiveEnd;
        /// <summary>Most distance between the two fighters' centres, in pixels.</summary>
        public int Range;
        public int Damage;
        /// <summary>Frames both fighters freeze when the throw connects.</summary>
        public int Hitstop;

        public static ThrowData FromJson(JsonValue j) => new ThrowData
        {
            ActiveStart = j["active"][0].AsInt(),
            ActiveEnd = j["active"][1].AsInt(),
            Range = j["range"].AsInt(),
            Damage = j["damage"].AsInt(),
            Hitstop = j.IntOr("hitstop", 0),
        };
    }
}
