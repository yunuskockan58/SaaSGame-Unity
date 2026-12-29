using System.IO;
using System.Text.RegularExpressions;
using Xunit;

namespace SaaSGame.Tests
{
    public class TestLocale
    {
        [Fact]
        public void LocaleEnAndDisplayTextSourcesExistAndCoverKeys()
        {
            string repoRoot = Path.GetFullPath(Path.Combine(System.AppContext.BaseDirectory, "../../../.."));
            string uiDir = Path.Combine(repoRoot, "UnityProject", "Assets", "Scripts", "UI");
            string displayPath = Path.Combine(uiDir, "DisplayText.cs");
            string localeEnPath = Path.Combine(uiDir, "LocaleEn.cs");

            Assert.True(File.Exists(displayPath), "DisplayText.cs missing at " + displayPath);
            Assert.True(File.Exists(localeEnPath), "LocaleEn.cs missing at " + localeEnPath);

            string displaySrc = File.ReadAllText(displayPath);
            string localeSrc = File.ReadAllText(localeEnPath);

            Assert.Contains("VersionLabel()", displaySrc);
            Assert.Contains("Shift saved.", localeSrc);
            int entries = Regex.Matches(localeSrc, @"\[\""[^\""]+\""\]\s*=").Count;
            Assert.True(entries >= 120, $"Expected >= 120 LocaleEn entries, got {entries}");
        }
    }
}
