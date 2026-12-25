using System.IO;
using System.Runtime.CompilerServices;
using OPFighter.Core.Data;

namespace OPFighter.Core.Tests
{
    /// <summary>Loads the real data files from Game/Assets/Resources/Data, so tests check what the game ships.</summary>
    public static class TestData
    {
        public static string DataDir([CallerFilePath] string here = "")
            => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here), "..", "..", "Game", "Assets", "Resources", "Data"));

        public static string CharacterJson(string id)
            => File.ReadAllText(Path.Combine(DataDir(), "characters", id, "character.json"));

        public static string[] MoveJsons(string id)
        {
            string dir = Path.Combine(DataDir(), "characters", id, "moves");
            if (!Directory.Exists(dir)) return new string[0];
            var files = Directory.GetFiles(dir, "*.json");
            System.Array.Sort(files, System.StringComparer.Ordinal);
            var result = new string[files.Length];
            for (int i = 0; i < files.Length; i++) result[i] = File.ReadAllText(files[i]);
            return result;
        }

        public static CharacterData Character(string id) => CharacterData.FromJson(CharacterJson(id), MoveJsons(id));

        public static CharacterData Placeholder() => Character("placeholder");
    }
}
