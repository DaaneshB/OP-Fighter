using OPFighter.Core;
using OPFighter.Core.Art;
using OPFighter.Core.Data;
using OPFighter.Core.Simulation;
using UnityEngine;

namespace OPFighter.Game
{
    /// <summary>
    /// Draws one fighter: its sprite from <see cref="SpriteLibrary"/> (cell picked by <see cref="SpritePicker"/> from the
    /// simulation state), or a coloured pushbox rectangle for a character without art. With the hitbox display on,
    /// hurtboxes (blue), active hitboxes (red), the pushbox outline and the foot anchor are drawn on top.
    /// All coordinates are game pixels; <see cref="Stage"/> maps them to the screen.
    /// </summary>
    public sealed class FighterView
    {
        private static readonly Color HurtColor = new Color(0.2f, 0.5f, 1f, 0.35f);
        private static readonly Color HitColor = new Color(1f, 0.15f, 0.15f, 0.5f);
        private static readonly Color PushColor = new Color(1f, 1f, 1f, 0.6f);

        private readonly Color _body;
        private readonly Box[] _boxes = new Box[16];

        /// <summary>Multiplied into the sprite, so a mirror match can tell the two fighters apart.</summary>
        private readonly Color _spriteTint;

        public FighterView(Color body, Color spriteTint) { _body = body; _spriteTint = spriteTint; }

        public void Draw(Stage stage, in FighterState f, CharacterData d, bool showBoxes)
        {
            int x = GameConstants.SubpixelsToPixels(f.PosX);
            int y = GameConstants.SubpixelsToPixels(f.PosY);

            var sprites = SpriteLibrary.Get(d.Id);
            if (sprites != null) DrawSprite(stage, f, d, sprites, x, y);
            else DrawPlaceholder(stage, f, d, x);
            if (!showBoxes) return;

            int n = Combat.Hurtboxes(f, d, _boxes);
            for (int i = 0; i < n; i++) DrawBox(stage, _boxes[i], f, HurtColor);

            n = Combat.ActiveHitboxes(f, d, _boxes);
            for (int i = 0; i < n; i++) DrawBox(stage, _boxes[i], f, HitColor);

            Pushing.Vertical(f, d, out int pushBottom, out int pushTop);
            stage.Outline(x - d.PushWidth / 2, GameConstants.SubpixelsToPixels(pushBottom), d.PushWidth,
                GameConstants.SubpixelsToPixels(pushTop - pushBottom), PushColor);
            stage.Fill(x - 1, y, 2, 2, Color.yellow); // foot anchor
        }

        private void DrawSprite(Stage stage, in FighterState f, CharacterData d, CharacterSprites sprites, int x, int y)
        {
            int cell = SpritePicker.Cell(f, d, sprites.Set);
            if (cell < 0) { DrawPlaceholder(stage, f, d, x); return; }
            Color tint = _spriteTint;
            if (f.StateId == StateIds.Blockstun) tint *= new Color(0.8f, 0.8f, 0.85f, 1f);
            stage.Sprite(sprites.Sheet, sprites.Set.Frames[cell], x, y, f.FacingRight, tint);
        }

        /// <summary>No art: the pushbox, squashed while crouching, tinted while stunned, with a facing marker.</summary>
        private void DrawPlaceholder(Stage stage, in FighterState f, CharacterData d, int x)
        {
            Pushing.Vertical(f, d, out int bottomSp, out int topSp);
            int bodyLeft = x - d.PushWidth / 2, bodyBottom = GameConstants.SubpixelsToPixels(bottomSp);
            int bodyW = d.PushWidth, bodyH = GameConstants.SubpixelsToPixels(topSp - bottomSp);
            Color c = _body;
            if (f.StateId == StateIds.Hitstun || f.StateId == StateIds.AirHit) c = Color.Lerp(_body, Color.white, 0.5f);
            if (f.StateId == StateIds.Blockstun) c = Color.Lerp(_body, Color.gray, 0.5f);
            if (f.StateId == StateIds.Knockdown || f.StateId == StateIds.Thrown) c = Color.Lerp(_body, Color.black, 0.5f);
            stage.Fill(bodyLeft, bodyBottom, bodyW, bodyH, c);

            // Facing marker: a small block at head height on the front side.
            int front = f.FacingRight ? x + 6 : x - 10;
            stage.Fill(front, bodyBottom + bodyH - 14, 4, 4, Color.white);
        }

        private static void DrawBox(Stage stage, Box b, in FighterState f, Color color)
        {
            b.World(f.PosX, f.PosY, f.FacingRight, out int l, out int r, out int bottom, out int top);
            int px = GameConstants.SubpixelsToPixels(l), py = GameConstants.SubpixelsToPixels(bottom);
            int w = GameConstants.SubpixelsToPixels(r - l), h = GameConstants.SubpixelsToPixels(top - bottom);
            stage.Fill(px, py, w, h, color);
            stage.Outline(px, py, w, h, new Color(color.r, color.g, color.b, 1f));
        }
    }
}
