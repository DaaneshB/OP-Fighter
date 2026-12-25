using System;
using System.Collections.Generic;

namespace OPFighter.Core.Data
{
    /// <summary>
    /// Read-only movement numbers for one character, loaded from its character.json.
    /// Speeds are in subpixels per frame, sizes in pixels, times in frames.
    /// </summary>
    public sealed class CharacterData
    {
        public string Id;
        public string Name;
        public int Health;

        public int WalkForward;
        public int WalkBack;

        public DashData DashForward;
        public DashData DashBack;

        /// <summary>Frames on the ground before leaving the floor.</summary>
        public int JumpStartup;
        public int JumpVelocity;
        public int Gravity;
        public int JumpForwardSpeed;
        public int JumpBackSpeed;
        /// <summary>Frames of landing recovery after a jump.</summary>
        public int JumpLanding;

        public int PushWidth;
        public int PushHeight;
        public int CrouchPushHeight;
        /// <summary>In the air the pushbox is raised off the feet by this much, so jumps can cross over.</summary>
        public int AirPushBottom;
        public int AirPushHeight;

        /// <summary>Hurtboxes outside of attacks.</summary>
        public Box HurtStand;
        public Box HurtCrouch;
        public Box HurtAir;

        /// <summary>Frames spent on the floor after a knockdown before getting up.</summary>
        public int KnockdownFrames;
        /// <summary>Most hits a fighter can take while falling in a juggle before further hits pass through.</summary>
        public int JuggleLimit;

        public readonly List<MoveData> Moves = new List<MoveData>();

        /// <summary>Index into <see cref="Moves"/> for an input key such as "5L", or -1.</summary>
        public int FindMove(string input)
        {
            for (int i = 0; i < Moves.Count; i++) if (Moves[i].Input == input) return i;
            return -1;
        }

        public int FindById(string id)
        {
            for (int i = 0; i < Moves.Count; i++) if (Moves[i].Id == id) return i;
            return -1;
        }

        /// <summary>
        /// The special a command asks for: by motion in classic controls or by slot in simplified ones, preferring a
        /// version made for the pressed button. With ex, returns the special's EX version if it has one (else the
        /// special itself). -1 if the character has no such special.
        /// </summary>
        public int FindSpecial(Input.Command cmd, bool ex)
        {
            int any = -1;
            for (int i = 0; i < Moves.Count; i++)
            {
                var m = Moves[i];
                if (m.Type != MoveType.Special || m.ExOf != null) continue;
                bool match = cmd.IsSimplified ? m.Slot == cmd.Slot : m.Motion == cmd.Motion;
                if (!match) continue;
                if (m.Strength == cmd.Strength) { any = i; break; }
                if (m.Strength == Input.Strength.None && any < 0) any = i;
            }
            if (any < 0 || !ex) return any;
            // The EX version of this exact move, else the EX of any strength of the same special
            // (Luffy has one EX Pistol for Pistol L, M and H).
            for (int i = 0; i < Moves.Count; i++) if (Moves[i].ExOf == Moves[any].Id) return i;
            for (int i = 0; i < Moves.Count; i++)
            {
                if (Moves[i].ExOf == null) continue;
                int b = FindById(Moves[i].ExOf);
                if (b >= 0 && SameSpecial(Moves[b], Moves[any])) return i;
            }
            return any;
        }

        private static bool SameSpecial(MoveData a, MoveData b) => a.Motion == b.Motion && a.Slot == b.Slot;

        public int FindSuper()
        {
            for (int i = 0; i < Moves.Count; i++) if (Moves[i].Type == MoveType.Super) return i;
            return -1;
        }

        public static CharacterData FromJson(string json) => FromJson(Json.Parse(json));

        /// <summary>Loads a character and its move files.</summary>
        public static CharacterData FromJson(string characterJson, IEnumerable<string> moveJsons)
        {
            var d = FromJson(characterJson);
            foreach (var m in moveJsons) d.Moves.Add(MoveData.FromJson(Json.Parse(m)));
            d.ValidateMoves();
            return d;
        }

        public void ValidateMoves()
        {
            for (int i = 0; i < Moves.Count; i++)
                for (int k = i + 1; k < Moves.Count; k++)
                {
                    if (Moves[i].Id == Moves[k].Id) Require(false, $"two moves share the id '{Moves[i].Id}'");
                    if (Moves[i].Input == Moves[k].Input) Require(false, $"two moves share the input '{Moves[i].Input}'");
                }
            foreach (var m in Moves)
                if (m.ExOf != null)
                {
                    int b = FindById(m.ExOf);
                    Require(b >= 0 && Moves[b].Type == MoveType.Special, $"EX move '{m.Id}' names unknown special '{m.ExOf}'");
                }
        }

        public static CharacterData FromJson(JsonValue j)
        {
            var d = new CharacterData
            {
                Id = j["id"].AsString(),
                Name = j["name"].AsString(),
                Health = j["health"].AsInt(),
                WalkForward = j["walk"]["forward"].AsInt(),
                WalkBack = j["walk"]["back"].AsInt(),
                DashForward = DashData.FromJson(j["dash"]["forward"]),
                DashBack = DashData.FromJson(j["dash"]["back"]),
                JumpStartup = j["jump"]["startup"].AsInt(),
                JumpVelocity = j["jump"]["velocity"].AsInt(),
                Gravity = j["jump"]["gravity"].AsInt(),
                JumpForwardSpeed = j["jump"]["forwardSpeed"].AsInt(),
                JumpBackSpeed = j["jump"]["backSpeed"].AsInt(),
                JumpLanding = j["jump"]["landing"].AsInt(),
                PushWidth = j["pushbox"]["width"].AsInt(),
                PushHeight = j["pushbox"]["height"].AsInt(),
                CrouchPushHeight = j["pushbox"]["crouchHeight"].AsInt(),
                AirPushBottom = j["pushbox"]["airBottom"].AsInt(),
                AirPushHeight = j["pushbox"]["airHeight"].AsInt(),
                HurtStand = Box.FromJson(j["hurtboxes"]["stand"]),
                HurtCrouch = Box.FromJson(j["hurtboxes"]["crouch"]),
                HurtAir = Box.FromJson(j["hurtboxes"]["air"]),
                KnockdownFrames = j.IntOr("knockdownFrames", 40),
                JuggleLimit = j.IntOr("juggleLimit", 3),
            };
            d.Validate();
            return d;
        }

        public void Validate()
        {
            Require(Health > 0, "health must be above 0");
            Require(WalkForward >= 0 && WalkBack >= 0, "walk speeds can't be negative");
            Require(JumpStartup >= 1, "jump startup must be at least 1 frame");
            Require(JumpVelocity > 0 && Gravity > 0, "jump velocity and gravity must be above 0");
            Require(JumpLanding >= 0, "jump landing can't be negative");
            Require(PushWidth > 0 && PushHeight > 0 && CrouchPushHeight > 0 && AirPushHeight > 0, "pushbox sizes must be above 0");
            Require(CrouchPushHeight <= PushHeight, "crouch pushbox can't be taller than standing");
            DashForward.Validate("dash.forward");
            DashBack.Validate("dash.back");
        }

        private void Require(bool ok, string message)
        {
            if (!ok) throw new FormatException($"Character '{Id}': {message}");
        }
    }

    public struct DashData
    {
        /// <summary>Total frames of the dash, including recovery.</summary>
        public int Frames;
        /// <summary>Frames that move, from the start.</summary>
        public int MoveFrames;
        /// <summary>Speed while moving, subpixels per frame.</summary>
        public int Speed;

        public static DashData FromJson(JsonValue j) => new DashData
        {
            Frames = j["frames"].AsInt(),
            MoveFrames = j["moveFrames"].AsInt(),
            Speed = j["speed"].AsInt(),
        };

        public void Validate(string name)
        {
            if (Frames < 1 || MoveFrames < 0 || MoveFrames > Frames || Speed < 0)
                throw new FormatException($"{name}: needs frames >= 1, 0 <= moveFrames <= frames, speed >= 0");
        }
    }
}
