using OPFighter.Core.Input;
using OPFighter.Core.Simulation;

namespace OPFighter.Core.Flow
{
    public enum MenuScreen : byte { Title, Devices, CharacterSelect, Match, Pause, Results }
    public enum GameMode : byte { Versus, Training }
    public enum MenuButton : byte { Up, Down, Left, Right, Confirm, Back, Pause }

    /// <summary>
    /// Devices are named by small integers so this logic stays free of Unity: <see cref="KeyboardA"/>,
    /// <see cref="KeyboardB"/>, or <see cref="GamepadBase"/> + the Input System device id.
    /// </summary>
    public static class Devices
    {
        public const int None = -1;
        public const int KeyboardA = 0;
        public const int KeyboardB = 1;
        public const int GamepadBase = 1000;
        public static bool IsGamepad(int device) => device >= GamepadBase;
        public static bool IsKeyboard(int device) => device == KeyboardA || device == KeyboardB;
    }

    /// <summary>
    /// The menu flow (requirements G12 to G14): title, mode select, device step, character select, the match,
    /// pause and results. Pure state plus button presses from named devices; the Unity side draws it and
    /// starts or stops the match when <see cref="Screen"/> changes. Follows the keyboard P1 / controller P2 plan.
    /// </summary>
    public sealed class FrontEnd
    {
        public static readonly string[] Roster = { "Luffy", "Zoro", "Sanji", "Buggy", "Enel" };
        public static readonly string[] TitleItems = { "Versus", "Training" };
        public static readonly string[] ResultItems = { "Rematch", "Character select", "Title" };

        public MenuScreen Screen { get; private set; } = MenuScreen.Title;
        public GameMode Mode { get; private set; }
        public int Cursor { get; private set; }

        /// <summary>Device for each player, or Devices.None.</summary>
        public readonly int[] Slot = { Devices.None, Devices.None };
        public readonly int[] CharacterCursor = { 0, 0 };
        public readonly ControlScheme[] Scheme = { ControlScheme.Classic, ControlScheme.Classic };
        public readonly bool[] Ready = { false, false };
        /// <summary>Player (0 or 1) whose controller was unplugged during the match, or -1.</summary>
        public int Disconnected { get; private set; } = -1;
        /// <summary>Set by pause-menu items for the Unity side to act on, then cleared with <see cref="TakeRequest"/>.</summary>
        public string Request { get; private set; }

        public TrainingOptions Training = TrainingOptions.Default;

        public string TakeRequest() { var r = Request; Request = null; return r; }

        // ---------- Devices ----------

        /// <summary>Default seats: keyboard A for P1, the first controller for P2, or keyboard B with no controller.</summary>
        public void AssignDefaults(int firstGamepad)
        {
            Slot[0] = Devices.KeyboardA;
            Slot[1] = firstGamepad != Devices.None ? firstGamepad : Devices.KeyboardB;
        }

        public int PlayerOf(int device) => Slot[0] == device ? 0 : Slot[1] == device ? 1 : -1;

        public void DeviceRemoved(int device)
        {
            int p = PlayerOf(device);
            if (p < 0 || !Devices.IsGamepad(device)) return;
            if (Screen == MenuScreen.Match) { Screen = MenuScreen.Pause; Cursor = 0; }
            if (Screen == MenuScreen.Match || Screen == MenuScreen.Pause) Disconnected = p;
            else Slot[p] = Devices.KeyboardB; // before a match: fall back so the menus stay usable
        }

        public void DeviceAdded(int device)
        {
            if (Disconnected >= 0 && Slot[Disconnected] == device) Disconnected = -1;
        }

        // ---------- Pause menu ----------

        public string[] PauseItems()
            => Mode == GameMode.Training
                ? new[] { "Resume", "Dummy: " + Training.Dummy, "Infinite health: " + OnOff(Training.InfiniteHealth),
                          "Infinite meter: " + OnOff(Training.InfiniteMeter), "Reset positions", "Controls",
                          "Character select", "Title" }
                : new[] { "Resume", "Controls", "Character select", "Title" };

        private static string OnOff(bool b) => b ? "on" : "off";

        // ---------- Input ----------

        /// <summary>A menu button pressed on a device. Before devices are seated any device can drive the menus.</summary>
        public void Press(int device, MenuButton b)
        {
            switch (Screen)
            {
                case MenuScreen.Title: TitlePress(b); break;
                case MenuScreen.Devices: DevicesPress(device, b); break;
                case MenuScreen.CharacterSelect: SelectPress(device, b); break;
                case MenuScreen.Match:
                    if (b == MenuButton.Pause && PlayerOf(device) >= 0) { Screen = MenuScreen.Pause; Cursor = 0; }
                    break;
                case MenuScreen.Pause: PausePress(device, b); break;
                case MenuScreen.Results: ResultsPress(device, b); break;
            }
        }

        private void TitlePress(MenuButton b)
        {
            if (b == MenuButton.Up || b == MenuButton.Down) Cursor = 1 - Cursor;
            if (b == MenuButton.Confirm)
            {
                Mode = Cursor == 0 ? GameMode.Versus : GameMode.Training;
                Screen = MenuScreen.Devices;
            }
        }

        private void DevicesPress(int device, MenuButton b)
        {
            int p = PlayerOf(device);
            if (p < 0 && Devices.IsGamepad(device) && b == MenuButton.Confirm)
            {
                // A new controller takes P2's seat from keyboard B (or an empty seat).
                int seat = Slot[1] == Devices.KeyboardB || Slot[1] == Devices.None ? 1 : Slot[0] == Devices.None ? 0 : -1;
                if (seat >= 0) Slot[seat] = device;
                return;
            }
            if (p < 0) return;
            if (b == MenuButton.Left || b == MenuButton.Right)
            {
                int t = Slot[0]; Slot[0] = Slot[1]; Slot[1] = t; // swap sides
            }
            else if (b == MenuButton.Back) { Screen = MenuScreen.Title; Cursor = Mode == GameMode.Versus ? 0 : 1; }
            else if (b == MenuButton.Confirm && p == 0)
            {
                Screen = MenuScreen.CharacterSelect;
                Ready[0] = Ready[1] = false;
            }
        }

        private void SelectPress(int device, MenuButton b)
        {
            int p = PlayerOf(device);
            if (p < 0) return;
            // In training P1 picks both fighters: first their own, then the dummy's.
            if (Mode == GameMode.Training) p = Ready[0] ? 1 : 0;
            if (Mode == GameMode.Training && PlayerOf(device) != 0) return;

            if (Ready[p])
            {
                if (b == MenuButton.Back) Ready[p] = false;
                return;
            }
            int n = Roster.Length;
            switch (b)
            {
                case MenuButton.Left: CharacterCursor[p] = (CharacterCursor[p] + n - 1) % n; break;
                case MenuButton.Right: CharacterCursor[p] = (CharacterCursor[p] + 1) % n; break;
                case MenuButton.Up:
                case MenuButton.Down:
                    Scheme[p] = Scheme[p] == ControlScheme.Classic ? ControlScheme.Simplified : ControlScheme.Classic;
                    break;
                case MenuButton.Confirm: Ready[p] = true; break;
                case MenuButton.Back:
                    if (Mode == GameMode.Training && p == 1) Ready[0] = false;
                    else Screen = MenuScreen.Devices;
                    break;
            }
            if (Ready[0] && Ready[1]) StartMatch();
        }

        private void StartMatch()
        {
            Screen = MenuScreen.Match;
            Disconnected = -1;
            Request = "start";
        }

        private void PausePress(int device, MenuButton b)
        {
            if (PlayerOf(device) < 0) return;
            if (Disconnected >= 0)
            {
                // Waiting for the controller; the other player may hand P2 to keyboard B instead.
                if (b == MenuButton.Confirm && Devices.IsKeyboard(device))
                {
                    Slot[Disconnected] = Slot[1 - Disconnected] == Devices.KeyboardB ? Devices.KeyboardA : Devices.KeyboardB;
                    Disconnected = -1;
                }
                return;
            }
            var items = PauseItems();
            switch (b)
            {
                case MenuButton.Up: Cursor = (Cursor + items.Length - 1) % items.Length; return;
                case MenuButton.Down: Cursor = (Cursor + 1) % items.Length; return;
                case MenuButton.Pause:
                case MenuButton.Back: Screen = MenuScreen.Match; return;
                case MenuButton.Confirm: break;
                default:
                    if (Mode == GameMode.Training && Cursor == 1 && (b == MenuButton.Left || b == MenuButton.Right)) CycleDummy(b == MenuButton.Right ? 1 : -1);
                    return;
            }
            string item = items[Cursor];
            if (item == "Resume") Screen = MenuScreen.Match;
            else if (item.StartsWith("Dummy")) CycleDummy(1);
            else if (item.StartsWith("Infinite health")) { Training.InfiniteHealth = !Training.InfiniteHealth; Request = "training"; }
            else if (item.StartsWith("Infinite meter")) { Training.InfiniteMeter = !Training.InfiniteMeter; Request = "training"; }
            else if (item == "Reset positions") { Request = "reset-positions"; Screen = MenuScreen.Match; }
            else if (item == "Controls") Request = "controls";
            else if (item == "Character select") { Screen = MenuScreen.CharacterSelect; Ready[0] = Ready[1] = false; Request = "stop"; }
            else if (item == "Title") { Screen = MenuScreen.Title; Cursor = 0; Request = "stop"; }
        }

        private void CycleDummy(int dir)
        {
            const int count = 5; // DummyMode values
            Training.Dummy = (DummyMode)(((int)Training.Dummy + count + dir) % count);
            Request = "training";
        }

        /// <summary>Browser tests: jump straight into a match with the current seats and selections.</summary>
        public void DebugStart(GameMode mode)
        {
            Mode = mode;
            if (Slot[0] == Devices.None) AssignDefaults(Devices.None);
            Ready[0] = Ready[1] = true;
            StartMatch();
        }

        /// <summary>Called by the Unity side when the match reports MatchOver.</summary>
        public void MatchOver()
        {
            if (Screen != MenuScreen.Match) return;
            Screen = MenuScreen.Results;
            Cursor = 0;
        }

        private void ResultsPress(int device, MenuButton b)
        {
            if (PlayerOf(device) < 0) return;
            int n = ResultItems.Length;
            if (b == MenuButton.Up) Cursor = (Cursor + n - 1) % n;
            else if (b == MenuButton.Down) Cursor = (Cursor + 1) % n;
            else if (b == MenuButton.Confirm)
            {
                if (Cursor == 0) StartMatch();
                else if (Cursor == 1) { Screen = MenuScreen.CharacterSelect; Ready[0] = Ready[1] = false; }
                else { Screen = MenuScreen.Title; Cursor = 0; }
            }
        }

        /// <summary>Match settings for the chosen mode and options.</summary>
        public MatchSettings Settings(int introFrames) => new MatchSettings
        {
            CharacterP1 = CharacterCursor[0],
            CharacterP2 = CharacterCursor[1],
            SchemeP1 = Scheme[0],
            SchemeP2 = Scheme[1],
            RoundIntroFrames = Mode == GameMode.Training ? 0 : introFrames,
            Training = Mode == GameMode.Training ? Training : default,
        };
    }
}
