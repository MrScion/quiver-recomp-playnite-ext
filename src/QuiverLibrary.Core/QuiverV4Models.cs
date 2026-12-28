using System.Collections.Generic;
using System.Runtime.Serialization;

namespace QuiverLibrary.Core
{
    // Quiver Launcher 4 keeps its state in JSON files of its data folder, written by its page
    // (apps/launcher/src/store.tsx, types LibraryItem, Install and CatalogEntry) through the
    // read_state / write_state commands (src-tauri/src/lib.rs). Only the fields this extension uses.

    /// <summary>One item of <c>library.json</c> (a JSON array): an app the player added.</summary>
    [DataContract]
    public class QuiverV4LibraryItem
    {
        /// <summary>The catalog entry's id; <c>github:owner/repo</c> (or <c>gitlab:…</c>) for a custom app, <c>local:…</c> for a local one.</summary>
        [DataMember(Name = "id")]
        public string Id { get; set; }

        [DataMember(Name = "slug")]
        public string Slug { get; set; }

        [DataMember(Name = "custom")]
        public QuiverV4CustomApp Custom { get; set; }

        [DataMember(Name = "art")]
        public QuiverV4GameArt Art { get; set; }

        [DataMember(Name = "overrides")]
        public QuiverV4Overrides Overrides { get; set; }

        /// <summary>Removed here, kept until the removal reaches the player's account.</summary>
        [DataMember(Name = "removed")]
        public bool? Removed { get; set; }
    }

    /// <summary>A repository the catalog doesn't list, added by the player.</summary>
    [DataContract]
    public class QuiverV4CustomApp
    {
        [DataMember(Name = "name")]
        public string Name { get; set; }

        [DataMember(Name = "provider")]
        public string Provider { get; set; }

        /// <summary><c>owner/repo</c>.</summary>
        [DataMember(Name = "repository")]
        public string Repository { get; set; }
    }

    /// <summary>Artwork the player matched to an app they added.</summary>
    [DataContract]
    public class QuiverV4GameArt
    {
        [DataMember(Name = "artwork")]
        public string Artwork { get; set; }

        [DataMember(Name = "libraryArt")]
        public QuiverV4LibraryArt LibraryArt { get; set; }
    }

    /// <summary>The player's own name, tags and pictures for an app.</summary>
    [DataContract]
    public class QuiverV4Overrides
    {
        [DataMember(Name = "name")]
        public string Name { get; set; }

        [DataMember(Name = "tags")]
        public List<string> Tags { get; set; }

        [DataMember(Name = "pictures")]
        public QuiverV4Pictures Pictures { get; set; }
    }

    [DataContract]
    public class QuiverV4Pictures
    {
        [DataMember(Name = "icon")]
        public string Icon { get; set; }
    }

    /// <summary>SteamGridDB-style artwork: vertical capsule, wide header, hero background and logo.</summary>
    [DataContract]
    public class QuiverV4LibraryArt
    {
        [DataMember(Name = "capsule")]
        public string Capsule { get; set; }

        [DataMember(Name = "header")]
        public string Header { get; set; }

        [DataMember(Name = "hero")]
        public string Hero { get; set; }

        [DataMember(Name = "logo")]
        public string Logo { get; set; }
    }

    /// <summary>One value of <c>installs.json</c> (an object keyed by the app's id): an installed app.</summary>
    [DataContract]
    public class QuiverV4Install
    {
        /// <summary>
        /// The app's folder when it isn't <c>&lt;apps folder&gt;\[group\]folder</c>: installs brought over from Quiver
        /// Launcher 3 (which keep their folder) and folders the player chose.
        /// </summary>
        [DataMember(Name = "dir")]
        public string Dir { get; set; }

        /// <summary>The console folder it is in inside the apps folder ("N64").</summary>
        [DataMember(Name = "group")]
        public string Group { get; set; }

        [DataMember(Name = "folder")]
        public string Folder { get; set; }

        [DataMember(Name = "version")]
        public string Version { get; set; }

        [DataMember(Name = "releaseId")]
        public string ReleaseId { get; set; }

        /// <summary><c>sha256:&lt;hex&gt;</c> of the installed download, when it had one.</summary>
        [DataMember(Name = "checksum")]
        public string Checksum { get; set; }

        /// <summary>Patterns of the programs Quiver starts (file names, or paths relative to the app folder).</summary>
        [DataMember(Name = "executables")]
        public List<string> Executables { get; set; }

        /// <summary>
        /// A program the player picked, or the one a Windows installer installed: absolute, or relative like
        /// <see cref="Dir"/> (see <see cref="QuiverV4Paths"/>).
        /// </summary>
        [DataMember(Name = "program")]
        public string Program { get; set; }

        /// <summary>The game's launch options in Quiver (4.2 and later).</summary>
        [DataMember(Name = "launch")]
        public QuiverV4Launch Launch { get; set; }

        /// <summary>Milliseconds since 1970 (UTC) when Quiver last started it.</summary>
        [DataMember(Name = "lastPlayed")]
        public double? LastPlayed { get; set; }

        /// <summary>Seconds played in the sessions Quiver started.</summary>
        [DataMember(Name = "playTime")]
        public double? PlayTime { get; set; }
    }

    /// <summary><c>launch</c> of an install: how Quiver starts the game.</summary>
    [DataContract]
    public class QuiverV4Launch
    {
        /// <summary>
        /// The programs picked for the game: relative to the app's folder (<c>"Play_Buffy.bat"</c>), or, with an explicit
        /// prefix (<c>"./Apps/…"</c>), to the portable copy's folder.
        /// </summary>
        [DataMember(Name = "programs")]
        public List<string> Programs { get; set; }
    }

    /// <summary>One value of <c>catalog.json</c> (an object keyed by the app's id): the catalog's data for a library app.</summary>
    [DataContract]
    public class QuiverV4CatalogEntry
    {
        [DataMember(Name = "id")]
        public string Id { get; set; }

        [DataMember(Name = "slug")]
        public string Slug { get; set; }

        [DataMember(Name = "name")]
        public string Name { get; set; }

        [DataMember(Name = "projectName")]
        public string ProjectName { get; set; }

        [DataMember(Name = "artwork")]
        public string Artwork { get; set; }

        [DataMember(Name = "libraryArt")]
        public QuiverV4LibraryArt LibraryArt { get; set; }

        [DataMember(Name = "tags")]
        public List<string> Tags { get; set; }

        [DataMember(Name = "launcher")]
        public QuiverV4InstallSettings Launcher { get; set; }

        /// <summary>The games the app is for (a launcher or collection has several).</summary>
        [DataMember(Name = "games")]
        public List<QuiverV4CatalogGame> Games { get; set; }
    }

    [DataContract]
    public class QuiverV4CatalogGame
    {
        [DataMember(Name = "slug")]
        public string Slug { get; set; }

        /// <summary>Its cover (vertical capsule).</summary>
        [DataMember(Name = "art")]
        public string Art { get; set; }
    }

    [DataContract]
    public class QuiverV4InstallSettings
    {
        /// <summary>The app's folder name in the apps folder (the same as Quiver Launcher 3's for catalog apps).</summary>
        [DataMember(Name = "folderName")]
        public string FolderName { get; set; }
    }

    /// <summary><c>apps-folder.json</c>: the apps folder the player picked (absolute, or relative: see <see cref="QuiverV4Paths"/>).</summary>
    [DataContract]
    public class QuiverV4AppsFolder
    {
        [DataMember(Name = "path")]
        public string Path { get; set; }
    }
}
