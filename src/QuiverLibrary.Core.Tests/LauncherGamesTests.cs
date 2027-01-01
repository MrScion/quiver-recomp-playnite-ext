using System.Collections.Generic;
using System.IO;
using System.Linq;
using QuiverLibrary.Core.Executables;
using QuiverLibrary.Core.Tests.TestSupport;
using Xunit;

namespace QuiverLibrary.Core.Tests
{
    /// <summary>A launcher imported as its games (executables.json <c>games</c>): OpenGOAL's Jak and Daxter trilogy.</summary>
    public class LauncherGamesTests
    {
        private const string Launcher = "OpenGOALLauncher-OpenGOALLauncher";

        private static QuiverV4LibraryData Library(TempDirectory temp, ExecutableDatabase database, string tags = "\"working\"")
        {
            temp.WriteFile(@"data\library.json", "[{\"id\":\"k17\",\"slug\":\"jak-and-daxter-opengoal-launcher\",\"overrides\":{\"tags\":[" + tags + "]}},{\"id\":\"k18\"}]", bom: false);
            temp.WriteFile(@"data\catalog.json", "{\"k17\":{\"id\":\"k17\",\"name\":\"OpenGOAL Launcher\",\"projectName\":\"OpenGOAL Launcher\"," +
                "\"libraryArt\":{\"capsule\":\"https://example.org/launcher.webp\"},\"launcher\":{\"folderName\":\"" + Launcher + "\"}," +
                "\"games\":[{\"slug\":\"jak-ii\",\"art\":\"https://example.org/jak2.webp\"},{\"slug\":\"jak-3\"}]}," +
                "\"k18\":{\"id\":\"k18\",\"name\":\"Other\",\"launcher\":{\"folderName\":\"Other-Port\"}}}", bom: false);
            temp.WriteFile(@"data\installs.json", "{\"k17\":{\"folder\":\"" + Launcher + "\",\"version\":\"v2.13.1\",\"lastPlayed\":1796902562000,\"playTime\":987}," +
                "\"k18\":{\"folder\":\"Other-Port\",\"version\":\"v1\"}}", bom: false);
            temp.WriteFile(@"data\apps\Other-Port\Other.exe");
            temp.WriteFile(@"data\apps\" + Launcher + @"\OpenGOAL-Launcher.exe");
            return new QuiverV4LibraryData(temp.Combine("data")) { GamesOf = database.FindGames };
        }

        private static void Build(TempDirectory temp, params string[] games)
        {
            temp.WriteFile(@"data\apps\" + Launcher + @"\games\active\bin\gk.exe");
            foreach (var game in games)
            {
                temp.WriteFile(@"data\apps\" + Launcher + $@"\games\active\{game}\data\out\{game}\iso\GAME.CGO");
            }
        }

        [Fact]
        public void States_AreTheGames_OnlyTheOnesSetUpInstalled()
        {
            using (var temp = new TempDirectory())
            {
                var data = Library(temp, ExecutableDatabase.Load(null));
                Build(temp, "jak1", "jak2");

                var states = data.GetStates();

                Assert.Equal(new[] { Launcher + "|jak1", Launcher + "|jak2", Launcher + "|jak3", "Other-Port" }, states.Select(s => s.App.FolderName));
                Assert.Equal(new[] { true, true, false, true }, states.Select(s => s.IsInstalled));
                Assert.Equal(new[] { true, true, false, true }, states.Select(s => s.InstalledInQuiver));
                Assert.Equal(new[] { "Jak and Daxter: The Precursor Legacy", "Jak II", "Jak 3" }, states.Take(3).Select(s => s.App.Name));

                var jak2 = states[1];
                Assert.Equal(temp.Combine("data", "apps", Launcher), jak2.InstallDirectory);
                Assert.Equal("https://example.org/jak2.webp", jak2.App.LibraryArt.Capsule);
                Assert.Null(states[0].App.LibraryArt);
                // The launcher's version and sessions aren't the game's.
                Assert.Null(jak2.Version);
                Assert.Null(jak2.LastPlayed);
                Assert.Equal(0UL, jak2.PlayTime);

                Assert.Equal(Launcher, QuiverApp.LauncherOf(jak2.App.FolderName));
                Assert.Null(QuiverApp.LauncherOf("Other-Port"));
                Assert.Equal("Jak II", data.FindApp(Launcher + "|JAK2").Name);
                Assert.Null(data.FindApp(Launcher));
                Assert.Equal("OpenGOAL Launcher", data.FindWholeApp(Launcher).Name);
            }
        }

        [Fact]
        public void States_NoGameSetUp_OrNotInstalled_KeepTheLauncher()
        {
            using (var temp = new TempDirectory())
            {
                var data = Library(temp, ExecutableDatabase.Load(null));
                Assert.Equal(new[] { Launcher, "Other-Port" }, data.GetStates().Select(s => s.App.FolderName));

                Build(temp, "jak3");
                Assert.Equal(4, data.GetStates().Count);

                // Files left behind by an app Quiver no longer has installed.
                temp.WriteFile(@"data\installs.json", "{}", bom: false);
                var launcher = data.GetStates().Single(s => s.App.FolderName == Launcher);
                Assert.False(launcher.IsInstalled);
            }
        }

        [Fact]
        public void ReadyTag_IsTheLaunchers()
        {
            using (var temp = new TempDirectory())
            {
                var data = Library(temp, ExecutableDatabase.Load(null));
                Build(temp, "jak1");
                data.ReadyTag = "working";
                Assert.True(data.GetStates()[0].IsInstalled);
                Assert.False(data.GetStates()[1].AwaitingReadyTag);

                data.ReadyTag = "other";
                Assert.True(data.GetStates()[0].AwaitingReadyTag);
            }
        }

        [Fact]
        public void Plan_StartsEachGameWithoutTheLauncher_WhichIsAnotherAction()
        {
            using (var temp = new TempDirectory())
            {
                var database = ExecutableDatabase.Load(null);
                var data = Library(temp, database);
                Build(temp, "jak1", "jak2", "jak3");
                // Quiver Launcher 3's record of a Windows installer: only the launcher's own program.
                temp.WriteFile(@"data\apps\" + Launcher + @"\windows-installer.json", "{}");
                var dir = temp.Combine("data", "apps", Launcher);

                foreach (var game in new[] { "jak1", "jak2", "jak3" })
                {
                    var app = data.FindApp(Launcher + "|" + game);
                    var plan = ExecutablePlanner.Plan(dir, database.Find(app));

                    Assert.Equal(Path.Combine(dir, @"games\active\bin\gk.exe"), plan.Play.Path);
                    Assert.Equal($"-v --proj-path \"{dir}\\games\\active\\{game}\\data\" --game {game} -- -boot -fakeiso", plan.Play.Arguments);
                    Assert.True(plan.Play.HideConsole);
                    var other = Assert.Single(plan.Others);
                    Assert.Equal("OpenGOAL Launcher", other.Name);
                    Assert.Equal(Path.Combine(dir, "OpenGOAL-Launcher.exe"), other.Path);
                    Assert.EndsWith(@"\OpenGOAL\" + game, database.FindUserData(app).AppData);
                    Assert.False(ExecutablePlanner.IsSetupPending(dir, plan, database.FindSetup(app)));
                }
            }
        }

        [Fact]
        public void LocalFile_KeepsTheLaunchersEntryAsItWas()
        {
            using (var temp = new TempDirectory())
            {
                var path = temp.WriteFile("executables.local.json", "{\"apps\":[{\"name\":\"Mine\",\"folderName\":\"Other-Port\",\"reviewed\":true,\"play\":{\"file\":\"Other.exe\"}," +
                    "\"games\":[{\"key\":\"one\",\"name\":\"One\",\"play\":{\"file\":\"one.exe\"},\"setup\":{\"built\":\"one.exe\"}},{\"key\":\"bad\",\"name\":\"No play\"}]}]}", bom: false);
                var database = ExecutableDatabase.Load(path);

                var game = Assert.Single(database.FindGames(new QuiverApp { FolderName = "Other-Port" }));
                Assert.Equal("one", game.Key);
                Assert.Empty(database.FindGames(new QuiverApp { FolderName = "Another" }));

                database.SaveLocal();
                var saved = ExecutableDatabase.Load(path).LocalEntries.Single();
                Assert.Equal(2, saved.Games.Count);
                Assert.Null(saved.Games[0].FolderName);
            }
        }

        [Fact]
        public void ExtraGame_IsAddedNextToItsApp_WhichStaysAsItWas()
        {
            using (var temp = new TempDirectory())
            {
                const string folder = "FZeroGX-FZGXNative";
                temp.WriteFile(@"data\library.json", "[{\"id\":\"k17\",\"slug\":\"f-zero-gx-fzgx-native\",\"overrides\":{\"tags\":[\"working\"]}}]", bom: false);
                temp.WriteFile(@"data\catalog.json", "{\"k17\":{\"id\":\"k17\",\"name\":\"F-Zero GX\",\"projectName\":\"FZGX-Native\",\"launcher\":{\"folderName\":\"" + folder + "\"}}}", bom: false);
                temp.WriteFile(@"data\installs.json", "{\"k17\":{\"folder\":\"" + folder + "\",\"version\":\"v0.2.6\",\"playTime\":987}}", bom: false);
                temp.WriteFile(@"data\apps\" + folder + @"\make-fzero-gx.exe");
                var database = ExecutableDatabase.Load(null);
                var data = new QuiverV4LibraryData(temp.Combine("data")) { GamesOf = database.FindGames };

                // Only the port's installer: nothing to add yet.
                Assert.Equal(folder, Assert.Single(data.GetStates()).App.FolderName);

                var exe = temp.WriteFile(@"data\apps\" + folder + @"\F-Zero GX (Europe)\F-Zero GX.exe");
                var states = data.GetStates();
                Assert.Equal(new[] { folder, folder + "|ax" }, states.Select(s => s.App.FolderName));
                Assert.All(states, s => Assert.True(s.IsInstalled));

                var gx = states[0];
                Assert.Null(gx.App.GameKey);
                Assert.False(gx.App.IsExtraGame);
                Assert.Equal("v0.2.6", gx.Version);
                Assert.NotEqual(0UL, gx.PlayTime);
                var gxPlan = ExecutablePlanner.Plan(gx.InstallDirectory, database.Find(gx.App));
                Assert.Equal(exe, gxPlan.Play.Path);
                Assert.Empty(gxPlan.Play.Environment);

                var ax = states[1];
                Assert.Equal("F-Zero AX", ax.App.Name);
                Assert.True(ax.App.IsExtraGame);
                Assert.Equal(0UL, ax.PlayTime);
                var axPlan = ExecutablePlanner.Plan(ax.InstallDirectory, database.Find(ax.App));
                Assert.Equal(exe, axPlan.Play.Path);
                Assert.Equal("1", axPlan.Play.Environment["FZGX_AX"]);
                Assert.Equal(database.FindUserData(gx.App).AppData, database.FindUserData(ax.App).AppData);
                Assert.NotNull(data.FindApp(folder));

                // A game of a launcher still takes its place.
                Assert.DoesNotContain(database.FindGames(new QuiverApp { FolderName = Launcher }), g => g.GamesAreExtra);
            }
        }
    }
}
