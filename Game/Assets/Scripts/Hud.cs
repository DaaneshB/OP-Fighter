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

        public static void Draw(Stage s, MatchState st, CharacterData d1, CharacterData d2, bool showBoxes, int resetIn)
        {
            HealthBar(s, 10, st.P1.Health, d1.Health, false);
            HealthBar(s, Stage.W - 10 - BarW, st.P2.Health, d2.Health, true);

            MeterBar(s, 10, st.P1.Meter, false);
            MeterBar(s, Stage.W - 10 - MeterW, st.P2.Meter, true);

            int seconds = (st.RoundTimer + GameConstants.FramesPerSecond - 1) / GameConstants.FramesPerSecond;
            s.Text(Stage.W / 2 - 16, 2, 32, 20, seconds.ToString(), 14, TextAnchor.MiddleCenter, Color.white);

            if (st.P1.ComboHits > 1) s.Text(Stage.W - 110, 40, 100, 14, st.P1.ComboHits + " HITS", 10, TextAnchor.MiddleRight, Color.yellow);
            if (st.P2.ComboHits > 1) s.Text(10, 40, 100, 14, st.P2.ComboHits + " HITS", 10, TextAnchor.MiddleLeft, Color.yellow);

            string banner = null;
            if (st.Phase == MatchPhase.KO) banner = "K.O.";
            else if (st.Phase == MatchPhase.TimeOut) banner = "TIME";
            if (banner != null)
                s.Text(0, 80, Stage.W, 40, banner, 28, TextAnchor.MiddleCenter, new Color(1f, 0.85f, 0.2f));
            if (resetIn > 0)
                s.Text(0, 118, Stage.W, 14, "next round in " + (resetIn / GameConstants.FramesPerSecond + 1), 8, TextAnchor.MiddleCenter, Color.white);

            s.Text(4, Stage.H - 12, Stage.W - 8, 10,
                "P1 WASD + U I O / J    P2 arrows + num 4 5 6 / 0    F1 hitboxes " + (showBoxes ? "on" : "off") + "    F5 reset",
                6, TextAnchor.MiddleCenter, new Color(1f, 1f, 1f, 0.7f));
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
