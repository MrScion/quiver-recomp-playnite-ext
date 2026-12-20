using System;
using System.Collections.Generic;
using System.Linq;
using QuiverLibrary.Core.Executables;
using QuiverLibrary.Core.Tests.TestSupport;
using Xunit;

namespace QuiverLibrary.Core.Tests
{
    /// <summary>Quiver Launcher 4: finding it, reading its library and what this extension takes from it.</summary>
    public class QuiverV4Tests
    {
        private static string Json(string path) => path.Replace("\\", "\\\\");

        /// <summary>A portable Quiver Launcher 4 unzipped over a portable Quiver Launcher 3, as on the user's computer.</summary>
        private static void CreatePortableOverV3(TempDirectory temp)
        {
            temp.WriteFile(".portable");
            temp.WriteFile("Update.exe");
            temp.WriteFile(@"current\QuiverLauncher.exe");
            temp.WriteFile("QuiverLauncher.exe");
            temp.WriteFile("portable.txt");
            temp.WriteFile("apps.json", "{\"apps\":[" +
                "{\"name\":\"GoldenEye 007\",\"folderName\":\"GoldenEye007-GoldenEye007XBLAPCRecomp\",\"repository\":\"CaiusCodes/GoldenEye-007-XBLA-PC-Recomp\",\"project\":\"GoldenEye XBLA\"," +
                "\"mods\":{\"sources\":[{\"provider\":\"gamebanana\",\"sourceUrl\":\"https://gamebanana.com/games/1\"}]}}," +
                "{\"name\":\"Syphon Filter 2\",\"folderName\":\"SyphonFilter2-Recompiled\",\"repository\":\"alexbeav/syphon-filter-2-recompiled\",\"tags\":[\"recomp\",\"widescreen\"]}" +
                "]}");
        }

        private static void WriteV4Library(TempDirectory temp)
        {
            var apps = temp.Combine("Apps");
            temp.WriteFile(@"data\apps-folder.json", "{\"path\":\"" + Json(apps) + "\"}", bom: false);
            temp.WriteFile(@"data\library.json", "[" +
                "{\"addedAt\":1,\"id\":\"k1700\",\"slug\":\"goldeneye-007\"}," +
                "{\"addedAt\":1,\"id\":\"github:alexbeav/syphon-filter-2-recompiled\",\"slug\":\"\",\"custom\":{\"name\":\"Syphon Filter 2\",\"provider\":\"github\",\"repository\":\"alexbeav/syphon-filter-2-recompiled\"}}," +
                "{\"addedAt\":1,\"id\":\"k175\",\"slug\":\"spirit-tracks\",\"overrides\":{\"name\":\"Spirit Tracks HD\",\"tags\":[\"recomp\",\"ultrawide\"]}}," +
                "{\"addedAt\":1,\"id\":\"k999\",\"slug\":\"not-installed\"}," +
                "{\"addedAt\":1,\"id\":\"k000\",\"slug\":\"gone\",\"removed\":true}" +
                "]", bom: false);
            temp.WriteFile(@"data\catalog.json", "{" +
                "\"k1700\":{\"id\":\"k1700\",\"slug\":\"goldeneye-007\",\"name\":\"GoldenEye 007\",\"projectName\":\"GoldenEye 007 XBLA PC Recomp\",\"artwork\":\"https://x/icon.ico\"," +
                "\"libraryArt\":{\"capsule\":\"https://x/capsule.png\",\"hero\":\"https://x/hero.png\"},\"tags\":[\"recomp\",\"controller support\"]," +
                "\"launcher\":{\"filesToAdd\":[],\"folderName\":\"GoldenEye007-GoldenEye007XBLAPCRecomp\",\"preferredExecutables\":{\"windows\":[\"007.exe\"]}},\"verified\":{\"pinned\":true,\"version\":\"v1\"},\"recommended\":5}," +
                "\"github:alexbeav/syphon-filter-2-recompiled\":{\"id\":\"github:alexbeav/syphon-filter-2-recompiled\",\"slug\":\"\",\"name\":\"Syphon Filter 2\",\"tags\":[],\"launcher\":{\"folderName\":\"syphon-filter-2-recompiled\"}}," +
                "\"k175\":{\"id\":\"k175\",\"slug\":\"spirit-tracks\",\"name\":\"Spirit Tracks\",\"tags\":[\"recomp\"],\"launcher\":{\"folderName\":\"TheLegendOfZeldaSpiritTracks-SpiritTracksRecomp\"}}," +
                "\"k999\":{\"id\":\"k999\",\"slug\":\"not-installed\",\"name\":\"Not Installed\",\"tags\":[],\"launcher\":{\"folderName\":\"NotInstalled-Port\"}}" +
                "}", bom: false);
            temp.WriteFile(@"data\installs.json", "{" +
                // Brought over from Quiver Launcher 3: its own folder (dir), no checksum.
                "\"k1700\":{\"dir\":\"" + Json(temp.Combine("Apps", "GoldenEye007-GoldenEye007XBLAPCRecomp")) + "\",\"executables\":[\"007.exe\"],\"folder\":\"007\",\"inApps\":true,\"version\":\"v0.9.7a\"}," +
                "\"github:alexbeav/syphon-filter-2-recompiled\":{\"dir\":\"" + Json(temp.Combine("Apps", "SyphonFilter2-Recompiled")) + "\",\"executables\":[],\"folder\":\"syphon-filter-2-recompiled\",\"version\":\"v0.2.0\"}," +
                // Installed by Quiver Launcher 4: in the apps folder, with its checksum and play data.
                "\"k175\":{\"checksum\":\"sha256:65C4\",\"executables\":[\"SpiritTracks.exe\"],\"folder\":\"TheLegendOfZeldaSpiritTracks-SpiritTracksRecomp\",\"group\":\"NDS\"," +
                "\"lastPlayed\":1796125081215,\"playTime\":10.6,\"releaseId\":\"r1\",\"version\":\"v0.4.0\"}" +
                "}", bom: false);
            temp.WriteFile(@"Apps\GoldenEye007-GoldenEye007XBLAPCRecomp\007.exe");
            temp.WriteFile(@"Apps\GoldenEye007-GoldenEye007XBLAPCRecomp\installed-build.txt", "ge.zip\r\nabcd\r\n");
            temp.WriteFile(@"Apps\SyphonFilter2-Recompiled\SF2.exe");
            temp.WriteFile(@"Apps\NDS\TheLegendOfZeldaSpiritTracks-SpiritTracksRecomp\SpiritTracks.exe");
        }

        [Fact]
        public void FromPath_PortableV4OverV3_ReadsVersion4AndKeepsVersion3ForItsRepositories()
        {
            using (var temp = new TempDirectory())
            {
                CreatePortableOverV3(temp);

                var install = QuiverInstallation.FromPath(temp.Path);

                Assert.True(install.IsV4);
                Assert.Equal(temp.Combine("data"), install.DataRoot);
                Assert.Equal(temp.Combine("QuiverLauncher.exe"), install.LauncherExe);
                Assert.Null(install.CliExe);
                Assert.Equal(temp.Path, install.LegacyDataRoot);
            }
        }

        [Fact]
        public void FromPath_Version3WithoutPortableTxt_StaysVersion3()
        {
            using (var temp = new TempDirectory())
            {
                temp.WriteFile(".portable");
                temp.WriteFile("QuiverLauncher.exe");
                temp.WriteFile(@"current\QuiverLauncher.exe");

                var install = QuiverInstallation.FromPath(temp.Path);

                Assert.False(install.IsV4);
                Assert.Equal(temp.Combine("current", "QuiverLauncher.exe"), install.CliExe);
            }
        }

        [Fact]
        public void FromPath_InstalledV4_UsesTheRoamingAppDataFolder()
        {
            using (var temp = new TempDirectory())
            {
                temp.WriteFile(@"Program\Quiver Launcher.exe");
                temp.WriteFile(@"Roaming\com.quiverlauncher.app\library.json", "[]", bom: false);

                var install = QuiverInstallation.FromPath(temp.Combine("Program"), temp.Combine("Roaming"), temp.Combine("Local"));

                Assert.True(install.IsV4);
                Assert.Equal(temp.Combine("Roaming", "com.quiverlauncher.app"), install.DataRoot);
                Assert.Equal(temp.Combine("Program", "Quiver Launcher.exe"), install.LauncherExe);
                Assert.Null(install.LegacyDataRoot);
            }
        }

        [Fact]
        public void LoadApps_KeepsQuiver3FolderNames_AndFillsInFromTheOldLibrary()
        {
            using (var temp = new TempDirectory())
            {
                CreatePortableOverV3(temp);
                WriteV4Library(temp);
                var data = QuiverLibraryData.For(QuiverInstallation.FromPath(temp.Path));

                var apps = data.LoadApps().ToDictionary(a => a.FolderName);

                Assert.True(data.IsV4);
                Assert.Equal(new[] { "GoldenEye007-GoldenEye007XBLAPCRecomp", "SyphonFilter2-Recompiled", "TheLegendOfZeldaSpiritTracks-SpiritTracksRecomp", "NotInstalled-Port" }, apps.Keys);

                var ge = apps["GoldenEye007-GoldenEye007XBLAPCRecomp"];
                Assert.Equal("k1700", ge.Id);
                Assert.Equal("goldeneye-007", ge.Slug);
                Assert.Equal("GoldenEye 007", ge.Name);
                Assert.Equal("GoldenEye XBLA", ge.Project);
                Assert.Equal("CaiusCodes/GoldenEye-007-XBLA-PC-Recomp", ge.Repository);
                Assert.Equal("https://x/icon.ico", ge.AppIconUrl);
                Assert.Equal("https://x/capsule.png", ge.LibraryArt.Capsule);
                Assert.Single(ge.Mods.Sources);
                Assert.Contains("controller support", ge.Tags);

                // A custom app: its tags from the old library, since the catalog has none for it.
                var sf2 = apps["SyphonFilter2-Recompiled"];
                Assert.Equal("alexbeav/syphon-filter-2-recompiled", sf2.Repository);
                Assert.Equal(new[] { "recomp", "widescreen" }, sf2.Tags);

                var st = apps["TheLegendOfZeldaSpiritTracks-SpiritTracksRecomp"];
                Assert.Equal("Spirit Tracks HD", QuiverGameNaming.DisplayName(st));
                Assert.Equal(new[] { "recomp", "ultrawide" }, st.Tags);
            }
        }

        [Fact]
        public void GetState_ReadsInstallsJson()
        {
            using (var temp = new TempDirectory())
            {
                CreatePortableOverV3(temp);
                WriteV4Library(temp);
                var data = QuiverLibraryData.For(QuiverInstallation.FromPath(temp.Path));

                var states = data.GetStates().ToDictionary(s => s.App.FolderName);

                var ge = states["GoldenEye007-GoldenEye007XBLAPCRecomp"];
                Assert.True(ge.IsInstalled);
                Assert.Equal(temp.Combine("Apps", "GoldenEye007-GoldenEye007XBLAPCRecomp"), ge.InstallDirectory);
                Assert.Equal("v0.9.7a", ge.Version);
                Assert.Null(ge.Build);
                // No checksum (brought over from version 3): version 3's file keeps the fingerprint it had.
                Assert.Equal("v0.9.7a|abcd", QuiverSetupUpdates.Fingerprint(ge.InstallDirectory, ge.Version, ge.Build));

                var st = states["TheLegendOfZeldaSpiritTracks-SpiritTracksRecomp"];
                Assert.True(st.IsInstalled);
                Assert.Equal(temp.Combine("Apps", "NDS", "TheLegendOfZeldaSpiritTracks-SpiritTracksRecomp"), st.InstallDirectory);
                Assert.Equal("65C4", st.Build);
                Assert.Equal("v0.4.0|65C4", QuiverSetupUpdates.Fingerprint(st.InstallDirectory, st.Version, st.Build));
                Assert.Equal(new[] { "SpiritTracks.exe" }, st.QuiverPrograms);
                Assert.Equal(new DateTime(2026, 12, 1, 11, 38, 1, 215, DateTimeKind.Utc).ToLocalTime(), st.LastPlayed);
                Assert.Equal(10UL, st.PlayTime);

                Assert.False(states["NotInstalled-Port"].IsInstalled);
                Assert.Equal(temp.Combine("Apps", "NotInstalled-Port"), states["NotInstalled-Port"].InstallDirectory);
            }
        }

        [Fact]
        public void ReadyTag_OnlyTaggedInstallsCountAsInstalled_OthersStayInstalledInQuiver()
        {
            using (var temp = new TempDirectory())
            {
                CreatePortableOverV3(temp);
                WriteV4Library(temp);
                temp.WriteFile(@"Apps\Standalone-Port\Game.exe");
                var data = QuiverLibraryData.For(QuiverInstallation.FromPath(temp.Path));
                data.ReadyTag = " UltraWide ";
                data.StandaloneEntries = new List<ExecutableEntry>
                {
                    new ExecutableEntry { Name = "Standalone", FolderName = "Standalone-Port", Standalone = new StandaloneInfo() },
                };

                var states = data.GetStates().ToDictionary(s => s.App.FolderName);

                // The player's tag (overrides.tags), without case or spaces.
                var tagged = states["TheLegendOfZeldaSpiritTracks-SpiritTracksRecomp"];
                Assert.True(tagged.IsInstalled);
                Assert.True(tagged.InstalledInQuiver);
                Assert.False(tagged.AwaitingReadyTag);

                var untagged = states["GoldenEye007-GoldenEye007XBLAPCRecomp"];
                Assert.False(untagged.IsInstalled);
                Assert.True(untagged.InstalledInQuiver);
                Assert.True(untagged.AwaitingReadyTag);
                Assert.Equal("v0.9.7a", untagged.Version);

                Assert.False(states["NotInstalled-Port"].InstalledInQuiver);
                Assert.False(states["NotInstalled-Port"].AwaitingReadyTag);

                // Apps outside Quiver have no Quiver tags: left alone.
                Assert.True(states["Standalone-Port"].IsInstalled);

                data.ReadyTag = "";
                Assert.True(data.GetState(untagged.App, data.AppsFolder).IsInstalled);
            }
        }

        /// <summary>
        /// Quiver Launcher 4.3 portable (portable_paths.rs): paths inside its folder are saved relative to it, as on the
        /// user's computer ("./Apps/…" in installs.json, the install's "folder" being the catalog's slug).
        /// </summary>
        [Fact]
        public void GetState_Quiver43RelativePaths_AreReadAgainstThePortableFolder()
        {
            using (var temp = new TempDirectory())
            {
                CreatePortableOverV3(temp);
                WriteV4Library(temp);
                temp.WriteFile(@"data\apps-folder.json", "{\"path\":\"./Apps\"}", bom: false);
                temp.WriteFile(@"data\installs.json", "{" +
                    "\"k1700\":{\"dir\":\"./Apps/GoldenEye007-GoldenEye007XBLAPCRecomp\",\"executables\":[\"007.exe\"],\"folder\":\"goldeneye-007\",\"inApps\":true,\"version\":\"v0.9.8d\"}," +
                    "\"github:alexbeav/syphon-filter-2-recompiled\":{\"dir\":\"./Apps/SyphonFilter2-Recompiled\",\"executables\":[],\"folder\":\"syphon-filter-2-recompiled\",\"version\":\"v0.2.0\"," +
                    "\"program\":\"./Apps/SyphonFilter2-Recompiled/SF2.exe\"}," +
                    "\"k175\":{\"executables\":[\"SpiritTracks.exe\"],\"folder\":\"TheLegendOfZeldaSpiritTracks-SpiritTracksRecomp\",\"group\":\"NDS\",\"version\":\"v0.4.0\"," +
                    "\"launch\":{\"programs\":[\"bin\\\\Spirit.exe\",\"./Apps/NDS/TheLegendOfZeldaSpiritTracks-SpiritTracksRecomp/Play.bat\",\"./Apps/Elsewhere/x.exe\"]}}" +
                    "}", bom: false);
                var data = (QuiverV4LibraryData)QuiverLibraryData.For(QuiverInstallation.FromPath(temp.Path));

                Assert.Equal(temp.Path, data.PortableRoot);
                Assert.Equal(temp.Combine("Apps"), data.AppsFolder);
                var states = data.GetStates().ToDictionary(s => s.App.FolderName);

                var ge = states["GoldenEye007-GoldenEye007XBLAPCRecomp"];
                Assert.True(ge.IsInstalled);
                Assert.Equal(temp.Combine("Apps", "GoldenEye007-GoldenEye007XBLAPCRecomp"), ge.InstallDirectory);

                var sf = states["SyphonFilter2-Recompiled"];
                Assert.True(sf.IsInstalled);
                Assert.Equal(new[] { temp.Combine("Apps", "SyphonFilter2-Recompiled", "SF2.exe") }, sf.QuiverPrograms);

                var st = states["TheLegendOfZeldaSpiritTracks-SpiritTracksRecomp"];
                Assert.True(st.IsInstalled);
                Assert.Equal(new[] { @"bin\Spirit.exe", "Play.bat", "SpiritTracks.exe" }, st.QuiverPrograms);
            }
        }

        [Fact]
        public void Paths_AreResolvedAsQuiverDoes()
        {
            Assert.Equal(@"E:\Q\Apps\Game", QuiverV4Paths.Resolve("./Apps/Game", @"E:\Q"));
            Assert.Equal(@"E:\Apps", QuiverV4Paths.Resolve("../Apps", @"E:\Q"));
            Assert.Equal(@"E:\Games\Apps", QuiverV4Paths.Resolve("/Games/Apps", @"E:\Q\data"));
            Assert.Equal(@"E:\Q", QuiverV4Paths.Resolve(".", @"E:\Q"));
            Assert.Equal(@"D:\Apps\X", QuiverV4Paths.Resolve(@"D:\Apps\X", @"E:\Q"));
            Assert.Equal(@"\\nas\share\Apps", QuiverV4Paths.Resolve(@"\\nas\share\Apps", @"E:\Q"));
            Assert.Null(QuiverV4Paths.Resolve("  ", @"E:\Q"));
            Assert.Null(QuiverV4Paths.Resolve("Apps", null));
            Assert.True(QuiverV4Paths.IsExplicitRelative("./x"));
            Assert.False(QuiverV4Paths.IsExplicitRelative("Play.bat"));
        }

        [Fact]
        public void GetState_AFolderThatIsGone_IsNotInstalled()
        {
            using (var temp = new TempDirectory())
            {
                CreatePortableOverV3(temp);
                WriteV4Library(temp);
                System.IO.Directory.Delete(temp.Combine("Apps", "SyphonFilter2-Recompiled"), true);
                var data = QuiverLibraryData.For(QuiverInstallation.FromPath(temp.Path));

                Assert.False(data.GetStates().Single(s => s.App.FolderName == "SyphonFilter2-Recompiled").IsInstalled);
            }
        }

        [Fact]
        public void ResolveExecutable_QuiversProgramsOnlySettleATie_UnlessAbsolute()
        {
            using (var temp = new TempDirectory())
            {
                var game = temp.WriteFile(@"App\Game.exe");
                var other = temp.WriteFile(@"App\Other.exe");
                temp.WriteFile(@"App\Launcher.exe");
                var nested = temp.WriteFile(@"App\recomp\build\Buffy.exe");
                var dir = temp.Combine("App");

                Assert.Equal(other, QuiverLibraryData.ResolveExecutable(dir, new List<string> { "other.EXE" }));
                Assert.Equal(game, QuiverLibraryData.ResolveExecutable(dir, new List<string> { "G*.exe" }));
                Assert.Null(QuiverLibraryData.ResolveExecutable(dir, new List<string>()));
                Assert.Equal(nested, QuiverLibraryData.ResolveExecutable(dir, new List<string> { nested }));
                Assert.True(QuiverLibraryData.MatchesProgram(dir, nested, new[] { "recomp/build/Buffy.exe" }));
                Assert.False(QuiverLibraryData.MatchesProgram(dir, nested, new[] { "build/Buffy.exe" }));
                Assert.True(QuiverLibraryData.MatchesProgram(dir, nested, new[] { "./recomp/*/buffy.exe" }));

                var plan = ExecutablePlanner.Plan(dir, null, null, new List<string> { "Other.exe" });
                Assert.Equal(other, plan.Play.Path);
            }
        }

        [Fact]
        public void Checksum_And_Time_AreReadAsQuiverWritesThem()
        {
            Assert.Equal("abc", QuiverV4LibraryData.Checksum(" sha256:abc "));
            Assert.Equal("abc", QuiverV4LibraryData.Checksum("abc"));
            Assert.Null(QuiverV4LibraryData.Checksum("sha256:"));
            Assert.Null(QuiverV4LibraryData.FromUnixMilliseconds(null));
            Assert.Null(QuiverV4LibraryData.FromUnixMilliseconds(0));
            Assert.Equal(new DateTime(1970, 1, 1, 0, 0, 1, DateTimeKind.Utc).ToLocalTime(), QuiverV4LibraryData.FromUnixMilliseconds(1000));
        }

        [Fact]
        public void Folder_ANumberedInstallFolder_KeepsTheCatalogsName()
        {
            Assert.Equal("CTR-PC", QuiverV4LibraryData.Folder(@"E:\Apps\CTR-PC (2)", "CTR-PC"));
            Assert.Equal("CTR-PC", QuiverV4LibraryData.Folder(@"E:\Apps\CTR-PC 2\", "CTR-PC"));
            Assert.Equal("CTR-PC", QuiverV4LibraryData.Folder(@"E:\Apps\CTR-PC", "CTR-PC"));
            Assert.Equal("CTR-PC Deluxe", QuiverV4LibraryData.Folder(@"E:\Apps\CTR-PC Deluxe", "CTR-PC"));
            Assert.Equal("Old-v3-Folder", QuiverV4LibraryData.Folder(@"E:\Apps\Old-v3-Folder", "new-folder"));
            Assert.Null(QuiverV4LibraryData.Folder(null, "CTR-PC"));
        }

        [Fact]
        public void Links_AreQuiversOwn()
        {
            Assert.Equal("quiverlauncher://app/goldeneye-007", QuiverLinks.AppPage("goldeneye-007"));
            Assert.Equal("quiverlauncher://", QuiverLinks.AppPage(""));
            Assert.Equal("quiverlauncher://", QuiverLinks.AppPage("../x"));
            Assert.Equal("https://quiverlauncher.com/apps/goldeneye-007", QuiverLinks.WebsitePage("goldeneye-007"));
            Assert.Null(QuiverLinks.WebsitePage(null));
            Assert.Equal("--launch \"github:alexbeav/syphon-filter-2-recompiled\"", QuiverLinks.LaunchArguments("github:alexbeav/syphon-filter-2-recompiled"));
        }
    }
}
