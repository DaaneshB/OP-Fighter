using System.IO;
using System.Runtime.CompilerServices;
using OPFighter.Core.Data;

namespace OPFighter.Core.Tests
{
    /// <summary>Loads the real data files from Game/Assets/Data, so tests check what the game ships.</summary>
    public static class TestData
    {
        public static string DataDir([CallerFilePath] string here = "")
            => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here), "..", "..", "Game", "Assets", "Data"));

        public static string CharacterJson(string id)
            => File.ReadAllText(Path.Combine(DataDir(), "characters", id, "character.json"));

        public static CharacterData Character(string id) => CharacterData.FromJson(CharacterJson(id));

        public static CharacterData Placeholder() => Character("placeholder");
    }
}
