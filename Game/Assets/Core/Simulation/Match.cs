using OPFighter.Core.Data;
using OPFighter.Core.Input;

namespace OPFighter.Core.Simulation
{
    public struct MatchSettings
    {
        public int CharacterP1;
        public int CharacterP2;
        public ControlScheme SchemeP1;
        public ControlScheme SchemeP2;
    }

    /// <summary>
    /// Runs a match one frame at a time. <see cref="Step"/> is the only way the game moves forward,
    /// and it always runs the same 10 steps in the same order, so the same inputs always give
    /// the same match. Steps marked "later phase" are empty until the phase that builds them.
    /// </summary>
    public sealed class Match
    {
        /// <summary>Fighters start this far from the centre, in pixels.</summary>
        public const int StartDistancePx = 70;

        public MatchState State { get; }
        public CharacterData DataP1 { get; }
        public CharacterData DataP2 { get; }

        public Match(MatchSettings settings, CharacterData p1, CharacterData p2)
        {
            DataP1 = p1;
            DataP2 = p2;
            State = new MatchState();
            Reset(settings);
        }

        public void Reset(MatchSettings s)
        {
            State.CopyFrom(new MatchState());
            State.Phase = MatchPhase.Fight;
            State.Round = 1;
            State.RoundTimer = GameConstants.SecondsToFrames(GameConstants.RoundSeconds);
            State.SchemeP1 = s.SchemeP1;
            State.SchemeP2 = s.SchemeP2;

            State.P1 = new FighterState
            {
                CharacterId = s.CharacterP1,
                Health = DataP1.Health,
                PosX = -GameConstants.PixelsToSubpixels(StartDistancePx),
                FacingRight = true,
            };
            State.P2 = new FighterState
            {
                CharacterId = s.CharacterP2,
                Health = DataP2.Health,
                PosX = GameConstants.PixelsToSubpixels(StartDistancePx),
                FacingRight = false,
            };
        }

        private static int Max(int a, int b) => a > b ? a : b;

        private static void BufferDuringFreeze(ref FighterState f, InputBuffer input, ControlScheme scheme)
        {
            var c = CommandReader.Read(input, f.FacingRight, scheme);
            if (c.Kind == CommandKind.Special || c.Kind == CommandKind.Super) f.BufferedCommand = c;
        }

        /// <summary>This frame's command, or one buffered during the last freeze if nothing stronger was pressed now.</summary>
        private static Command ReadCommand(ref FighterState f, InputBuffer input, ControlScheme scheme)
        {
            var c = CommandReader.Read(input, f.FacingRight, scheme);
            if ((c.Kind == CommandKind.None || c.Kind == CommandKind.Normal) && f.BufferedCommand.Kind != CommandKind.None)
                c = f.BufferedCommand;
            f.BufferedCommand = Command.None;
            return c;
        }

        private static void AdvanceState(ref FighterState f, CharacterData d, bool justEntered)
        {
            if (Combat.Handles(f.StateId)) Combat.Advance(ref f, d, justEntered);
            else Movement.Advance(ref f, d, justEntered);
        }

        /// <summary>Advances the match by exactly one frame.</summary>
        public void Step(byte inputP1, byte inputP2)
        {
            var st = State;

            // 1. Read inputs. Always buffered, even during freezes, so motions entered in hitstop still come out.
            st.InputP1.Push(inputP1);
            st.InputP2.Push(inputP2);

            // 2. Global freeze: nothing moves and the round timer stops.
            //    Specials and supers entered during the freeze are kept for the first frame after it.
            if (st.FreezeFrames > 0)
            {
                BufferDuringFreeze(ref st.P1, st.InputP1, st.SchemeP1);
                BufferDuringFreeze(ref st.P2, st.InputP2, st.SchemeP2);
                st.FreezeFrames--;
                if (st.FreezeFrames == 0) st.FlashOwner = 0;
                st.Frame++;
                return;
            }

            // 3. Choose states: parry taps, then attacks (supers, specials, cancels, throws, normals), then movement.
            st.P1.LastCommand = ReadCommand(ref st.P1, st.InputP1, st.SchemeP1);
            st.P2.LastCommand = ReadCommand(ref st.P2, st.InputP2, st.SchemeP2);
            Combat.UpdateParry(ref st.P1, st.InputP1);
            Combat.UpdateParry(ref st.P2, st.InputP2);
            bool new1 = Combat.ChooseAttack(ref st.P1, st.InputP1, st.P1.LastCommand, DataP1, out int flash1)
                        || Movement.Choose(ref st.P1, st.InputP1, DataP1);
            bool new2 = Combat.ChooseAttack(ref st.P2, st.InputP2, st.P2.LastCommand, DataP2, out int flash2)
                        || Movement.Choose(ref st.P2, st.InputP2, DataP2);
            if (flash1 > 0 || flash2 > 0)
            {
                st.FreezeFrames = Max(st.FreezeFrames, Max(flash1, flash2));
                st.FlashOwner = flash1 >= flash2 ? 1 : 2;
            }

            // 4. Advance states: timelines and this frame's velocity.
            AdvanceState(ref st.P1, DataP1, new1);
            AdvanceState(ref st.P2, DataP2, new2);

            // 5. Character scripts (later phase). Moves spawn their projectiles here.
            Projectiles.Spawn(st, 0, st.P1, DataP1);
            Projectiles.Spawn(st, 1, st.P2, DataP2);

            // 6. Move fighters, then pushboxes, walls, maximum spread and facing.
            Movement.Move(ref st.P1, DataP1);
            Movement.Move(ref st.P2, DataP2);
            Pushing.Resolve(ref st.P1, ref st.P2, DataP1, DataP2);

            // 7. Move entities; opposing projectiles cancel out.
            Projectiles.Advance(st);
            Projectiles.Clash(st, DataP1, DataP2);

            // 8. Detect hits for both fighters before applying any, so trades are fair.
            var hit1 = Combat.Detect(st.P1, DataP1, st.P2, DataP2); // P1 hits P2
            var hit2 = Combat.Detect(st.P2, DataP2, st.P1, DataP1); // P2 hits P1
            int shot1 = Projectiles.Detect(st, 0, st.P2, DataP2, DataP1, DataP2); // P1's projectile hits P2
            int shot2 = Projectiles.Detect(st, 1, st.P1, DataP1, DataP1, DataP2);

            // A fighter who is struck loses their own throw. Two throws at once cancel out.
            bool p1Struck = (hit2.Valid && !hit2.IsThrow) || shot2 >= 0;
            bool p2Struck = (hit1.Valid && !hit1.IsThrow) || shot1 >= 0;
            if (hit1.Valid && hit2.Valid && hit1.IsThrow && hit2.IsThrow) { hit1.Valid = false; hit2.Valid = false; }
            if (hit1.Valid && hit1.IsThrow && p1Struck) hit1.Valid = false;
            if (hit2.Valid && hit2.IsThrow && p2Struck) hit2.Valid = false;

            // 9. Apply hits. Hitstop is the longest of this frame's hits.
            int dir1 = st.InputP1.Numpad(0, st.P1.FacingRight);
            int dir2 = st.InputP2.Numpad(0, st.P2.FacingRight);
            int freeze = 0;
            if (hit1.Valid) freeze = Max(freeze, Combat.Apply(hit1, ref st.P1, DataP1, ref st.P2, DataP2, dir1, dir2));
            if (hit2.Valid) freeze = Max(freeze, Combat.Apply(hit2, ref st.P2, DataP2, ref st.P1, DataP1, dir2, dir1));
            // A melee hit already applied this frame wins over a projectile hit on the same fighter.
            if (shot1 >= 0 && !hit1.Valid) freeze = Max(freeze, Projectiles.Apply(st, shot1, ref st.P1, DataP1, ref st.P2, DataP2, dir2));
            if (shot2 >= 0 && !hit2.Valid) freeze = Max(freeze, Projectiles.Apply(st, shot2, ref st.P2, DataP2, ref st.P1, DataP1, dir1));
            if (freeze > st.FreezeFrames) st.FreezeFrames = freeze;

            // End of frame: finished moves and expired stun free the fighter for next frame.
            Combat.Finish(ref st.P1, DataP1);
            Combat.Finish(ref st.P2, DataP2);

            // 10. Round logic.
            if (st.Phase == MatchPhase.Fight && (st.P1.Health <= 0 || st.P2.Health <= 0))
            {
                st.Phase = MatchPhase.KO;
            }
            else if (st.Phase == MatchPhase.Fight)
            {
                st.RoundTimer--;
                if (st.RoundTimer <= 0)
                {
                    st.RoundTimer = 0;
                    st.Phase = MatchPhase.TimeOut;
                }
            }
            st.Frame++;
        }
    }
}
