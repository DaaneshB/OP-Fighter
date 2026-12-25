using OPFighter.Core;
using OPFighter.Core.Art;
using UnityEngine;

namespace OPFighter.Game
{
    /// <summary>
    /// Draws the game at its native 384x216 resolution, scaled to the window with letterboxing, using IMGUI.
    /// World drawing takes game pixels with y up from the floor; the camera follows the fighters.
    /// IMGUI keeps drawing independent of the render pipeline; sprites are drawn from the sheet with point filtering.
    /// </summary>
    public sealed class Stage
    {
        public const int W = GameConstants.NativeWidth;
        public const int H = GameConstants.NativeHeight;
        /// <summary>Screen rows below the floor line.</summary>
        public const int FloorFromBottom = 24;

        private float _scale = 1f, _offX, _offY;

        /// <summary>Screen shake for this frame, in native pixels; moves the world, not the HUD.</summary>
        public int ShakeX, ShakeY;

        /// <summary>Camera centre in game pixels.</summary>
        public int CameraX { get; private set; }

        /// <summary>Call at the start of OnGUI.</summary>
        public void Begin()
        {
            float sx = Screen.width / (float)W, sy = Screen.height / (float)H;
            _scale = Mathf.Min(sx, sy);
            if (_scale >= 1f) _scale = Mathf.Floor(_scale); // whole-number scaling keeps pixels square
            _offX = (Screen.width - W * _scale) / 2f;
            _offY = (Screen.height - H * _scale) / 2f;
            // Letterbox bars, then the native frame.
            GUI.color = Color.black;
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = Color.white;
        }

        /// <summary>Centres the camera between the fighters, kept inside the stage.</summary>
        public void Follow(int p1X, int p2X)
        {
            int mid = (p1X + p2X) / 2;
            int limit = GameConstants.StageHalfWidthPx - W / 2;
            CameraX = Mathf.Clamp(mid, -limit, limit);
        }

        /// <summary>Fills a rectangle in world pixels (x right, y up from the floor).</summary>
        public void Fill(int x, int y, int w, int h, Color c)
        {
            int sx = x - CameraX + W / 2 + ShakeX;
            int sy = H - FloorFromBottom - (y + h) + ShakeY;
            ScreenFill(sx, sy, w, h, c);
        }

        public void Outline(int x, int y, int w, int h, Color c)
        {
            Fill(x, y, w, 1, c);
            Fill(x, y + h - 1, w, 1, c);
            Fill(x, y, 1, h, c);
            Fill(x + w - 1, y, 1, h, c);
        }

        /// <summary>
        /// Draws a sprite cell with its anchor on the world point (footX, footY), mirrored around the anchor when
        /// facing left, clipped to the native frame. Multiplied by <paramref name="tint"/>.
        /// </summary>
        public void Sprite(Texture2D sheet, SpriteFrame cell, int footX, int footY, bool facingRight, Color tint)
        {
            // The anchor pixel sits in the column at footX and the row just above the floor line at footY.
            int ax = footX - CameraX + W / 2 + ShakeX;
            int ay = H - FloorFromBottom - footY - 1 + ShakeY;
            int left = facingRight ? ax - cell.AnchorX : ax - (cell.W - 1 - cell.AnchorX);
            Blit(sheet, cell.X, cell.Y, cell.W, cell.H, left, ay - cell.AnchorY, !facingRight, tint);
        }

        /// <summary>
        /// Draws the sheet rectangle (srcX, srcY, w, h; pixels, origin top-left) with its top-left at native screen
        /// pixel (left, top), optionally mirrored, clipped to the native frame.
        /// </summary>
        public void Blit(Texture2D sheet, int srcX, int srcY, int w, int h, int left, int top, bool mirror, Color tint)
        {
            // Clip on screen, then trim the matching edges of the source (swapped when mirrored).
            int cl = Mathf.Max(0, -left), cr = Mathf.Max(0, left + w - W);
            int ct = Mathf.Max(0, -top), cb = Mathf.Max(0, top + h - H);
            int vw = w - cl - cr, vh = h - ct - cb;
            if (vw <= 0 || vh <= 0) return;
            int srcLeft = mirror ? cr : cl;

            float sw = sheet.width, sh = sheet.height;
            float u = (srcX + srcLeft) / sw, uw = vw / sw;
            float v = (sh - (srcY + h - cb)) / sh, vhh = vh / sh; // texture v runs bottom-up
            var uv = mirror ? new Rect(u + uw, v, -uw, vhh) : new Rect(u, v, uw, vhh);
            GUI.color = tint;
            GUI.DrawTextureWithTexCoords(ToScreen(left + cl, top + ct, vw, vh), sheet, uv, true);
            GUI.color = Color.white;
        }

        /// <summary>Fills a rectangle in native screen pixels (origin top-left), clipped to the frame.</summary>
        public void ScreenFill(int x, int y, int w, int h, Color c)
        {
            if (w <= 0 || h <= 0) return;
            int x0 = Mathf.Max(x, 0), y0 = Mathf.Max(y, 0);
            int x1 = Mathf.Min(x + w, W), y1 = Mathf.Min(y + h, H);
            if (x1 <= x0 || y1 <= y0) return;
            GUI.color = c;
            GUI.DrawTexture(ToScreen(x0, y0, x1 - x0, y1 - y0), Texture2D.whiteTexture);
            GUI.color = Color.white;
        }

        /// <summary>A rectangle outline in native screen pixels.</summary>
        public void Outline(int x, int y, int w, int h, Color c, int thickness)
        {
            ScreenFill(x, y, w, thickness, c);
            ScreenFill(x, y + h - thickness, w, thickness, c);
            ScreenFill(x, y, thickness, h, c);
            ScreenFill(x + w - thickness, y, thickness, h, c);
        }

        /// <summary>Text in native screen pixels; size is in native pixels too.</summary>
        public void Text(int x, int y, int w, int h, string text, int size, TextAnchor anchor, Color c)
        {
            var style = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.Max(1, Mathf.RoundToInt(size * _scale)),
                alignment = anchor,
                wordWrap = false,
            };
            style.normal.textColor = c;
            GUI.Label(ToScreen(x, y, w, h), text, style);
        }

        private Rect ToScreen(int x, int y, int w, int h)
            => new Rect(_offX + x * _scale, _offY + y * _scale, w * _scale, h * _scale);
    }
}
