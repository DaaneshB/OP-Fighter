using System.Collections.Generic;
using OPFighter.Core.Art;
using UnityEngine;

namespace OPFighter.Game
{
    /// <summary>
    /// Draws a stage's parallax layers from Resources/Art/stages/&lt;id&gt;/ (stage.json plus one PNG per layer).
    /// Layer animation follows the match frame, so a replay shows the same water on the same frame.
    /// Without stage art it draws the plain sky, floor and walls used since phase 4.
    /// </summary>
    public sealed class StageView
    {
        private StageArt _art;
        private readonly List<Texture2D> _textures = new List<Texture2D>();
        private bool _loaded;

        public void Load(string id)
        {
            _loaded = true;
            _art = null;
            _textures.Clear();
            var json = Resources.Load<TextAsset>("Art/stages/" + id + "/stage");
            if (json == null) return;
            try
            {
                var art = StageArt.FromJson(json.text);
                foreach (var l in art.Layers)
                {
                    var t = Resources.Load<Texture2D>("Art/stages/" + id + "/" + l.Image);
                    if (t == null) { Debug.LogError($"Stage {id}: missing layer image {l.Image}"); return; }
                    t.filterMode = FilterMode.Point;
                    t.wrapMode = TextureWrapMode.Clamp;
                    _textures.Add(t);
                }
                _art = art;
            }
            catch (System.FormatException e)
            {
                Debug.LogError($"Stage {id}: bad stage.json, using the plain stage. {e.Message}");
            }
        }

        public void DrawBack(Stage stage, int gameFrame)
        {
            if (!_loaded) Load("marineford");
            if (_art == null) { DrawPlain(stage); return; }
            Draw(stage, gameFrame, false);
        }

        public void DrawFront(Stage stage, int gameFrame)
        {
            if (_art != null) Draw(stage, gameFrame, true);
        }

        private void Draw(Stage stage, int gameFrame, bool foreground)
        {
            for (int i = 0; i < _art.Layers.Count; i++)
            {
                var l = _art.Layers[i];
                if (l.Foreground != foreground) continue;
                // Far layers barely shake; the floor and foreground shake with the fighters.
                int sx = stage.ShakeX * l.Parallax / 100, sy = stage.ShakeY * l.Parallax / 100;
                int left = l.ScreenLeft(stage.CameraX, Stage.W) + sx;
                stage.Blit(_textures[i], l.FrameAt(gameFrame) * l.Width, 0, l.Width, l.Height, left, l.Top + sy, false, Color.white);
            }
        }

        private static void DrawPlain(Stage stage)
        {
            stage.ScreenFill(0, 0, Stage.W, Stage.H, new Color(0.45f, 0.65f, 0.85f)); // sky
            int half = OPFighter.Core.GameConstants.StageHalfWidthPx;
            stage.Fill(-half, -Stage.FloorFromBottom, half * 2, Stage.FloorFromBottom, new Color(0.55f, 0.5f, 0.42f)); // floor
            for (int x = -half; x < half; x += 48) stage.Fill(x, -Stage.FloorFromBottom, 1, Stage.FloorFromBottom, new Color(0f, 0f, 0f, 0.2f));
            stage.Fill(-half - 8, 0, 8, Stage.H, new Color(0.3f, 0.3f, 0.35f)); // walls
            stage.Fill(half, 0, 8, Stage.H, new Color(0.3f, 0.3f, 0.35f));
        }
    }
}
