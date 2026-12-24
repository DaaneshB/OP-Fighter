using OPFighter.Core;
using OPFighter.Core.Data;
using OPFighter.Core.Simulation;
using UnityEngine;

namespace OPFighter.Game
{
    /// <summary>Health bars, super meter, timer, combo counters, parry and super-flash cues, banners.</summary>
    public static class Hud
    {
        private const int BarW = 150, BarH = 8, BarY = 8;

        public static void Draw(Stage s, MatchState st, CharacterData d1, CharacterData d2, bool showBoxes)
        {
            HealthBar(s, 10, st.P1.Health, d1.Health, false);
            HealthBar(s, Stage.W - 10 - BarW, st.P2.Health, d2.Health, true);

            MeterBar(s, 10, st.P1.Meter, false);
            MeterBar(s, Stage.W - 10 - MeterW, st.P2.Meter, true);

            int seconds = (st.RoundTimer + GameConstants.FramesPerSecond - 1) / GameConstants.FramesPerSecond;
            s.Text(Stage.W / 2 - 16, 2, 32, 20, seconds.ToString(), 14, TextAnchor.MiddleCenter, Color.white);

            if (st.P1.ComboHits > 1) s.Text(Stage.W - 110, 40, 100, 14, st.P1.ComboHits + " HITS", 10, TextAnchor.MiddleRight, Color.yellow);
            if (st.P2.ComboHits > 1) s.Text(10, 40, 100, 14, st.P2.ComboHits + " HITS", 10, TextAnchor.MiddleLeft, Color.yellow);

            // Round win markers under each health bar.
            if (!st.Training.Enabled)
                for (int i = 0; i < GameConstants.RoundsToWin; i++)
                {
                    s.ScreenFill(10 + i * 8, BarY + BarH + 3, 6, 4, i < st.WinsP1 ? new Color(1f, 0.8f, 0.1f) : new Color(0f, 0f, 0f, 0.5f));
                    s.ScreenFill(Stage.W - 16 - i * 8, BarY + BarH + 3, 6, 4, i < st.WinsP2 ? new Color(1f, 0.8f, 0.1f) : new Color(0f, 0f, 0f, 0.5f));
                }

            string banner = null;
            if (st.Phase == MatchPhase.Intro) banner = st.PhaseFrame < 45 ? "ROUND " + st.Round : "FIGHT!";
            else if (st.Phase == MatchPhase.KO) banner = "K.O.";
            else if (st.Phase == MatchPhase.TimeOut) banner = "TIME";
            if (banner != null)
                s.Text(0, 80, Stage.W, 40, banner, 28, TextAnchor.MiddleCenter, new Color(1f, 0.85f, 0.2f));

            if (st.Training.Enabled) TrainingPanel(s, st, d1);

            s.Text(4, Stage.H - 12, Stage.W - 8, 10,
                "Esc / Start: pause    F1 hitboxes " + (showBoxes ? "on" : "off") + (st.Training.Enabled ? "    F5 reset position" : ""),
                6, TextAnchor.MiddleCenter, new Color(1f, 1f, 1f, 0.7f));
        }

        private static void TrainingPanel(Stage s, MatchState st, CharacterData d1)
        {
            var fd = st.FrameData;
            s.ScreenFill(4, 52, 112, 46, new Color(0f, 0f, 0f, 0.5f));
            string move = fd.MoveIndex >= 0 ? d1.Moves[fd.MoveIndex].Name : "-";
            string adv = fd.HasAdvantage ? (fd.Advantage > 0 ? "+" : "") + fd.Advantage + (fd.Blocked ? " on block" : " on hit") : "-";
            s.Text(8, 54, 108, 10, "Move: " + move, 6, TextAnchor.MiddleLeft, Color.white);
            s.Text(8, 64, 108, 10, "Startup: " + (fd.MoveIndex >= 0 ? fd.Startup.ToString() : "-"), 6, TextAnchor.MiddleLeft, Color.white);
            s.Text(8, 74, 108, 10, "Advantage: " + adv, 6, TextAnchor.MiddleLeft, Color.white);
            s.Text(8, 84, 108, 10, "Damage: " + fd.Damage + "   Dummy: " + st.Training.Dummy, 6, TextAnchor.MiddleLeft, Color.white);
        }

        private const int MeterW = 90, MeterH = 5;

        private static void MeterBar(Stage s, int x, int meter, bool anchorRight)
        {
            int y = Stage.H - 24;
            s.ScreenFill(x - 1, y - 1, MeterW + 2, MeterH + 2, Color.black);
            s.ScreenFill(x, y, MeterW, MeterH, new Color(0.1f, 0.1f, 0.25f));
            int w = MeterW * Mathf.Clamp(meter, 0, Meter.Max) / Meter.Max;
            int left = anchorRight ? x + MeterW - w : x;
            bool full = meter >= Meter.SuperCost, ex = meter >= Meter.ExCost;
            s.ScreenFill(left, y, w, MeterH, full ? new Color(1f, 0.4f, 1f) : ex ? new Color(0.3f, 0.8f, 1f) : new Color(0.2f, 0.4f, 0.9f));
            s.ScreenFill(x + MeterW / 2, y, 1, MeterH, new Color(1f, 1f, 1f, 0.6f)); // EX threshold
        }

        private static void HealthBar(Stage s, int x, int health, int max, bool anchorRight)
        {
            s.ScreenFill(x - 1, BarY - 1, BarW + 2, BarH + 2, Color.black);
            s.ScreenFill(x, BarY, BarW, BarH, new Color(0.5f, 0.05f, 0.05f));
            int w = max > 0 ? BarW * Mathf.Max(health, 0) / max : 0;
            // Bars are anchored at the outer screen edge, so damage eats in from the centre.
            int left = anchorRight ? x + BarW - w : x;
            s.ScreenFill(left, BarY, w, BarH, new Color(1f, 0.8f, 0.1f));
        }
    }
}
