using System;
using System.Collections.Generic;
using OPFighter.Core.Data;

namespace OPFighter.Core.Art
{
    /// <summary>
    /// One background (or foreground) layer of a stage. The image holds <see cref="Frames"/> animation frames side by
    /// side, each <see cref="Width"/> px wide. <see cref="Parallax"/> is how far the layer moves per camera pixel:
    /// 0 stays put (sky), 1 moves with the fighters (the floor), above 1 is a foreground layer drawn over them.
    /// </summary>
    public sealed class StageLayer
    {
        public string Image;
        public int Width, Height;
        /// <summary>Parallax in hundredths, so the maths stays in integers (100 = moves with the camera).</summary>
        public int Parallax;
        /// <summary>Screen row of the layer's top edge when the camera is centred.</summary>
        public int Top;
        public int Frames = 1;
        public int FrameDuration = 8;
        /// <summary>Drawn after the fighters.</summary>
        public bool Foreground;

        /// <summary>Screen x of the layer's left edge: centred on the stage, shifted by the camera times the parallax.</summary>
        public int ScreenLeft(int cameraX, int screenWidth) => screenWidth / 2 - Width / 2 - cameraX * Parallax / 100;

        /// <summary>Animation frame shown on a given game frame. Driven by the match clock, so it replays exactly.</summary>
        public int FrameAt(int gameFrame) => Frames <= 1 ? 0 : (gameFrame / FrameDuration) % Frames;

        /// <summary>Widest camera offset this layer covers without showing its edge.</summary>
        public int CoveredCameraRange(int screenWidth)
            => Parallax == 0 ? int.MaxValue : (Width - screenWidth) / 2 * 100 / Parallax;
    }

    /// <summary>A stage's art, loaded from stage.json (written by tools/art/opf_art.py stage).</summary>
    public sealed class StageArt
    {
        public string Id, Name;
        public readonly List<StageLayer> Layers = new List<StageLayer>();

        public static StageArt FromJson(string text)
        {
            var j = Json.Parse(text);
            var s = new StageArt { Id = j["id"].AsString(), Name = j.StringOr("name", j["id"].AsString()) };
            var layers = j["layers"];
            for (int i = 0; i < layers.Count; i++)
            {
                var l = layers[i];
                s.Layers.Add(new StageLayer
                {
                    Image = l["image"].AsString(),
                    Width = l["w"].AsInt(),
                    Height = l["h"].AsInt(),
                    Parallax = l["parallax"].AsInt(),
                    Top = l.IntOr("top", 0),
                    Frames = l.IntOr("frames", 1),
                    FrameDuration = l.IntOr("frameDuration", 8),
                    Foreground = l.Has("foreground") && l["foreground"].AsBool(),
                });
            }
            foreach (var l in s.Layers)
            {
                if (l.Width <= 0 || l.Height <= 0) throw new FormatException($"Stage layer '{l.Image}' needs a size");
                if (l.Parallax < 0) throw new FormatException($"Stage layer '{l.Image}' has negative parallax");
                if (l.Frames < 1 || l.FrameDuration < 1) throw new FormatException($"Stage layer '{l.Image}' has bad animation timing");
            }
            return s;
        }

        /// <summary>Layers too narrow for the camera's full travel: their edge would show at the stage ends.</summary>
        public List<string> CheckCoverage()
        {
            int travel = GameConstants.StageHalfWidthPx - GameConstants.NativeWidth / 2;
            var problems = new List<string>();
            foreach (var l in Layers)
            {
                if (l.Width < GameConstants.NativeWidth) problems.Add($"layer '{l.Image}' is {l.Width} px wide, narrower than the screen");
                else if (l.CoveredCameraRange(GameConstants.NativeWidth) < travel)
                    problems.Add($"layer '{l.Image}' needs to be at least {GameConstants.NativeWidth + 2 * travel * l.Parallax / 100} px wide for parallax {l.Parallax}");
            }
            return problems;
        }
    }
}
