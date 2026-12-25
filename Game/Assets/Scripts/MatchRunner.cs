using OPFighter.Core;
using OPFighter.Core.Data;
using OPFighter.Core.Simulation;
using UnityEngine;
using UnityEngine.InputSystem;

namespace OPFighter.Game
{
    /// <summary>
    /// Runs a versus match: reads input, steps the core at a fixed 60 FPS and draws the result.
    /// It creates itself when any scene loads, so the Boot scene needs no setup.
    /// This is the only place Unity time touches the simulation: the core never sees floats or Unity types.
    /// </summary>
    public sealed class MatchRunner : MonoBehaviour
    {
        /// <summary>Frames to wait after a KO or time out before the next round (rounds proper arrive in phase 6).</summary>
        public const int ResetDelay = 150;

        private Match _match;
        private CharacterData _p1Data, _p2Data;
        private readonly FrameClock _clock = new FrameClock();
        private readonly PlayerInput _p1Input = new PlayerInput(0);
        private readonly PlayerInput _p2Input = new PlayerInput(1);
        private readonly DebugBridge _bridge = new DebugBridge();
        private readonly Stage _stage = new Stage();
        private readonly FighterView _p1View = new FighterView(new Color(0.85f, 0.2f, 0.2f));
        private readonly FighterView _p2View = new FighterView(new Color(0.2f, 0.45f, 0.9f));
        private bool _showBoxes = true;
        private int _endFrames;
        private string _error;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (FindAnyObjectByType<MatchRunner>() != null) return;
            var go = new GameObject("MatchRunner"); // DebugBridge's SendMessage target, so keep this name
            go.AddComponent<MatchRunner>();
            DontDestroyOnLoad(go);
        }

        private void Awake()
        {
            Application.targetFrameRate = 60;
            try
            {
                _p1Data = CharacterLoader.Load("placeholder");
                _p2Data = CharacterLoader.Load("placeholder");
                _match = new Match(new MatchSettings(), _p1Data, _p2Data);
            }
            catch (System.Exception e)
            {
                _error = e.Message;
                Debug.LogException(e);
            }
        }

        private void Update()
        {
            if (_match == null) return;

            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.f1Key.wasPressedThisFrame) _showBoxes = !_showBoxes;
                if (kb.f5Key.wasPressedThisFrame) ResetMatch();
            }

            long micros = (long)(Time.unscaledDeltaTime * 1_000_000.0);
            int steps = _clock.Advance(micros);
            if (steps == 0) return;

            // Hardware is read once per Update; every step this Update sees the same buttons.
            byte p1 = _p1Input.Read(), p2 = _p2Input.Read();
            for (int i = 0; i < steps; i++) StepOnce(p1, p2);
        }

        private void StepOnce(byte p1Hardware, byte p2Hardware)
        {
            var st = _match.State;
            int o1 = _bridge.Override(0, st.P1.FacingRight), o2 = _bridge.Override(1, st.P2.FacingRight);
            byte p1 = o1 >= 0 ? (byte)o1 : p1Hardware;
            byte p2 = o2 >= 0 ? (byte)o2 : p2Hardware;
            _match.Step(p1, p2);

            if (st.Phase == MatchPhase.KO || st.Phase == MatchPhase.TimeOut)
            {
                if (++_endFrames >= ResetDelay) ResetMatch();
            }
            _bridge.Publish(_match.State);
        }

        private void ResetMatch()
        {
            _match.Reset(new MatchSettings());
            _clock.Reset();
            _endFrames = 0;
        }

        private void OnGUI()
        {
            if (Event.current.type != EventType.Repaint) return;
            _stage.Begin();
            if (_match == null)
            {
                _stage.Text(0, 0, Stage.W, Stage.H, "Failed to load: " + _error, 8, TextAnchor.MiddleCenter, Color.red);
                return;
            }

            var st = _match.State;
            _stage.Follow(GameConstants.SubpixelsToPixels(st.P1.PosX), GameConstants.SubpixelsToPixels(st.P2.PosX));
            DrawBackground();
            _p1View.Draw(_stage, st.P1, _p1Data, _showBoxes);
            _p2View.Draw(_stage, st.P2, _p2Data, _showBoxes);
            int resetIn = st.Phase == MatchPhase.KO || st.Phase == MatchPhase.TimeOut ? ResetDelay - _endFrames : 0;
            Hud.Draw(_stage, st, _p1Data, _p2Data, _showBoxes, resetIn);
        }

        private void DrawBackground()
        {
            _stage.ScreenFill(0, 0, Stage.W, Stage.H, new Color(0.45f, 0.65f, 0.85f)); // sky
            int half = GameConstants.StageHalfWidthPx;
            _stage.Fill(-half, -Stage.FloorFromBottom, half * 2, Stage.FloorFromBottom, new Color(0.55f, 0.5f, 0.42f)); // plaza floor
            for (int x = -half; x < half; x += 48) _stage.Fill(x, -Stage.FloorFromBottom, 1, Stage.FloorFromBottom, new Color(0f, 0f, 0f, 0.2f));
            _stage.Fill(-half - 8, 0, 8, Stage.H, new Color(0.3f, 0.3f, 0.35f)); // walls
            _stage.Fill(half, 0, 8, Stage.H, new Color(0.3f, 0.3f, 0.35f));
        }

        // ---------- Called from the browser through SendMessage ----------

        public void DebugInput(string command) => _bridge.SetOverride(command);

        public void DebugReset()
        {
            _bridge.ClearOverrides();
            if (_match != null) ResetMatch();
        }

        public void DebugHitboxes(int on) => _showBoxes = on != 0;
    }
}
