using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using Xunit;

namespace OPFighter.Core.Tests
{
    /// <summary>
    /// The simulation core must never depend on Unity, or it could not run in these tests,
    /// and floats would put determinism at risk.
    /// </summary>
    public class CoreIsolationTests
    {
        private static string CoreDir([CallerFilePath] string here = "")
            => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here), "..", "..", "Game", "Assets", "Core"));

        private static string[] CoreFiles() => Directory.GetFiles(CoreDir(), "*.cs", SearchOption.AllDirectories);

        [Fact]
        public void Core_folder_has_source_files()
        {
            Assert.NotEmpty(CoreFiles());
        }

        [Fact]
        public void Core_never_references_UnityEngine()
        {
            var offenders = CoreFiles().Where(f => File.ReadAllText(f).Contains("UnityEngine")).ToArray();
            Assert.Empty(offenders);
        }

        [Fact]
        public void Core_never_uses_floating_point()
        {
            var words = new[] { "float ", "double ", "decimal ", "Math.Sqrt", "Mathf" };
            var offenders = CoreFiles()
                .Where(f => words.Any(w => File.ReadAllText(f).Contains(w)))
                .ToArray();
            Assert.Empty(offenders);
        }
    }
}
