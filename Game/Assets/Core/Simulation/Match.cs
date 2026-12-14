using OPFighter.Core.Input;

namespace OPFighter.Core.Simulation
{
    public struct MatchSettings
    {
        public int CharacterP1;
        public int CharacterP2;
        public int HealthP1;
        public int HealthP2;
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

        public Match(MatchSettings settings)
        {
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
                Health = s.HealthP1,
                PosX = -GameConstants.PixelsToSubpixels(StartDistancePx),
                FacingRight = true,
            };
            State.P2 = new FighterState
            {
                CharacterId = s.CharacterP2,
                Health = s.HealthP2,
                PosX = GameConstants.PixelsToSubpixels(StartDistancePx),
                FacingRight = false,
            };
        }

        /// <summary>Advances the match by exactly one frame.</summary>
        public void Step(byte inputP1, byte inputP2)
        {
            var st = State;

            // 1. Read inputs. Always buffered, even during freezes, so motions entered in hitstop still come out.
            st.InputP1.Push(inputP1);
            st.InputP2.Push(inputP2);

            // 2. Global freeze: nothing moves and the round timer stops.
            if (st.FreezeFrames > 0)
            {
                st.FreezeFrames--;
                st.Frame++;
                return;
            }

            // 3. Choose states. Phase 1 reads commands; phase 2 turns them into state changes.
            st.P1.LastCommand = CommandReader.Read(st.InputP1, st.P1.FacingRight, st.SchemeP1);
            st.P2.LastCommand = CommandReader.Read(st.InputP2, st.P2.FacingRight, st.SchemeP2);

            // 4. Advance states (later phase: move timelines, hitboxes, spawns).
            // 5. Character scripts (later phase).
            // 6. Move fighters, pushboxes, walls, facing (phase 2).
            // 7. Move entities (phase 5).
            // 8. Detect hits (phase 3).
            // 9. Apply hits (phase 3).

            // 10. Round logic.
            if (st.Phase == MatchPhase.Fight)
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
