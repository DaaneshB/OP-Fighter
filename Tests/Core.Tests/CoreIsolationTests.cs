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
            // Look at code only: drop // comments so prose like "double tap" doesn't count.
            var pattern = new System.Text.RegularExpressions.Regex(@"\b(float|double|decimal)\b|Math\.Sqrt|Mathf");
            var offenders = CoreFiles()
                .Where(f => File.ReadAllLines(f)
                    .Select(line => { int c = line.IndexOf("//"); return c >= 0 ? line.Substring(0, c) : line; })
                    .Any(code => pattern.IsMatch(code)))
                .ToArray();
            Assert.Empty(offenders);
        }
    }
}
