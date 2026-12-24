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
        /// <summary>Frames of "Round 1... Fight!" before each round, when nobody can act. 0 skips it (tests).</summary>
        public int RoundIntroFrames;
        /// <summary>Training mode options; leave default for versus.</summary>
        public TrainingOptions Training;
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
        /// <summary>Frames between a KO or time out and the next round (or the end of the match).</summary>
        public const int RoundEndFrames = 150;

        private int _introFrames;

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
            _introFrames = s.RoundIntroFrames;
            State.CopyFrom(new MatchState());
            State.SchemeP1 = s.SchemeP1;
            State.SchemeP2 = s.SchemeP2;
            State.Training = s.Training;
            State.FrameData.MoveIndex = -1;
            State.P1.CharacterId = s.CharacterP1;
            State.P2.CharacterId = s.CharacterP2;
            StartRound(1);
        }

        /// <summary>Puts both fighters back at their start marks with full health. Meter carries over between rounds.</summary>
        private void StartRound(int round)
        {
            var st = State;
            st.Round = round;
            st.Phase = _introFrames > 0 ? MatchPhase.Intro : MatchPhase.Fight;
            st.PhaseFrame = 0;
            st.RoundTimer = GameConstants.SecondsToFrames(GameConstants.RoundSeconds);
            st.FreezeFrames = 0;
            st.FlashOwner = 0;
            for (int i = 0; i < Entity.Max; i++) st.Entities[i] = default;
            st.P1 = new FighterState { CharacterId = st.P1.CharacterId, Meter = st.P1.Meter, Health = DataP1.Health,
                                       PosX = -GameConstants.PixelsToSubpixels(StartDistancePx), FacingRight = true };
            st.P2 = new FighterState { CharacterId = st.P2.CharacterId, Meter = st.P2.Meter, Health = DataP2.Health,
                                       PosX = GameConstants.PixelsToSubpixels(StartDistancePx), FacingRight = false };
        }

        /// <summary>Training: changes the options mid-match.</summary>
        public void SetTraining(TrainingOptions options) => State.Training = options;

        /// <summary>
        /// Training: puts the fighters back in the middle (side 0), or with P1 (side -1) or P2 (side 1) in the corner.
        /// </summary>
        public void ResetPositions(int side = 0)
        {
            var st = State;
            int gap = GameConstants.PixelsToSubpixels(StartDistancePx);
            int centre = side * (Pushing.WallLimit(DataP1) - gap);
            st.FreezeFrames = 0;
            st.FlashOwner = 0;
            for (int i = 0; i < Entity.Max; i++) st.Entities[i] = default;
            st.P1 = new FighterState { CharacterId = st.P1.CharacterId, Meter = st.P1.Meter, Health = DataP1.Health,
                                       PosX = centre - gap, FacingRight = true };
            st.P2 = new FighterState { CharacterId = st.P2.CharacterId, Meter = st.P2.Meter, Health = DataP2.Health,
                                       PosX = centre + gap, FacingRight = false };
            if (side < 0) { st.P1.PosX = -Pushing.WallLimit(DataP1); st.P2.PosX = st.P1.PosX + 2 * gap; }
            if (side > 0) { st.P2.PosX = Pushing.WallLimit(DataP2); st.P1.PosX = st.P2.PosX - 2 * gap; }
        }

        private static int Max(int a, int b) => a > b ? a : b;

        private static bool AnyProjectileFrom(MatchState st, int owner)
        {
            foreach (var e in st.Entities) if (e.Active && e.Owner == owner) return true;
            return false;
        }

        private void RoundLogic(MatchState st)
        {
            switch (st.Phase)
            {
                case MatchPhase.Intro:
                    if (++st.PhaseFrame >= _introFrames) { st.Phase = MatchPhase.Fight; st.PhaseFrame = 0; }
                    break;

                case MatchPhase.Fight:
                    if (st.Training.Enabled) break; // no KOs or timer in training
                    if (st.P1.Health <= 0 || st.P2.Health <= 0)
                    {
                        // Double KO gives both players the round.
                        if (st.P2.Health <= 0) st.WinsP1++;
                        if (st.P1.Health <= 0) st.WinsP2++;
                        st.Phase = MatchPhase.KO;
                        st.PhaseFrame = 0;
                    }
                    else if (--st.RoundTimer <= 0)
                    {
                        st.RoundTimer = 0;
                        // More health wins; a tie gives both players the round (requirement G11).
                        if (st.P1.Health >= st.P2.Health) st.WinsP1++;
                        if (st.P2.Health >= st.P1.Health) st.WinsP2++;
                        st.Phase = MatchPhase.TimeOut;
                        st.PhaseFrame = 0;
                    }
                    break;

                case MatchPhase.KO:
                case MatchPhase.TimeOut:
                    if (++st.PhaseFrame < RoundEndFrames) break;
                    int need = GameConstants.RoundsToWin;
                    if (st.WinsP1 >= need || st.WinsP2 >= need)
                    {
                        st.Phase = MatchPhase.MatchOver;
                        st.PhaseFrame = 0;
                        st.Winner = st.WinsP1 >= need && st.WinsP2 >= need ? 3 : st.WinsP1 >= need ? 1 : 2;
                    }
                    else StartRound(st.Round + 1);
                    break;

                case MatchPhase.MatchOver:
                    st.PhaseFrame++;
                    break;
            }
        }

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
            //    The training dummy replaces P2's input; outside the fight phase nobody can act.
            if (st.Training.Enabled && st.Training.Dummy != DummyMode.Controlled)
                inputP2 = Training.DummyInput(st.Training.Dummy, st.P2, st.P1, DataP1, AnyProjectileFrom(st, 0));
            if (st.Phase != MatchPhase.Fight) { inputP1 = 0; inputP2 = 0; }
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

            // 8. Detect hits for both fighters before applying any, so trades are fair. Only while the round is on.
            int hp1 = st.P1.Health, hp2 = st.P2.Health;
            bool live = st.Phase == MatchPhase.Fight;
            var hit1 = live ? Combat.Detect(st.P1, DataP1, st.P2, DataP2) : default; // P1 hits P2
            var hit2 = live ? Combat.Detect(st.P2, DataP2, st.P1, DataP1) : default; // P2 hits P1
            int shot1 = live ? Projectiles.Detect(st, 0, st.P2, DataP2, DataP1, DataP2) : -1; // P1's projectile hits P2
            int shot2 = live ? Projectiles.Detect(st, 1, st.P1, DataP1, DataP1, DataP2) : -1;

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

            // Training: frame data for P1's last move, then refills.
            st.ActiveFrame++;
            if (st.Training.Enabled)
            {
                Training.Track(ref st.FrameData, st.P1, st.P2, hp1, hp2, new1 && StateIds.IsMove(st.P1.StateId), DataP1, st.ActiveFrame);
                Training.Refill(ref st.P1, DataP1, st.Training);
                Training.Refill(ref st.P2, DataP2, st.Training);
                if (st.P2.Health <= 0 && st.P2.ComboHits == 0 && !Combat.Handles(st.P2.StateId)) st.P2.Health = DataP2.Health;
                if (st.P1.Health <= 0 && st.P1.ComboHits == 0 && !Combat.Handles(st.P1.StateId)) st.P1.Health = DataP1.Health;
            }

            // 10. Round logic.
            RoundLogic(st);
            st.Frame++;
        }
    }
}
