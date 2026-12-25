using System.Collections.Generic;
using OPFighter.Core.Art;
using UnityEngine;

namespace OPFighter.Game
{
    /// <summary>A character's sprite sheet texture and the sprites.json that describes it.</summary>
    public sealed class CharacterSprites
    {
        public SpriteSet Set;
        public Texture2D Sheet;
    }

    /// <summary>
    /// Loads Resources/Art/characters/&lt;id&gt;/sheet.png and sprites.json (written by tools/art/opf_art.py).
    /// A character without art returns null and is drawn as the coloured placeholder box.
    /// </summary>
    public static class SpriteLibrary
    {
        private static readonly Dictionary<string, CharacterSprites> Cache = new Dictionary<string, CharacterSprites>();

        public static CharacterSprites Get(string id)
        {
            if (id == null) return null;
            if (Cache.TryGetValue(id, out var s)) return s;
            s = null;
            var json = Resources.Load<TextAsset>("Art/characters/" + id + "/sprites");
            var sheet = Resources.Load<Texture2D>("Art/characters/" + id + "/sheet");
            if (json != null && sheet != null)
            {
                try
                {
                    sheet.filterMode = FilterMode.Point; // also set by the importer; pixels must stay sharp
                    sheet.wrapMode = TextureWrapMode.Clamp;
                    s = new CharacterSprites { Set = SpriteSet.FromJson(json.text), Sheet = sheet };
                    if (s.Set.SheetWidth != sheet.width || s.Set.SheetHeight != sheet.height)
                        Debug.LogWarning($"{id}: sprites.json says {s.Set.SheetWidth}x{s.Set.SheetHeight}, sheet.png is {sheet.width}x{sheet.height}. Check its import settings (max size, no power-of-two scaling).");
                }
                catch (System.FormatException e)
                {
                    Debug.LogError($"{id}: bad sprites.json, using the placeholder box. {e.Message}");
                    s = null;
                }
            }
            Cache[id] = s;
            return s;
        }
    }
}
