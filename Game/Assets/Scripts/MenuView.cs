using OPFighter.Core.Flow;
using OPFighter.Core.Input;
using UnityEngine;

namespace OPFighter.Game
{
    /// <summary>Draws the front-end screens (title, device step, character select, pause, results) on the stage.</summary>
    public static class MenuView
    {
        private static readonly Color Dim = new Color(0f, 0f, 0f, 0.7f);
        private static readonly Color Gold = new Color(1f, 0.85f, 0.2f);
        private static readonly Color Soft = new Color(1f, 1f, 1f, 0.75f);

        public static string DeviceName(int device)
        {
            if (device == Devices.KeyboardA) return "Keyboard (WASD)";
            if (device == Devices.KeyboardB) return "Keyboard (arrows)";
            if (device == Devices.None) return "-";
            return "Controller " + (device - Devices.GamepadBase);
        }

        public static void Title(Stage s, FrontEnd f)
        {
            s.ScreenFill(0, 0, Stage.W, Stage.H, new Color(0.08f, 0.12f, 0.25f));
            s.Text(0, 40, Stage.W, 30, "OP FIGHTER", 26, TextAnchor.MiddleCenter, Gold);
            s.Text(0, 70, Stage.W, 12, "a One Piece fan fighting game", 7, TextAnchor.MiddleCenter, Soft);
            List(s, FrontEnd.TitleItems, f.Cursor, 110);
            s.Text(0, Stage.H - 18, Stage.W, 10, "Enter or U to choose  -  controller: Cross", 6, TextAnchor.MiddleCenter, Soft);
        }

        public static void DevicesScreen(Stage s, FrontEnd f)
        {
            s.ScreenFill(0, 0, Stage.W, Stage.H, new Color(0.08f, 0.12f, 0.25f));
            s.Text(0, 20, Stage.W, 16, f.Mode == GameMode.Training ? "TRAINING - CONTROLS" : "VERSUS - CONTROLS", 12, TextAnchor.MiddleCenter, Gold);
            for (int p = 0; p < 2; p++)
            {
                int x = p == 0 ? 40 : Stage.W / 2 + 10;
                s.ScreenFill(x, 60, Stage.W / 2 - 50, 60, new Color(1f, 1f, 1f, 0.08f));
                s.Text(x, 64, Stage.W / 2 - 50, 14, p == 0 ? "P1" : (f.Mode == GameMode.Training ? "P2 (dummy)" : "P2"), 10, TextAnchor.MiddleCenter, Color.white);
                s.Text(x, 88, Stage.W / 2 - 50, 14, DeviceName(f.Slot[p]), 9, TextAnchor.MiddleCenter, Soft);
            }
            s.Text(0, 140, Stage.W, 10, "Press Cross on a controller to take P2  -  left or right swaps sides", 6, TextAnchor.MiddleCenter, Soft);
            s.Text(0, 152, Stage.W, 10, "Browsers only see a controller after you press one of its buttons", 6, TextAnchor.MiddleCenter, Soft);
            s.Text(0, 172, Stage.W, 12, "P1: confirm to continue  -  back to return", 7, TextAnchor.MiddleCenter, Gold);
        }

        public static void CharacterSelect(Stage s, FrontEnd f, System.Func<int, bool> available)
        {
            s.ScreenFill(0, 0, Stage.W, Stage.H, new Color(0.08f, 0.12f, 0.25f));
            s.Text(0, 12, Stage.W, 16, "CHARACTER SELECT", 12, TextAnchor.MiddleCenter, Gold);
            int n = FrontEnd.Roster.Length, w = 60, x0 = (Stage.W - n * w) / 2;
            for (int i = 0; i < n; i++)
            {
                int x = x0 + i * w;
                s.ScreenFill(x + 2, 50, w - 4, 60, new Color(1f, 1f, 1f, 0.08f));
                s.Text(x, 70, w, 12, FrontEnd.Roster[i], 8, TextAnchor.MiddleCenter, Color.white);
                if (!available(i)) s.Text(x, 84, w, 10, "placeholder", 5, TextAnchor.MiddleCenter, Soft);
                if (f.CharacterCursor[0] == i) s.Outline(x + 2, 50, w - 4, 60, new Color(1f, 0.3f, 0.3f), 2);
                if (f.CharacterCursor[1] == i) s.Outline(x + 5, 53, w - 10, 54, new Color(0.3f, 0.6f, 1f), 2);
            }
            for (int p = 0; p < 2; p++)
            {
                int x = p == 0 ? 20 : Stage.W / 2 + 10;
                string who = p == 0 ? "P1" : (f.Mode == GameMode.Training ? "Dummy" : "P2");
                string ready = f.Ready[p] ? "READY" : "choosing";
                s.Text(x, 124, Stage.W / 2 - 30, 12, who + ": " + FrontEnd.Roster[f.CharacterCursor[p]] + " - " + ready, 8,
                       TextAnchor.MiddleCenter, p == 0 ? new Color(1f, 0.5f, 0.5f) : new Color(0.5f, 0.75f, 1f));
                s.Text(x, 138, Stage.W / 2 - 30, 10, "Controls: " + (f.Scheme[p] == ControlScheme.Classic ? "classic" : "simplified (-20% special damage)"),
                       6, TextAnchor.MiddleCenter, Soft);
            }
            s.Text(0, 170, Stage.W, 10, "left/right: character   up/down: classic or simplified   confirm: ready   back: undo", 6, TextAnchor.MiddleCenter, Soft);
        }

        public static void Pause(Stage s, FrontEnd f, string[] controlsLines)
        {
            s.ScreenFill(0, 0, Stage.W, Stage.H, Dim);
            if (f.Disconnected >= 0)
            {
                s.Text(0, 70, Stage.W, 20, "P" + (f.Disconnected + 1) + " CONTROLLER DISCONNECTED", 12, TextAnchor.MiddleCenter, Gold);
                s.Text(0, 96, Stage.W, 12, "Reconnect it to carry on, or press Enter to play on the keyboard", 7, TextAnchor.MiddleCenter, Soft);
                return;
            }
            if (controlsLines != null)
            {
                s.Text(0, 10, Stage.W, 14, "CONTROLS", 11, TextAnchor.MiddleCenter, Gold);
                for (int i = 0; i < controlsLines.Length; i++)
                    s.Text(0, 30 + i * 12, Stage.W, 12, controlsLines[i], 7, TextAnchor.MiddleCenter,
                           controlsLines[i].StartsWith(">") ? Gold : Color.white);
                return;
            }
            s.Text(0, 16, Stage.W, 16, "PAUSED", 12, TextAnchor.MiddleCenter, Gold);
            List(s, f.PauseItems(), f.Cursor, 44);
        }

        public static void Results(Stage s, FrontEnd f, int winner)
        {
            s.ScreenFill(0, 0, Stage.W, Stage.H, Dim);
            string title = winner == 3 ? "DRAW GAME" : "P" + winner + " WINS";
            s.Text(0, 40, Stage.W, 30, title, 22, TextAnchor.MiddleCenter, Gold);
            List(s, FrontEnd.ResultItems, f.Cursor, 100);
        }

        private static void List(Stage s, string[] items, int cursor, int y)
        {
            for (int i = 0; i < items.Length; i++)
            {
                bool on = i == cursor;
                s.Text(0, y + i * 14, Stage.W, 14, (on ? "> " : "") + items[i] + (on ? " <" : ""), 9, TextAnchor.MiddleCenter, on ? Gold : Color.white);
            }
        }
    }
}
