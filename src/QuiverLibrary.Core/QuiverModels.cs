using System.Collections.Generic;
using System.Runtime.Serialization;

namespace QuiverLibrary.Core
{
    /// <summary>One entry of Quiver Launcher's <c>apps.json</c> (camelCase fields). Only the fields this extension uses.</summary>
    [DataContract]
    public class QuiverApp
    {
        [DataMember(Name = "name")]
        public string Name { get; set; }

        [DataMember(Name = "folderName")]
        public string FolderName { get; set; }

        [DataMember(Name = "installPath")]
        public string InstallPath { get; set; }

        [DataMember(Name = "appIconUrl")]
        public string AppIconUrl { get; set; }

        [DataMember(Name = "repository")]
        public string Repository { get; set; }

        [DataMember(Name = "project")]
        public string Project { get; set; }

        [DataMember(Name = "customDisplayName")]
        public string CustomDisplayName { get; set; }

        [DataMember(Name = "tags")]
        public List<string> Tags { get; set; }

        [DataMember(Name = "mods")]
        public QuiverMods Mods { get; set; }

        // Quiver Launcher 4 only (not in apps.json).

        /// <summary>Quiver Launcher 4's id of the app (catalog id, or <c>github:owner/repo</c>): what <c>--launch</c> takes.</summary>
        public string Id { get; set; }

        /// <summary>Quiver Launcher 4's catalog slug: its page in Quiver (<c>quiverlauncher://app/&lt;slug&gt;</c>) and on the website. Empty for custom apps.</summary>
        public string Slug { get; set; }

        /// <summary>Quiver Launcher 4's artwork for the app (cover, background...); null when it has none.</summary>
        public QuiverV4LibraryArt LibraryArt { get; set; }

        /// <summary>
        /// Not one of Quiver's apps: an app of the executables database's <c>standalone</c> entries, in the apps folder but
        /// unknown to Quiver, which this extension installs and updates itself (<see cref="Releases.StandaloneReleases"/>).
        /// </summary>
        public bool IsStandalone { get; set; }

        // Only for a game of a launcher that sets up several (Executables.ExecutableEntry.Games).

        /// <summary>Which of the launcher's games it is (<see cref="Executables.ExecutableEntry.Key"/>); null for every other app.</summary>
        public string GameKey { get; set; }

        /// <summary>The launcher's own <see cref="FolderName"/>; the game's is <see cref="GameFolderName"/>.</summary>
        public string LauncherFolderName { get; set; }

        /// <summary>What is in the app folder once the launcher has set up the game (<see cref="Executables.SetupInfo.Built"/>).</summary>
        public string GameBuilt { get; set; }

        /// <summary>A game inside another one, which is in Playnite too (<see cref="Executables.ExecutableEntry.GamesAreExtra"/>): "the launcher" is that game.</summary>
        public bool IsExtraGame { get; set; }

        /// <summary>The covers of the games on the app's catalog page, by slug (Quiver Launcher 4); null when it has none.</summary>
        public Dictionary<string, string> CatalogGameCovers { get; set; }

        /// <summary>No folder name has it, so a game's id is never taken for an app's.</summary>
        private const char GameSeparator = '|';

        /// <summary>The id of a launcher's game, in place of a folder name: <c>&lt;launcher's folder&gt;|&lt;key&gt;</c>.</summary>
        public static string GameFolderName(string launcherFolderName, string key) => launcherFolderName + GameSeparator + key;

        /// <summary>The launcher's folder name in a game's id; null when <paramref name="folderName"/> is an app's.</summary>
        public static string LauncherOf(string folderName)
        {
            var at = folderName?.IndexOf(GameSeparator) ?? -1;
            return at > 0 ? folderName.Substring(0, at) : null;
        }
    }

    [DataContract]
    public class QuiverMods
    {
        [DataMember(Name = "sources")]
        public List<QuiverModSource> Sources { get; set; }
    }

    [DataContract]
    public class QuiverModSource
    {
        [DataMember(Name = "provider")]
        public string Provider { get; set; }

        [DataMember(Name = "sourceUrl")]
        public string SourceUrl { get; set; }
    }

    [DataContract]
    public class QuiverAppList
    {
        [DataMember(Name = "apps")]
        public List<QuiverApp> Apps { get; set; }
    }

    /// <summary>Quiver's own <c>settings.json</c> (PascalCase fields). Only the fields this extension uses.</summary>
    [DataContract]
    public class QuiverSettingsFile
    {
        [DataMember(Name = "AppsPath")]
        public string AppsPath { get; set; }
    }

    /// <summary>
    /// <c>windows-installer.json</c>, written by Quiver for apps installed through an
    /// MSI/EXE installer (<c>WindowsInstallerReceipt</c> record in Quiver's source).
    /// </summary>
    [DataContract]
    public class WindowsInstallerReceipt
    {
        [DataMember(Name = "Phase")]
        public string Phase { get; set; }

        [DataMember(Name = "ReleaseTag")]
        public string ReleaseTag { get; set; }

        [DataMember(Name = "ExecutablePath")]
        public string ExecutablePath { get; set; }
    }

    /// <summary>Install state of one Quiver app as found on disk.</summary>
    public class QuiverAppState
    {
        public QuiverApp App { get; set; }
        public string InstallDirectory { get; set; }
        /// <summary>Installed and ready to play: installed in Quiver and, when one is set, with its ready tag (<see cref="QuiverLibraryData.ReadyTag"/>).</summary>
        public bool IsInstalled { get; set; }

        /// <summary>Installed in Quiver, whatever its tags: for waiting on Quiver to install or uninstall it.</summary>
        public bool InstalledInQuiver { get; set; }

        /// <summary>Installed in Quiver but without the ready tag, so not installed in Playnite.</summary>
        public bool AwaitingReadyTag => InstalledInQuiver && !IsInstalled;

        public string Version { get; set; }

        // Quiver Launcher 4 only.

        /// <summary>What identifies the installed download beyond its version (its SHA-256), for <see cref="QuiverSetupUpdates"/>.</summary>
        public string Build { get; set; }

        /// <summary>The programs Quiver starts: an absolute path, or file name patterns (see <see cref="QuiverLibraryData.ResolveExecutable(string, IList{string})"/>).</summary>
        public List<string> QuiverPrograms { get; set; }

        /// <summary>When Quiver last started it (local time).</summary>
        public System.DateTime? LastPlayed { get; set; }

        /// <summary>Seconds played in the sessions Quiver started.</summary>
        public ulong PlayTime { get; set; }
    }
}
