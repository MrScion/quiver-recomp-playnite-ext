using System.IO;
using System.Linq;
using QuiverLibrary.Core.Executables;
using QuiverLibrary.Core.Tests.TestSupport;
using Xunit;

namespace QuiverLibrary.Core.Tests
{
    public class PlayChoicesTests
    {
        private const string Settings = "{\r\n  \"CheatsEnabled\": false,\r\n  \"Iso\": \"E:\\\\roms\\\\reo.iso\",\r\n  \"SelectedGame\": \"file1\",\r\n  \"Nested\": { \"x\": 1 }\r\n}";

        [Fact]
        public void WithValue_ReplacesOnlyThatValue()
        {
            Assert.Equal(Settings.Replace("\"file1\"", "\"file2\""), JsonSettingsFile.WithValue(Settings, "SelectedGame", "file2"));
            Assert.Same(Settings, JsonSettingsFile.WithValue(Settings, "SelectedGame", "file1"));
        }

        [Fact]
        public void WithValue_AddsAMissingKeyFirst_AndRefusesObjects()
        {
            var added = JsonSettingsFile.WithValue("{\r\n  \"A\": 1\r\n}", "SelectedGame", "file2");
            Assert.Equal("{\r\n  \"SelectedGame\": \"file2\",\r\n  \"A\": 1\r\n}", added);
            Assert.Equal("{\"SelectedGame\":\"file2\"}", JsonSettingsFile.WithValue("{}", "SelectedGame", "file2"));
            Assert.Null(JsonSettingsFile.WithValue(Settings, "Nested", "x"));
            Assert.Null(JsonSettingsFile.WithValue("not json", "SelectedGame", "file2"));
        }

        [Fact]
        public void Plan_OffersEachChoiceFound_WithItsSettingsFile()
        {
            using (var temp = new TempDirectory())
            {
                var dir = temp.Combine("Reo");
                temp.WriteFile(@"Reo\Outbreak.Launcher.exe");
                var settings = temp.WriteFile(@"Reo\data\settings.json", Settings, bom: false);
                var entry = ExecutableDatabase.LoadBundled().Single(e => e.Repository == "Ninjacornix/reo");

                var plan = ExecutablePlanner.Plan(dir, entry);

                Assert.Equal(new[] { "File #1", "File #2" }, plan.PlayChoices.Select(c => c.Name));
                var second = plan.PlayChoices[1].JsonSettings.Single();
                Assert.Equal(settings, second.File);
                Assert.True(JsonSettingsFile.Set(second.File, second.Key, second.Value));
                Assert.Contains("\"SelectedGame\": \"file2\"", File.ReadAllText(settings));
                Assert.Contains("\"Iso\": \"E:\\\\roms\\\\reo.iso\"", File.ReadAllText(settings));

                // A program the player chose replaces them.
                Assert.Empty(ExecutablePlanner.Plan(dir, entry, @"Outbreak.Launcher.exe").PlayChoices);
            }
        }
    }
}
