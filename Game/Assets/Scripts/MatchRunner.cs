using System.Collections.Generic;
using OPFighter.Core;
using OPFighter.Core.Data;
using OPFighter.Core.Flow;
using OPFighter.Core.Input;
using OPFighter.Core.Simulation;
using UnityEngine;
using UnityEngine.InputSystem;

namespace OPFighter.Game
{
    /// <summary>
    /// The game: runs the menu flow (<see cref="FrontEnd"/>), and during a match reads each player's device, steps
    /// the core at a fixed 60 FPS and draws the result. It creates itself when any scene loads, so the Boot scene
    /// needs no setup. This is the only place Unity time touches the simulation.
    /// </summary>
    public sealed class MatchRunner : MonoBehaviour
    {
        /// <summary>Frames of "Round N / Fight!" before each versus round.</summary>
        public const int IntroFrames = 90;
        /// <summary>Frames to show the final KO before the results screen.</summary>
        public const int ResultsDelay = 60;

        private readonly FrontEnd _front = new FrontEnd();
        private InputRouter _input;
        private Match _match;
        private CharacterData _p1Data, _p2Data;
        private readonly Dictionary<string, CharacterData> _characters = new Dictionary<string, CharacterData>();
        private readonly FrameClock _clock = new FrameClock();
        private readonly DebugBridge _bridge = new DebugBridge();
        private readonly Stage _stage = new Stage();
        private readonly FighterView _p1View = new FighterView(new Color(0.85f, 0.2f, 0.2f), Color.white);
        private readonly FighterView _p2View = new FighterView(new Color(0.2f, 0.45f, 0.9f), new Color(0.7f, 0.82f, 1f)); // until palette swaps
        private bool _showBoxes;
        private string _error;

        // Controls screen (remapping) state.
        private bool _controlsOpen, _listening;
        private int _controlsCursor, _controlsDevice;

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
            _input = new InputRouter();
            _front.AssignDefaults(InputRouter.FirstGamepad());
            InputSystem.onDeviceChange += OnDeviceChange;
        }

        private void OnDestroy() => InputSystem.onDeviceChange -= OnDeviceChange;

        private void OnDeviceChange(InputDevice device, InputDeviceChange change)
        {
            if (!(device is Gamepad pad)) return;
            int token = InputRouter.TokenOf(pad);
            if (change == InputDeviceChange.Removed || change == InputDeviceChange.Disconnected) _front.DeviceRemoved(token);
            else if (change == InputDeviceChange.Added || change == InputDeviceChange.Reconnected) _front.DeviceAdded(token);
        }

        // ---------- Characters ----------

        /// <summary>Roster slots without their own data yet use the placeholder fighter.</summary>
        private bool HasOwnData(int rosterIndex)
            => Resources.Load<TextAsset>("Data/characters/" + FrontEnd.Roster[rosterIndex].ToLowerInvariant() + "/character") != null;

        private CharacterData Character(int rosterIndex)
        {
            string id = HasOwnData(rosterIndex) ? FrontEnd.Roster[rosterIndex].ToLowerInvariant() : "placeholder";
            if (!_characters.TryGetValue(id, out var d)) _characters[id] = d = CharacterLoader.Load(id);
            return d;
        }

        private void StartMatch()
        {
            try
            {
                var settings = _front.Settings(IntroFrames);
                _p1Data = Character(settings.CharacterP1);
                _p2Data = Character(settings.CharacterP2);
                _match = new Match(settings, _p1Data, _p2Data);
                _showBoxes = _front.Mode == GameMode.Training;
                _clock.Reset();
                _error = null;
            }
            catch (System.Exception e)
            {
                _error = e.Message;
                _match = null;
                Debug.LogException(e);
            }
        }

        // ---------- Frame ----------

        private void Update()
        {
            var kb = Keyboard.current;
            if (kb != null && _match != null)
            {
                if (kb.f1Key.wasPressedThisFrame) _showBoxes = !_showBoxes;
                if (kb.f5Key.wasPressedThisFrame && _front.Mode == GameMode.Training) _match.ResetPositions(0);
            }

            if (_controlsOpen) ControlsUpdate();
            else
                foreach (int device in InputRouter.ConnectedDevices())
                    foreach (var b in _input.MenuPresses(device))
                    {
                        // During a match only pause matters; fighters read their devices below.
                        if (_front.Screen == MenuScreen.Match && b != MenuButton.Pause) continue;
                        _front.Press(device, b);
                    }

            HandleRequest(_front.TakeRequest());
            if (_front.Screen == MenuScreen.Devices && _front.Slot[0] == Devices.None) _front.AssignDefaults(InputRouter.FirstGamepad());

            if (_front.Screen != MenuScreen.Match || _match == null) { _clock.Reset(); return; }

            int steps = _clock.Advance((long)(Time.unscaledDeltaTime * 1_000_000.0));
            if (steps == 0) return;
            // Devices are read once per Update; every step this Update sees the same buttons.
            byte p1 = _input.Read(_front.Slot[0]);
            byte p2 = _front.Mode == GameMode.Training && _match.State.Training.Dummy != DummyMode.Controlled ? (byte)0 : _input.Read(_front.Slot[1]);
            for (int i = 0; i < steps; i++) StepOnce(p1, p2);
        }

        private void HandleRequest(string request)
        {
            switch (request)
            {
                case "start": StartMatch(); break;
                case "stop": _match = null; break;
                case "training": if (_match != null) _match.SetTraining(_front.Training); break;
                case "reset-positions": if (_match != null) _match.ResetPositions(0); break;
                case "controls":
                    _controlsOpen = true;
                    _listening = false;
                    _controlsCursor = 0;
                    _controlsDevice = _front.Slot[0];
                    break;
            }
        }

        private void StepOnce(byte p1Hardware, byte p2Hardware)
        {
            var st = _match.State;
            int o1 = _bridge.Override(0, st.P1.FacingRight), o2 = _bridge.Override(1, st.P2.FacingRight);
            _match.Step(o1 >= 0 ? (byte)o1 : p1Hardware, o2 >= 0 ? (byte)o2 : p2Hardware);
            if (st.Phase == MatchPhase.MatchOver && st.PhaseFrame >= ResultsDelay) _front.MatchOver();
            _bridge.Publish(st, _front.Screen.ToString());
        }

        // ---------- Controls screen ----------

        private string[] ControlsLines()
        {
            var b = _input.Bindings(InputRouter.LayoutOf(_controlsDevice));
            var lines = new List<string> { "Device: " + MenuView.DeviceName(_controlsDevice) + "  (left/right to change)" };
            for (int i = 0; i < ControlBindings.ActionCount; i++)
            {
                string value = _listening && i == _controlsCursor ? "press a key or button..." : (b[(ControlAction)i] == "" ? "(none)" : b[(ControlAction)i]);
                lines.Add((i == _controlsCursor ? "> " : "") + (ControlAction)i + ": " + value);
            }
            lines.Add((_controlsCursor == ControlBindings.ActionCount ? "> " : "") + "Reset to defaults");
            lines.Add("confirm: change   back: done");
            return lines.ToArray();
        }

        private void ControlsUpdate()
        {
            if (_listening)
            {
                string control = InputRouter.AnyPressedControl(_controlsDevice);
                if (control == null) return;
                var layout = InputRouter.LayoutOf(_controlsDevice);
                _input.Bindings(layout).Rebind((ControlAction)_controlsCursor, control);
                _input.Save(layout);
                _listening = false;
                _input.MenuPresses(_controlsDevice); // swallow the press that set the binding
                return;
            }
            foreach (var b in _input.MenuPresses(_controlsDevice))
            {
                int count = ControlBindings.ActionCount + 1;
                switch (b)
                {
                    case MenuButton.Up: _controlsCursor = (_controlsCursor + count - 1) % count; break;
                    case MenuButton.Down: _controlsCursor = (_controlsCursor + 1) % count; break;
                    case MenuButton.Left:
                    case MenuButton.Right:
                        var devices = InputRouter.ConnectedDevices();
                        int i = devices.IndexOf(_controlsDevice);
                        _controlsDevice = devices[(i + (b == MenuButton.Right ? 1 : devices.Count - 1)) % devices.Count];
                        break;
                    case MenuButton.Confirm:
                        if (_controlsCursor == ControlBindings.ActionCount)
                        {
                            var layout = InputRouter.LayoutOf(_controlsDevice);
                            _input.Bindings(layout).ResetToDefaults();
                            _input.Save(layout);
                        }
                        else _listening = true;
                        break;
                    case MenuButton.Back:
                    case MenuButton.Pause:
                        _controlsOpen = false;
                        break;
                }
            }
        }

        // ---------- Drawing ----------

        private void OnGUI()
        {
            if (Event.current.type != EventType.Repaint) return;
            _stage.Begin();
            switch (_front.Screen)
            {
                case MenuScreen.Title: MenuView.Title(_stage, _front); return;
                case MenuScreen.Devices: MenuView.DevicesScreen(_stage, _front); return;
                case MenuScreen.CharacterSelect: MenuView.CharacterSelect(_stage, _front, HasOwnData); return;
            }

            if (_match == null)
            {
                _stage.Text(0, 0, Stage.W, Stage.H, "Failed to load: " + _error, 8, TextAnchor.MiddleCenter, Color.red);
                return;
            }
            DrawMatch(_match.State);
            if (_front.Screen == MenuScreen.Pause) MenuView.Pause(_stage, _front, _controlsOpen ? ControlsLines() : null);
            if (_front.Screen == MenuScreen.Results) MenuView.Results(_stage, _front, _match.State.Winner);
        }

        private void DrawMatch(MatchState st)
        {
            _stage.Follow(GameConstants.SubpixelsToPixels(st.P1.PosX), GameConstants.SubpixelsToPixels(st.P2.PosX));
            DrawBackground();
            if (st.FlashOwner != 0) _stage.ScreenFill(0, 0, Stage.W, Stage.H, new Color(0f, 0f, 0f, 0.55f)); // super flash
            _p1View.Draw(_stage, st.P1, _p1Data, _showBoxes);
            _p2View.Draw(_stage, st.P2, _p2Data, _showBoxes);
            DrawProjectiles(st);
            Hud.Draw(_stage, st, _p1Data, _p2Data, _showBoxes);
        }

        private void DrawProjectiles(MatchState st)
        {
            foreach (var e in st.Entities)
            {
                if (!e.Active) continue;
                var p = Projectiles.Data(e, _p1Data, _p2Data);
                p.Box.World(e.PosX, e.PosY, e.FacingRight, out int l, out int r, out int b, out int t);
                int x = GameConstants.SubpixelsToPixels(l), y = GameConstants.SubpixelsToPixels(b);
                int w = GameConstants.SubpixelsToPixels(r - l), h = GameConstants.SubpixelsToPixels(t - b);
                var c = e.Owner == 0 ? new Color(1f, 0.6f, 0.3f) : new Color(0.4f, 0.8f, 1f);
                _stage.Fill(x, y, w, h, c);
                if (_showBoxes) _stage.Outline(x, y, w, h, Color.red);
            }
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

        /// <summary>Skips the menus: "versus" or "training" starts a match straight away with default seats
        /// (keyboard P1, first controller or keyboard B for P2).</summary>
        public void DebugStartMatch(string mode)
        {
            _bridge.ClearOverrides();
            _front.AssignDefaults(InputRouter.FirstGamepad());
            _front.DebugStart(mode == "training" ? GameMode.Training : GameMode.Versus);
            HandleRequest(_front.TakeRequest());
        }

        public void DebugReset()
        {
            _bridge.ClearOverrides();
            if (_match != null) StartMatch();
        }

        public void DebugHitboxes(int on) => _showBoxes = on != 0;
    }
}
