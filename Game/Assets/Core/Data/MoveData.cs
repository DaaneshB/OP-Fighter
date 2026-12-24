using System;
using System.Collections.Generic;
using OPFighter.Core.Input;

namespace OPFighter.Core.Data
{
    public enum MoveType : byte { Normal, Throw, Special, Super }

    /// <summary>How the defender must block: mid (standing or crouching), low (crouching only), overhead (standing only).</summary>
    public enum Guard : byte { Mid, Low, Overhead, Unblockable }

    /// <summary>What a move can be cancelled into once it has made contact (hit, block or parry).</summary>
    public enum CancelInto : byte { None, Special, Super }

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
        /// "jL"/"jM"/"jH" in the air, "throw" for L+M on the ground. Specials and supers use "special:&lt;id&gt;" and
        /// "super:&lt;id&gt;" and are found by <see cref="Motion"/> and <see cref="Slot"/> instead.
        /// </summary>
        public string Input;
        public int TotalFrames;
        public bool Air;
        public List<HitData> Hits = new List<HitData>();
        public List<FrameBox> Hurtboxes = new List<FrameBox>();
        public ThrowData Throw;

        // ----- Specials and supers (phase 5) -----

        /// <summary>Classic input for a special or super.</summary>
        public Motion Motion;
        /// <summary>Simplified input: S plus this direction.</summary>
        public SimplifiedSlot Slot;
        /// <summary>Button this version answers to (L, M or H), or None for any. Lets L/M/H versions differ.</summary>
        public Strength Strength;
        /// <summary>For an EX version: the id of the special it replaces when done with two buttons.</summary>
        public string ExOf;
        public CancelInto Cancel;
        /// <summary>Frames of super flash (everything freezes) when this move starts. Supers only.</summary>
        public int SuperFlash;
        /// <summary>Frames with no hurtbox and no throw box (1-based, inclusive). 0-0 means none.</summary>
        public int InvulnStart, InvulnEnd;
        /// <summary>Forward movement during the move, subpixels per frame, for frame ranges.</summary>
        public List<MoveStep> Steps = new List<MoveStep>();
        public ProjectileData Projectile;

        /// <summary>Frames before the first active frame (or the projectile's spawn).</summary>
        public int Startup => Hits.Count > 0 ? Hits[0].ActiveStart
            : Throw != null ? Throw.ActiveStart
            : Projectile != null ? Projectile.SpawnFrame : 0;

        public bool IsInvulnerable(int frame) => InvulnEnd > 0 && frame >= InvulnStart && frame <= InvulnEnd;

        public static MoveData FromJson(JsonValue j)
        {
            var m = new MoveData
            {
                Id = j["id"].AsString(),
                Name = j.StringOr("name", j["id"].AsString()),
                Type = ParseType(j.StringOr("type", "normal")),
                TotalFrames = j["totalFrames"].AsInt(),
            };
            bool special = m.Type == MoveType.Special || m.Type == MoveType.Super;
            m.Input = j.StringOr("input", special ? (m.Type == MoveType.Super ? "super:" : "special:") + m.Id : null);
            if (m.Input == null) throw new FormatException($"Move '{m.Id}': normals and throws need an \"input\"");
            m.Air = m.Input.StartsWith("j", StringComparison.Ordinal);
            m.Motion = ParseMotion(j.StringOr("motion", m.Type == MoveType.Super ? "doubleqcf" : "none"));
            m.Slot = ParseSlot(j.StringOr("slot", "none"));
            m.Strength = ParseStrength(j.StringOr("strength", "any"));
            m.ExOf = j.StringOr("exOf", null);
            m.Cancel = ParseCancel(j.StringOr("cancel", m.Type == MoveType.Special ? "super" : "none"));
            m.SuperFlash = j.IntOr("superFlash", m.Type == MoveType.Super ? 40 : 0);
            var inv = j.Get("invulnerable");
            if (inv != null) { m.InvulnStart = inv[0].AsInt(); m.InvulnEnd = inv[1].AsInt(); }
            var steps = j.Get("moveX");
            if (steps != null) for (int i = 0; i < steps.Count; i++) m.Steps.Add(MoveStep.FromJson(steps[i]));
            var proj = j.Get("projectile");
            if (proj != null) m.Projectile = ProjectileData.FromJson(proj);
            var hits = j.Get("hits");
            if (hits != null) for (int i = 0; i < hits.Count; i++) m.Hits.Add(HitData.FromJson(hits[i]));
            var hurts = j.Get("hurtboxes");
            if (hurts != null) for (int i = 0; i < hurts.Count; i++) m.Hurtboxes.Add(FrameBox.FromJson(hurts[i]));
            var thr = j.Get("throw");
            if (thr != null) m.Throw = ThrowData.FromJson(thr);
            m.Validate();
            return m;
        }

        /// <summary>Forward speed for a frame of this move (0 when no step covers it).</summary>
        public int StepSpeed(int frame)
        {
            foreach (var st in Steps) if (frame >= st.Start && frame <= st.End) return st.Speed;
            return 0;
        }

        private static Motion ParseMotion(string s)
        {
            switch (s)
            {
                case "none": return Motion.None;
                case "qcf": return Motion.Qcf;
                case "qcb": return Motion.Qcb;
                case "dp": return Motion.Dp;
                case "charge": return Motion.Charge;
                case "doubleqcf": return Motion.DoubleQcf;
                default: throw new FormatException($"Unknown motion '{s}'");
            }
        }

        private static SimplifiedSlot ParseSlot(string s)
        {
            switch (s)
            {
                case "none": return SimplifiedSlot.None;
                case "neutral": return SimplifiedSlot.Neutral;
                case "forward": return SimplifiedSlot.Forward;
                case "back": return SimplifiedSlot.Back;
                case "down": return SimplifiedSlot.Down;
                default: throw new FormatException($"Unknown slot '{s}'");
            }
        }

        private static Strength ParseStrength(string s)
        {
            switch (s)
            {
                case "any": return Strength.None;
                case "L": return Strength.Light;
                case "M": return Strength.Medium;
                case "H": return Strength.Heavy;
                default: throw new FormatException($"Unknown strength '{s}'");
            }
        }

        private static CancelInto ParseCancel(string s)
        {
            switch (s)
            {
                case "none": return CancelInto.None;
                case "special": return CancelInto.Special;
                case "super": return CancelInto.Super;
                default: throw new FormatException($"Unknown cancel '{s}'");
            }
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
            if (Type == MoveType.Special && Motion == Motion.None && ExOf == null) Fail("a special needs a \"motion\"");
            if (Type == MoveType.Special && Slot == SimplifiedSlot.None && ExOf == null) Fail("a special needs a simplified \"slot\"");
            if (ExOf != null && Type != MoveType.Special) Fail("only specials can have an EX version");
            if (InvulnEnd > 0 && (InvulnStart < 1 || InvulnEnd < InvulnStart || InvulnEnd > TotalFrames)) Fail("invulnerable frames must be inside the move");
            foreach (var st in Steps)
                if (st.Start < 1 || st.End < st.Start || st.End > TotalFrames) Fail("moveX frames must be inside the move");
            if (Projectile != null)
            {
                if (Projectile.SpawnFrame < 1 || Projectile.SpawnFrame > TotalFrames) Fail("projectile spawnFrame must be inside the move");
                if (Projectile.Box.IsEmpty || Projectile.Life < 1 || Projectile.HitCount < 1) Fail("projectile needs a box, life and at least 1 hit");
            }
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
        /// <summary>Upward speed given to a grounded defender on hit, launching them for a juggle. 0 = no launch.</summary>
        public int Launch;

        /// <summary>Reads a hit; projectiles have no "active" frames, so those default to 0.</summary>
        public static HitData FromJson(JsonValue j) => new HitData
        {
            ActiveStart = j.Get("active") != null ? j["active"][0].AsInt() : 0,
            ActiveEnd = j.Get("active") != null ? j["active"][1].AsInt() : 0,
            Launch = j.IntOr("launch", 0),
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

    /// <summary>Forward movement (subpixels per frame) from frame Start to End.</summary>
    public struct MoveStep
    {
        public int Start, End, Speed;

        public static MoveStep FromJson(JsonValue j) => new MoveStep
        {
            Start = j["frames"][0].AsInt(),
            End = j["frames"][1].AsInt(),
            Speed = j["speed"].AsInt(),
        };
    }

    /// <summary>A projectile a move spawns: where, how fast, how long it lives and what its hits do.</summary>
    public sealed class ProjectileData
    {
        public int SpawnFrame;
        /// <summary>Spawn offset from the fighter's feet in pixels, facing right.</summary>
        public int X, Y;
        /// <summary>Subpixels per frame, forward.</summary>
        public int Speed;
        public int Life;
        /// <summary>Hitbox around the projectile's position, in pixels, facing right.</summary>
        public Box Box;
        /// <summary>How many times it can hit before it's gone, and frames between hits.</summary>
        public int HitCount;
        public int HitInterval;
        public HitData Hit;

        public static ProjectileData FromJson(JsonValue j) => new ProjectileData
        {
            SpawnFrame = j["spawnFrame"].AsInt(),
            X = j.IntOr("x", 0),
            Y = j.IntOr("y", 0),
            Speed = j["speed"].AsInt(),
            Life = j["life"].AsInt(),
            Box = Box.FromJson(j["box"]),
            HitCount = j.IntOr("hits", 1),
            HitInterval = j.IntOr("hitInterval", 8),
            Hit = HitData.FromJson(j["hit"]),
        };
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
