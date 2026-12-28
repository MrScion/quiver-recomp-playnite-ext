using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using QuiverLibrary.Core.Achievements;
using QuiverLibrary.Core.Executables;
using QuiverLibrary.Core.Tests.TestSupport;
using Xunit;

namespace QuiverLibrary.Core.Tests
{
    public class AchievementUnlocksTests
    {
        private static readonly DateTime First = new DateTime(2023, 7, 9, 21, 52, 49);
        private static readonly DateTime Later = new DateTime(2026, 11, 15, 10, 0, 0);

        private static RecompAchievement Achievement(string id, DateTime? time = null, bool unlocked = true)
        {
            return new RecompAchievement { Id = id, Name = "Name, " + id, Unlocked = unlocked, UnlockTime = time };
        }

        private static string Entry(int id, DateTime local) => "[unlocked." + id + "]\nfiletime = " + local.ToUniversalTime().ToFileTimeUtc() + "\n";

        [Fact]
        public void Merge_UnlockedAnywhereStaysUnlocked_WithTheFirstTime()
        {
            var achievements = new List<RecompAchievement>
            {
                Achievement("1", unlocked: false),
                Achievement("2", Later),
                Achievement("3", First),
                Achievement("4", First.AddMilliseconds(600)),
                Achievement("5", unlocked: false),
                Achievement("6", First),
            };
            Assert.True(AchievementUnlocks.Merge(achievements, new[]
            {
                new KnownUnlock { Id = "1", Time = First },
                new KnownUnlock { Id = "2", Time = First },
                new KnownUnlock { Id = "3", Time = Later },
                new KnownUnlock { Id = "4", Time = First },
                new KnownUnlock { Id = "6" },
                new KnownUnlock { Id = "9", Name = "Not in the game's list", Time = Later },
            }));

            Assert.Equal(new DateTime?[] { First, First, First, First.AddMilliseconds(600), null, First, Later }, achievements.Select(a => a.UnlockTime));
            Assert.Equal(new[] { true, true, true, true, false, true, true }, achievements.Select(a => a.Unlocked));
            Assert.False(AchievementUnlocks.Merge(achievements, new[] { new KnownUnlock { Id = "3", Time = Later } }));
        }

        [Fact]
        public void Csv_UnlockedOnesAreReadBack()
        {
            using (var temp = new TempDirectory())
            {
                var path = temp.Combine("game.csv");
                Assert.Empty(PlayniteAchievementsCsv.ReadUnlocked(path));

                var tricky = new RecompAchievement { Id = "7", Name = "Say \"hi\", you", Description = "Line one\r\nline two", Unlocked = true, UnlockTime = First };
                PlayniteAchievementsCsv.WriteIfChanged(path, PlayniteAchievementsCsv.Build(new[] { Achievement("1", unlocked: false), tricky, Achievement("8") }));
                var unlocks = PlayniteAchievementsCsv.ReadUnlocked(path);

                Assert.Equal(new[] { "7", "8" }, unlocks.Select(u => u.Id));
                Assert.Equal(new DateTime?[] { First, null }, unlocks.Select(u => u.Time));
                Assert.Equal("Say \"hi\", you", unlocks[0].Name);

                File.WriteAllText(path, "Something else\r\n1\r\n");
                Assert.Empty(PlayniteAchievementsCsv.ReadUnlocked(path));
            }
        }

        [Fact]
        public void Restore_AFileThatWasDeleted_IsWrittenAsTheRuntimeDoes()
        {
            using (var temp = new TempDirectory())
            {
                var path = temp.Combine("achievements", "415608B2.toml");
                var backup = temp.Combine("backup", "a.toml");
                Assert.Equal(1, ReXGlueAchievements.RestoreUnlocks(path, new[] { Achievement("46", First), Achievement("47", unlocked: false) }, backup));

                Assert.Equal("# Achievement unlock state - managed by ReXGlue runtime\n\n" + Entry(46, First), File.ReadAllText(path));
                Assert.Equal(First, ReXGlueAchievements.ReadUnlocks(path)[46]);
                Assert.False(File.Exists(backup));
                Assert.False(File.Exists(path + ".tmp"));
            }
        }

        [Fact]
        public void Restore_AddsWhatIsMissingAndTheFirstTime_KeepsTheRestAndACopy()
        {
            using (var temp = new TempDirectory())
            {
                var before = "# Mine\n\n" + Entry(1, Later) + "\n" + Entry(2, First) + "\n[unlocked.3]\n";
                var path = temp.WriteFile("a.toml", before, false);
                var backup = temp.Combine("backup", "a.toml");
                var achievements = new[] { Achievement("1", First), Achievement("2", Later), Achievement("3", First), Achievement("4", Later), Achievement("name", First) };

                Assert.Equal(3, ReXGlueAchievements.RestoreUnlocks(path, achievements, backup));
                Assert.Equal("# Mine\n\n" + Entry(1, First) + "\n" + Entry(2, First) + "\n" + Entry(3, First) + "\n" + Entry(4, Later), File.ReadAllText(path));
                Assert.Equal(before, File.ReadAllText(backup));

                File.Delete(backup);
                Assert.Equal(0, ReXGlueAchievements.RestoreUnlocks(path, achievements, backup));
                Assert.False(File.Exists(backup));
            }
        }

        [Theory]
        [InlineData("unlocked = [ 1, 2 ]\n")]
        [InlineData("[unlocked.1]\nfiletime = 12\nsomething = \"new\"\n")]
        [InlineData("\0\0\0\0")]
        public void Restore_AFileItDoesNotUnderstand_IsNotTouched(string content)
        {
            using (var temp = new TempDirectory())
            {
                var path = temp.WriteFile("a.toml", content, false);
                Assert.Equal(0, ReXGlueAchievements.RestoreUnlocks(path, new[] { Achievement("5", First) }, temp.Combine("b.toml")));
                Assert.Equal(content, File.ReadAllText(path));
            }
        }

        [Fact]
        public void ReadUnlocks_WithoutATimeInTheFile_IsNotTheYear1601()
        {
            using (var temp = new TempDirectory())
            {
                Assert.Null(ReXGlueAchievements.ReadUnlocks(temp.WriteFile("a.toml", "[unlocked.1]\nfiletime = 0\n", false))[1]);
            }
        }

        [Fact]
        public void FileToRestore_OnlyWhereTheGameAlreadyKeepsItsData()
        {
            using (var temp = new TempDirectory())
            {
                var app = temp.CreateFolder("App");
                var info = new AchievementsInfo { Kind = AchievementsInfo.ReXGlue, File = @"profiles\default\achievements\415608B2.toml" };
                Assert.Null(RecompAchievements.FindFileToRestore(app, info));

                temp.CreateFolder(@"App\profiles\default");
                var path = temp.Combine("App", "profiles", "default", "achievements", "415608B2.toml");
                Assert.Equal(path, RecompAchievements.FindFileToRestore(app, info));
                Assert.Null(RecompAchievements.FindFileToRestore(app, new AchievementsInfo { Kind = AchievementsInfo.ReXGlue, File = @"profiles\*\achievements\*.toml" }));
                Assert.Null(RecompAchievements.FindFileToRestore(app, new AchievementsInfo { Kind = AchievementsInfo.Ps4Trophy, File = info.File }));
            }
        }

        [Fact]
        public void ARecompInstalledAgain_GetsBackWhatPlayniteHas()
        {
            using (var temp = new TempDirectory())
            {
                var csv = temp.Combine("game.csv");
                var toml = temp.Combine("achievements", "1.toml");
                PlayniteAchievementsCsv.WriteIfChanged(csv, PlayniteAchievementsCsv.Build(new[] { Achievement("1", First), Achievement("2", unlocked: false) }));

                // Played again before anything was restored: 1 unlocked for the second time, and 2 for the first.
                temp.WriteFile(@"achievements\1.toml", Entry(1, Later) + "\n" + Entry(2, Later), false);
                var game = ReXGlueAchievements.ReadUnlocks(toml).Select(u => Achievement(u.Key.ToString(), u.Value)).ToList();
                AchievementUnlocks.Merge(game, PlayniteAchievementsCsv.ReadUnlocked(csv));
                ReXGlueAchievements.RestoreUnlocks(toml, game, temp.Combine("b.toml"));

                var unlocks = ReXGlueAchievements.ReadUnlocks(toml);
                Assert.Equal(First, unlocks[1]);
                Assert.Equal(Later, unlocks[2]);
            }
        }

        private static void Big(byte[] b, int at, ulong value, int size)
        {
            for (var i = 0; i < size; i++)
            {
                b[at + i] = (byte)(value >> (8 * (size - 1 - i)));
            }
        }

        /// <summary>A TROPUSR.DAT with its two tables; the trophies in <paramref name="unlocked"/> have a time.</summary>
        private static byte[] UserFile(int count, Dictionary<int, DateTime> unlocked)
        {
            const int four = 0x50, six = 0x60;
            var stateAt = 0x30 + 0x40 + count * (four + 16);
            var file = new byte[stateAt + count * (six + 16)];
            Big(file, 0, 0x818F54AD, 4);
            Big(file, 8, 2, 4);
            Big(file, 0x30, 4, 4);
            Big(file, 0x34, four, 4);
            Big(file, 0x3C, (ulong)count, 4);
            Big(file, 0x40, 0x70, 8);
            Big(file, 0x50, 6, 4);
            Big(file, 0x54, six, 4);
            Big(file, 0x5C, (ulong)count, 4);
            Big(file, 0x60, (ulong)stateAt, 8);
            for (var i = 0; i < count; i++)
            {
                var at = stateAt + i * (six + 16);
                Big(file, at + 16, (ulong)i, 4);
                if (unlocked.TryGetValue(i, out var time))
                {
                    Big(file, at + 20, 1, 4);
                    Big(file, at + 40, (ulong)time.ToUniversalTime().Ticks / 10, 8);
                }
            }

            return file;
        }

        private static void WriteSet(TempDirectory temp, string id, string title, string[] names, Dictionary<int, DateTime> unlocked)
        {
            var xml = new StringBuilder("<trophyconf><title-name>" + title + "</title-name>");
            for (var i = 0; i < names.Length; i++)
            {
                xml.Append("<trophy id=\"" + i.ToString("000") + "\" hidden=\"no\" ttype=\"B\" pid=\"000\"><name>" + names[i] + "</name><detail>d</detail></trophy>\n");
            }

            temp.WriteFile(@"rpcs3\dev_hdd0\home\00000001\trophy\" + id + @"\TROPCONF.SFM", xml + "</trophyconf>", false);
            File.WriteAllBytes(temp.Combine("rpcs3", "dev_hdd0", "home", "00000001", "trophy", id, "TROPUSR.DAT"), UserFile(names.Length, unlocked));
        }

        [Fact]
        public void Rpcs3_TheGamesSetIsFoundByItsNames_AndOnlyClearNamesCount()
        {
            using (var temp = new TempDirectory())
            {
                WriteSet(temp, "NPWR00001_00", "Other", new[] { "Uno", "A", "B", "C", "D", "E", "F", "G" }, new Dictionary<int, DateTime> { [0] = Later });
                WriteSet(temp, "NPWR00002_00", "Game &amp; more", new[] { "Platinum", "Uno!", "Dos &amp; tres", "Cuatro", "Cinco", "Seis", "Same", "Same" },
                    new Dictionary<int, DateTime> { [0] = Later, [2] = First, [6] = First });
                temp.CreateFolder(@"rpcs3\dev_hdd0\home\00000001\trophy\.NPWR00003_00");

                var folder = Rpcs3Trophies.FindTrophyFolder(temp.Combine("rpcs3"));
                var sets = Rpcs3Trophies.ReadUnlockedSets(folder);
                Assert.Equal(2, sets.Count);

                var names = new Dictionary<string, List<string>>
                {
                    ["10"] = new List<string> { "One", "UNO" },
                    ["11"] = new List<string> { "Two & three", "Dos & tres" },
                    ["12"] = new List<string> { "Four", "Cuatro" },
                    ["13"] = new List<string> { "Five", "Cinco" },
                    ["14"] = new List<string> { "Six", "Seis" },
                    ["15"] = new List<string> { "Same" },
                };
                var unlocks = Rpcs3Trophies.Match(sets, names, out var found);
                Assert.Equal("Game & more", found.Title);
                Assert.Equal("11", Assert.Single(unlocks).Id);
                Assert.Equal(First, unlocks[0].Time);

                Assert.Null(Rpcs3Trophies.Match(sets, names.ToDictionary(n => n.Key, n => new List<string> { "x" + n.Key }), out found));
                Assert.Null(found);
            }
        }

        [Fact]
        public void Rpcs3_FolderFollowsItsSettings()
        {
            using (var temp = new TempDirectory())
            {
                var emulator = temp.CreateFolder("rpcs3");
                Assert.Null(Rpcs3Trophies.FindTrophyFolder(emulator));

                var trophies = temp.CreateFolder(@"saves\dev_hdd0\home\00000002\trophy");
                temp.WriteFile(@"rpcs3\config\vfs.yml", "$(EmulatorDir): \"\"\n/dev_hdd0/: " + temp.Combine("saves", "dev_hdd0").Replace('\\', '/') + "\n/dev_usb***/:\n  /dev_usb000:\n", false);
                temp.WriteFile(@"rpcs3\GuiConfigs\persistent_settings.dat", "[Users]\nactive_user=00000002\n", false);
                Assert.Equal(trophies, Rpcs3Trophies.FindTrophyFolder(emulator));

                temp.WriteFile(@"rpcs3\config\vfs.yml", "$(EmulatorDir): \"\"\n/dev_hdd0/: $(EmulatorDir)dev_hdd0/\n", false);
                trophies = temp.CreateFolder(@"rpcs3\dev_hdd0\home\00000002\trophy");
                Assert.Equal(trophies, Rpcs3Trophies.FindTrophyFolder(emulator));
            }
        }

        [Fact]
        public void Rpcs3_ADamagedFile_IsLeftOut()
        {
            using (var temp = new TempDirectory())
            {
                WriteSet(temp, "NPWR00001_00", "Game", new[] { "A" }, new Dictionary<int, DateTime> { [0] = First });
                var file = temp.Combine("rpcs3", "dev_hdd0", "home", "00000001", "trophy", "NPWR00001_00", "TROPUSR.DAT");
                File.WriteAllBytes(file, File.ReadAllBytes(file).Take(0x90).ToArray());
                Assert.Empty(Rpcs3Trophies.ReadUnlockedSets(Rpcs3Trophies.FindTrophyFolder(temp.Combine("rpcs3"))));
            }
        }
    }
}
