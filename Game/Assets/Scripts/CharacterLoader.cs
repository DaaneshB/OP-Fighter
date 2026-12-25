using System;
using System.Collections.Generic;
using OPFighter.Core.Data;
using UnityEngine;

namespace OPFighter.Game
{
    /// <summary>Loads character data from Resources/Data/characters/&lt;id&gt;/, the same files the core tests read.</summary>
    public static class CharacterLoader
    {
        public static CharacterData Load(string id)
        {
            var character = Resources.Load<TextAsset>("Data/characters/" + id + "/character");
            if (character == null) throw new InvalidOperationException("Missing character data: " + id);

            // Sort by asset name so move indices match the core tests (which sort file names the same way).
            var moves = Resources.LoadAll<TextAsset>("Data/characters/" + id + "/moves");
            Array.Sort(moves, (a, b) => string.CompareOrdinal(a.name, b.name));
            var texts = new List<string>(moves.Length);
            foreach (var m in moves) texts.Add(m.text);
            return CharacterData.FromJson(character.text, texts);
        }
    }
}
