using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Threading;
using QuiverLibrary.Core.Executables;
using QuiverLibrary.Core.Releases;
using QuiverLibrary.Core.Tests.TestSupport;
using Xunit;

namespace QuiverLibrary.Core.Tests
{
    public class StandaloneTests
    {
        private static ExecutableEntry Jet2Entry() => new ExecutableEntry
        {
            Name = "Jet Set Radio Future",
            FolderName = "JetSetRadioFuture-JetSetRadioFutureForPC",
            Repository = "2Jet2Set/Jet2",
            Play = new ExecutableTarget { File = "Jet2.exe" },
            Standalone = new StandaloneInfo { Project = "Jet2", Asset = "*-windows.zip" },
            Reviewed = true,
        };

        [Fact]
        public void LoadApps_AddsStandaloneApps_UnlessQuiverHasThatFolder()
        {
            using (var temp = new TempDirectory())
            {
                temp.WriteFile("apps.json", @"{ ""apps"": [ { ""name"": ""Zelda 64"", ""folderName"": ""Zelda64Recomp"" } ] }");
                temp.WriteFile(@"Apps\JetSetRadioFuture-JetSetRadioFutureForPC\Jet2.exe", "x");
                var data = new QuiverLibraryData(temp.Path)
                {
                    StandaloneEntries = new List<ExecutableEntry>
                    {
                        Jet2Entry(),
                        new ExecutableEntry { FolderName = "zelda64recomp", Standalone = new StandaloneInfo() },
                        new ExecutableEntry { FolderName = "NotThere", Name = "Missing", Standalone = new StandaloneInfo() },
                    },
                };

                var states = data.GetStates();

                Assert.Equal(3, states.Count);
                Assert.False(states.Single(s => s.App.FolderName == "Zelda64Recomp").App.IsStandalone);
                var jet = states.Single(s => s.App.FolderName == "JetSetRadioFuture-JetSetRadioFutureForPC");
                Assert.True(jet.App.IsStandalone);
                Assert.True(jet.IsInstalled);
                Assert.Equal("Jet Set Radio Future", jet.App.Name);
                Assert.Equal("Jet2", jet.App.Project);
                Assert.Equal("2Jet2Set/Jet2", jet.App.Repository);
                Assert.Null(jet.Version);
                Assert.False(states.Single(s => s.App.FolderName == "NotThere").IsInstalled);
            }
        }

        [Fact]
        public void StandaloneState_VersionIsTheRecordedRelease()
        {
            using (var temp = new TempDirectory())
            {
                temp.WriteFile("apps.json", @"{ ""apps"": [] }");
                var dir = temp.CreateFolder(@"Apps\JetSetRadioFuture-JetSetRadioFutureForPC");
                var release = new GitHubRelease { Tag = "v0.9.16" };
                StandaloneReleases.WriteInstalled(dir, release, new GitHubAsset { Name = "Jet2-v0.9.16-windows.zip" });
                var data = new QuiverLibraryData(temp.Path) { StandaloneEntries = new List<ExecutableEntry> { Jet2Entry() } };

                var state = data.GetStates().Single();

                Assert.True(state.IsInstalled);
                Assert.Equal("v0.9.16", state.Version);
                Assert.False(StandaloneReleases.IsUpdate(StandaloneReleases.ReadInstalled(dir), release));
                Assert.True(StandaloneReleases.IsUpdate(StandaloneReleases.ReadInstalled(dir), new GitHubRelease { Tag = "v0.9.17" }));
                Assert.True(StandaloneReleases.IsUpdate(null, release));
            }
        }

        [Fact]
        public void Database_StandaloneEntries_ShipJet2()
        {
            var db = ExecutableDatabase.Load(null);

            var jet = db.FindStandalone("jetsetradiofuture-jetsetradiofutureforpc");

            Assert.NotNull(jet);
            Assert.Equal("2Jet2Set/Jet2", jet.Repository);
            Assert.Equal("Jet2.exe", db.Find(new QuiverApp { FolderName = jet.FolderName }).Play.File);
            Assert.Null(db.FindStandalone("Zelda64Recomp"));
        }

        [Fact]
        public void PickAsset_MatchesThePattern_WithoutCase()
        {
            var release = new GitHubRelease
            {
                Tag = "v0.9.16",
                Assets = new[] { "Jet2-v0.9.16-android.apk", "Jet2-v0.9.16-linux.tar.gz", "Jet2-v0.9.16-Windows.zip" }
                    .Select(n => new GitHubAsset { Name = n, Url = "https://example.com/" + n }).ToList(),
            };

            Assert.Equal("Jet2-v0.9.16-Windows.zip", StandaloneReleases.PickAsset(release, "*-windows.zip").Name);
            Assert.Null(StandaloneReleases.PickAsset(release, "*-macos.zip"));
            Assert.Null(StandaloneReleases.PickAsset(release, ""));
        }

        [Fact]
        public void ParseApi_ReadsTagDateAndSha256()
        {
            var release = GitHubReleases.ParseApi(@"{ ""tag_name"": ""v0.9.16"", ""published_at"": ""2026-12-20T08:01:35Z"", ""draft"": false,
                ""assets"": [ { ""name"": ""Jet2-v0.9.16-windows.zip"", ""size"": 60716320,
                  ""browser_download_url"": ""https://github.com/2Jet2Set/Jet2/releases/download/v0.9.16/Jet2-v0.9.16-windows.zip"",
                  ""digest"": ""sha256:ABCDEF0123456789abcdef0123456789abcdef0123456789abcdef0123456789"" },
                  { ""name"": ""old.zip"", ""browser_download_url"": ""https://example.com/old.zip"", ""digest"": null } ] }");

            Assert.Equal("v0.9.16", release.Tag);
            Assert.Equal(new DateTime(2026, 12, 20, 8, 1, 35, DateTimeKind.Utc), release.PublishedUtc);
            Assert.Equal(2, release.Assets.Count);
            Assert.Equal("abcdef0123456789abcdef0123456789abcdef0123456789abcdef0123456789", release.Assets[0].Sha256);
            Assert.Equal(60716320, release.Assets[0].Size);
            Assert.Null(release.Assets[1].Sha256);
        }

        [Fact]
        public void WebPages_GiveTagAssetsAndDate()
        {
            Assert.Equal("v0.9.16", GitHubReleases.TagFromLocation("https://github.com/2Jet2Set/Jet2/releases/tag/v0.9.16"));
            Assert.Null(GitHubReleases.TagFromLocation("https://github.com/2Jet2Set/Jet2/releases"));

            var assets = GitHubReleases.ParseExpandedAssets(
                "<a href=\"/2Jet2Set/Jet2/releases/download/v0.9.16/Jet2-v0.9.16-windows.zip\" rel=\"nofollow\">" +
                "<a href=\"/2Jet2Set/Jet2/releases/download/v0.9.16/Jet2-v0.9.16-windows.zip\">" +
                "<a href=\"/2Jet2Set/Jet2/archive/refs/tags/v0.9.16.zip\">", "2Jet2Set/Jet2");
            Assert.Single(assets);
            Assert.Equal("https://github.com/2Jet2Set/Jet2/releases/download/v0.9.16/Jet2-v0.9.16-windows.zip", assets[0].Url);

            Assert.Equal(new DateTime(2026, 12, 20, 8, 1, 35, DateTimeKind.Utc),
                GitHubReleases.ParseTagPageDate("<relative-time class=\"no-wrap\" prefix=\"\" datetime=\"2026-12-20T08:01:35Z\">"));
            Assert.Equal("2Jet2Set/Jet2", GitHubReleases.NormalizeRepository("https://github.com/2Jet2Set/Jet2.git"));
            Assert.Null(GitHubReleases.NormalizeRepository("not a repo"));
        }

        [Fact]
        public void LooksLike_AProgramBuiltShortlyBeforeTheRelease()
        {
            using (var temp = new TempDirectory())
            {
                var exe = temp.WriteFile("Jet2.exe", "x");
                var published = new DateTime(2026, 12, 20, 8, 1, 35, DateTimeKind.Utc);
                File.SetLastWriteTimeUtc(exe, published.AddHours(-5));
                Assert.True(StandaloneReleases.LooksLike(exe, new GitHubRelease { Tag = "a", PublishedUtc = published }));

                File.SetLastWriteTimeUtc(exe, published.AddDays(-3));
                Assert.False(StandaloneReleases.LooksLike(exe, new GitHubRelease { Tag = "a", PublishedUtc = published }));
                Assert.False(StandaloneReleases.LooksLike(exe, new GitHubRelease { Tag = "a" }));
                Assert.False(StandaloneReleases.LooksLike(temp.Combine("missing.exe"), new GitHubRelease { Tag = "a", PublishedUtc = published }));
            }
        }

        [Fact]
        public void CommonRoot_OnlyWhenEveryEntryIsInOneFolder()
        {
            Assert.Equal("Game-1.0", StandaloneReleases.CommonRoot(new[] { "Game-1.0/", "Game-1.0/a.exe", "Game-1.0/sub/b.dll" }));
            Assert.Null(StandaloneReleases.CommonRoot(new[] { "a.exe", "sub/b.dll" }));
            Assert.Null(StandaloneReleases.CommonRoot(new[] { "One/a.exe", "Two/b.dll" }));
        }

        [Fact]
        public void ExtractOver_OverwritesProgramFiles_KeepsTheRest_AndLeavesNoTemporaryFolder()
        {
            using (var temp = new TempDirectory())
            {
                var app = temp.CreateFolder(@"Apps\Jet2");
                File.WriteAllText(Path.Combine(app, "Jet2.exe"), "old");
                File.WriteAllText(Path.Combine(app, "jsrf.ini"), "mine");
                Directory.CreateDirectory(Path.Combine(app, "save"));
                File.WriteAllText(Path.Combine(app, "save", "online.key"), "key");
                var zip = MakeZip(temp.Combine("release.zip"), new Dictionary<string, string>
                {
                    ["Jet2-v1/Jet2.exe"] = "new",
                    ["Jet2-v1/hd/a.png"] = "png",
                    ["Jet2-v1/mods/music/"] = null,
                });

                var written = StandaloneReleases.ExtractOver(zip, app, CancellationToken.None);

                Assert.Equal(2, written);
                Assert.Equal("new", File.ReadAllText(Path.Combine(app, "Jet2.exe")));
                Assert.Equal("png", File.ReadAllText(Path.Combine(app, "hd", "a.png")));
                Assert.Equal("mine", File.ReadAllText(Path.Combine(app, "jsrf.ini")));
                Assert.Equal("key", File.ReadAllText(Path.Combine(app, "save", "online.key")));
                Assert.Single(Directory.GetDirectories(temp.Combine("Apps")));
            }
        }

        [Fact]
        public void ExtractOver_CreatesTheFolder_AndRefusesEntriesOutsideIt()
        {
            using (var temp = new TempDirectory())
            {
                var app = temp.Combine("Apps", "New");
                var good = MakeZip(temp.Combine("good.zip"), new Dictionary<string, string> { ["a.exe"] = "a", ["b/c.dll"] = "c" });
                Assert.Equal(2, StandaloneReleases.ExtractOver(good, app, CancellationToken.None));
                Assert.True(File.Exists(Path.Combine(app, "b", "c.dll")));

                var evil = MakeZip(temp.Combine("evil.zip"), new Dictionary<string, string> { ["../escape.txt"] = "x", ["a.exe"] = "a" });
                Assert.Throws<InvalidDataException>(() => StandaloneReleases.ExtractOver(evil, app, CancellationToken.None));
                Assert.False(File.Exists(temp.Combine("Apps", "escape.txt")));
                Assert.Single(Directory.GetDirectories(temp.Combine("Apps")));
            }
        }

        private static string MakeZip(string path, Dictionary<string, string> entries)
        {
            using (var stream = new FileStream(path, FileMode.Create))
            using (var zip = new ZipArchive(stream, ZipArchiveMode.Create))
            {
                foreach (var entry in entries)
                {
                    var item = zip.CreateEntry(entry.Key);
                    if (entry.Value != null)
                    {
                        using (var writer = new StreamWriter(item.Open(), new UTF8Encoding(false)))
                        {
                            writer.Write(entry.Value);
                        }
                    }
                }
            }

            return path;
        }
    }
}
