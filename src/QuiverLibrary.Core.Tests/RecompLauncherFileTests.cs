using System;
using System.Collections.Generic;
using System.Linq;
using QuiverLibrary.Core.Executables;
using QuiverLibrary.Core.Tests.TestSupport;
using Xunit;

namespace QuiverLibrary.Core.Tests
{
    /// <summary>recomplauncher.json, read as Quiver Launcher 4.3 reads it (port_setup.rs).</summary>
    public class RecompLauncherFileTests
    {
        // As Mario Kart Arcade GP 2 (OpenGP), Fable III and Uncharted: Golden Abyss ship it, trimmed.
        private const string Manifest = "\uFEFF{\"$schema\":\"https://recomplauncher.com/schema/recomplauncher.json\",\"format\":1," +
            "\"name\":\"Port\",\"repo\":\"owner/port\"," +
            "\"start\":{\"program\":[\"Port.AppImage\",\"bin/port.exe\",\"{install}/x.exe\"],\"args\":[\"--play\",\"--iso\",\"{game}\",\"--disc={input:disc}\",\"--data\",\"{data}\",\"--odd={nope}\"]," +
            "\"env\":{\"PORT_PLAY\":\"1\",\"PORT_ROOT\":\"{install}/game\",\"PATH\":\"x\",\"RECOMPLAUNCHER_X\":\"1\",\"PORT_DISC\":\"{input:disc}\",\"lower\":\"1\"}}," +
            "\"prepare\":{\"program\":\"setup.exe\",\"args\":[\"--game={input:game}\"],\"done\":[\"{data}/prepared\",\"{install}/game/main.bin\"]}," +
            "\"saves\":[\"{data}/saves\",\"{install}/settings.ini\",\"{documents}/Port/saves\",\"{nope}/x\"]}";

        [Fact]
        public void Parse_ReadsFormat1Only_AndOneOrManyPrograms()
        {
            var file = RecompLauncherFile.Parse(Manifest);
            Assert.NotNull(file);
            Assert.Equal(new[] { "bin\\port.exe" }, RecompLauncherFile.WindowsPrograms(file.StartPrograms));
            Assert.Equal(new[] { "setup.exe" }, file.PreparePrograms);
            Assert.Equal("owner/port", file.Repository);

            Assert.Null(RecompLauncherFile.Parse("{\"format\":2,\"start\":{\"program\":\"a.exe\"}}"));
            Assert.Null(RecompLauncherFile.Parse("not json"));
        }

        [Fact]
        public void PlayArguments_LeaveOutThePlayersCopies_AndFillInPlaces()
        {
            using (var temp = new TempDirectory())
            {
                var dir = temp.CreateFolder("Port");
                var file = RecompLauncherFile.Parse(Manifest);

                // Set up with the port's own program (no recompdata): its data is in its own folder.
                Assert.Equal(new[] { "--play", "--data", dir }, file.PlayArguments(dir));
                // Set up the launcher's way.
                temp.CreateFolder(@"Port\recompdata");
                Assert.Equal(new[] { "--play", "--data", dir + @"\recompdata" }, file.PlayArguments(dir));
            }
        }

        [Fact]
        public void PlayEnvironment_KeepsAllowedNames_AndAddsTheLaunchersOwn_OnlyWithRecompdata()
        {
            using (var temp = new TempDirectory())
            {
                var dir = temp.CreateFolder("Port");
                var file = RecompLauncherFile.Parse(Manifest);
                var own = file.PlayEnvironment(dir).ToDictionary(v => v.Name, v => v.Value);
                Assert.Equal("1", own["PORT_PLAY"]);
                Assert.False(own.ContainsKey("RECOMPLAUNCHER"));
                Assert.False(own.ContainsKey(RecompLauncherFile.DataVariable));

                temp.CreateFolder(@"Port\recompdata");
                var env = file.PlayEnvironment(dir).ToDictionary(v => v.Name, v => v.Value);
                Assert.Equal("1", env["PORT_PLAY"]);
                Assert.Equal(dir + @"\game", env["PORT_ROOT"]);
                Assert.False(env.ContainsKey("PATH"));
                Assert.False(env.ContainsKey("RECOMPLAUNCHER_X"));
                Assert.False(env.ContainsKey("PORT_DISC"));
                Assert.False(env.ContainsKey("lower"));
                Assert.Equal("1", env["RECOMPLAUNCHER"]);
                Assert.Equal(dir + @"\recompdata", env[RecompLauncherFile.DataVariable]);
                Assert.Equal("desktop", env["RECOMPLAUNCHER_MODE"]);
            }
        }

        [Fact]
        public void Saves_FallBackToTheSavesFolders()
        {
            var file = RecompLauncherFile.Parse("{\"format\":1,\"start\":{\"program\":\"UltraCombo.exe\"}," +
                "\"folders\":{\"saves\":[{\"path\":\"{install}/saves\"}],\"logs\":[{\"path\":\"{install}\"}]}}");
            Assert.Equal(new[] { "{install}/saves" }, file.Saves);
            Assert.Equal("saves", file.ToEntry(@"C:\Games\KI", "KI").UserData.Saves);
        }

        [Fact]
        public void ToEntry_PlaysTheStartProgram_WithSetupDoneAndSaves()
        {
            using (var temp = new TempDirectory())
            {
                var dir = temp.Combine("Port");
                var exe = temp.WriteFile(@"Port\bin\port.exe");
                temp.WriteFile(@"Port\setup.exe");
                temp.WriteFile(@"Port\recomplauncher.json", Manifest, bom: false);
                temp.CreateFolder(@"Port\recompdata");

                var entry = RecompLauncherFile.Read(dir).ToEntry(dir, "Port-Folder");

                Assert.Equal("Port-Folder", entry.FolderName);
                Assert.Equal(@"bin\port.exe", entry.Play.File);
                Assert.Equal(RecompLauncherFile.JoinArguments(new[] { "--play", "--data", dir + @"\recompdata" }), entry.Play.Arguments);
                Assert.Null(entry.Others);
                // A setup program with arguments is offered only when it is the game's own program.
                var own = RecompLauncherFile.Parse(Manifest.Replace("\"program\":\"setup.exe\"", "\"program\":\"bin/port.exe\"")).ToEntry(dir, "Port-Folder");
                Assert.Equal(@"bin\port.exe", own.Others.Single().File);
                Assert.Equal("Setup", own.Others.Single().Name);
                Assert.Equal(@"recompdata\prepared;game\main.bin", entry.Setup.Built);
                Assert.True(entry.UserData.IsBuiltin);
                var saves = entry.UserData.SaveItems;
                Assert.Equal(@"recompdata\saves", saves[0]);
                Assert.Equal("settings.ini", saves[1]);
                Assert.EndsWith(@"\Port\saves", saves[2]);
                Assert.Equal(3, saves.Count);

                // Not prepared yet: setup pending; once both files are there, it isn't.
                var plan = ExecutablePlanner.Plan(dir, entry);
                Assert.Equal(exe, plan.Play.Path);
                Assert.True(ExecutablePlanner.IsSetupPending(dir, plan, entry.Setup));
                temp.WriteFile(@"Port\recompdata\prepared");
                Assert.True(ExecutablePlanner.IsSetupPending(dir, plan, entry.Setup));
                temp.WriteFile(@"Port\game\main.bin");
                Assert.False(ExecutablePlanner.IsSetupPending(dir, plan, entry.Setup));
            }
        }

        [Fact]
        public void Database_UsesTheFile_OnlyForAppsWithoutAnEntry()
        {
            using (var temp = new TempDirectory())
            {
                var dir = temp.Combine("Port");
                temp.WriteFile(@"Port\bin\port.exe");
                temp.WriteFile(@"Port\recomplauncher.json", Manifest, bom: false);
                temp.CreateFolder(@"Port\recompdata");
                var app = new QuiverApp { FolderName = "Port-Folder", InstallPath = dir };

                var none = new ExecutableDatabase(new List<ExecutableEntry>(), null);
                Assert.Equal(@"bin\port.exe", none.Find(app).Play.File);
                Assert.Equal(@"recompdata\prepared;game\main.bin", none.FindSetup(app).Built);
                Assert.NotNull(none.FindUserData(app));

                var ours = new ExecutableDatabase(new List<ExecutableEntry>
                {
                    new ExecutableEntry { FolderName = "Port-Folder", Reviewed = true, Play = new ExecutableTarget { File = "other.exe" } },
                }, null);
                Assert.Equal("other.exe", ours.Find(app).Play.File);
                // Any entry of ours keeps the port's file out (it could move the saves we know of).
                Assert.Null(ours.FindSetup(app));
                Assert.Null(ours.FindUserData(app));
                var savesOnly = new ExecutableDatabase(new List<ExecutableEntry>
                {
                    new ExecutableEntry { FolderName = "Port-Folder", Reviewed = true, UserData = new UserDataInfo { Portable = "none", AppData = "%APPDATA%\\Port" } },
                }, null);
                Assert.Null(savesOnly.Find(app));
                Assert.Equal("%APPDATA%\\Port", savesOnly.FindUserData(app).AppData);

                Assert.Null(none.Find(new QuiverApp { FolderName = "Port-Folder" }));
            }
        }

        [Fact]
        public void JoinArguments_QuotesOnlyWhatNeedsIt()
        {
            Assert.Equal("--play \"C:\\My Games\\x\" a", RecompLauncherFile.JoinArguments(new[] { "--play", @"C:\My Games\x", "a" }));
            Assert.Null(RecompLauncherFile.JoinArguments(new string[0]));
        }
    }
}
