using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;

namespace QuiverLibrary.Core.Executables
{
    /// <summary>
    /// <c>executables.json</c> (shipped with the extension) and <c>executables.local.json</c>
    /// (in the extension's data folder): which program of an app starts the game and which
    /// other programs it brings (setup tools, alternative renderers, ...).
    /// </summary>
    [DataContract]
    public class ExecutableDatabaseFile
    {
        [DataMember(Name = "apps", Order = 1)]
        public List<ExecutableEntry> Apps { get; set; }
    }

    [DataContract]
    public class ExecutableEntry
    {
        /// <summary>Only to make the file readable; never used to match an app.</summary>
        [DataMember(Name = "name", Order = 1, EmitDefaultValue = false)]
        public string Name { get; set; }

        /// <summary>Quiver's <c>repository</c> ("owner/repo"); matches every app of that repository.</summary>
        [DataMember(Name = "repository", Order = 2, EmitDefaultValue = false)]
        public string Repository { get; set; }

        /// <summary>Quiver's <c>folderName</c>; when set, the entry matches that app only.</summary>
        [DataMember(Name = "folderName", Order = 3, EmitDefaultValue = false)]
        public string FolderName { get; set; }

        /// <summary>The program that starts the game directly (Playnite's play action).</summary>
        [DataMember(Name = "play", Order = 4, EmitDefaultValue = false)]
        public ExecutableTarget Play { get; set; }

        /// <summary>Offered as Playnite's other (non-play) actions of the game.</summary>
        [DataMember(Name = "others", Order = 5, EmitDefaultValue = false)]
        public List<ExecutableTarget> Others { get; set; }

        /// <summary>
        /// Local file only: false for the entries written automatically, which are refreshed on
        /// every library update and not used to launch anything; true once checked by hand.
        /// </summary>
        [DataMember(Name = "reviewed", Order = 6)]
        public bool Reviewed { get; set; }

        /// <summary>Where the information comes from (README, release notes, ...).</summary>
        [DataMember(Name = "source", Order = 7, EmitDefaultValue = false)]
        public string Source { get; set; }

        /// <summary>Where the app keeps its saves and settings, and how it is made portable.</summary>
        [DataMember(Name = "userData", Order = 8, EmitDefaultValue = false)]
        public UserDataInfo UserData { get; set; }

        /// <summary>Whether the app has achievements or trophies, and where it keeps them.</summary>
        [DataMember(Name = "achievements", Order = 9, EmitDefaultValue = false)]
        public AchievementsInfo Achievements { get; set; }

        /// <summary>How the app gets its game: what an update from Quiver leaves to be done by hand.</summary>
        [DataMember(Name = "setup", Order = 10, EmitDefaultValue = false)]
        public SetupInfo Setup { get; set; }

        /// <summary>How the game's full screen and internal resolution are set (the common display settings).</summary>
        [DataMember(Name = "display", Order = 11, EmitDefaultValue = false)]
        public DisplayInfo Display { get; set; }

        /// <summary>False for an entry that only describes <see cref="UserData"/>: its programs are chosen automatically.</summary>
        /// <summary>
        /// More ways to play the same app, each with its <see cref="ExecutableTarget.Name"/>: with them, Playnite asks which one
        /// when the game starts (Resident Evil Outbreak: File #1 and File #2 in one launcher). <see cref="Play"/> still marks
        /// the game for everything else (setup, saves, display).
        /// </summary>
        [DataMember(Name = "playChoices", Order = 12, EmitDefaultValue = false)]
        public List<ExecutableTarget> PlayChoices { get; set; }

        /// <summary>
        /// An app that is not in Quiver Launcher: the extension imports it on its own from the apps folder
        /// (<see cref="FolderName"/> there) and installs and updates it from <see cref="Repository"/>'s GitHub releases.
        /// </summary>
        [DataMember(Name = "standalone", Order = 13, EmitDefaultValue = false)]
        public StandaloneInfo Standalone { get; set; }

        /// <summary>
        /// The games of a launcher that sets up several, when each can be started without it: every one that is set up
        /// (its <see cref="SetupInfo.Built"/>, inside the app folder) is a game of its own in Playnite, instead of the
        /// launcher (<see cref="QuiverLibraryData.GamesOf"/>). They have the fields of an app's entry, and <see cref="Key"/>;
        /// folder name and repository are the launcher's. With none set up there, the launcher is imported as usual.
        /// </summary>
        [DataMember(Name = "games", Order = 14, EmitDefaultValue = false)]
        public List<ExecutableEntry> Games { get; set; }

        /// <summary>An item of <see cref="Games"/>: what tells it apart in the launcher; part of its id in Playnite, so never changed.</summary>
        [DataMember(Name = "key", Order = 15, EmitDefaultValue = false)]
        public string Key { get; set; }

        /// <summary>An item of <see cref="Games"/>: its slug among the games of the app's catalog page, for its cover.</summary>
        [DataMember(Name = "catalogGame", Order = 16, EmitDefaultValue = false)]
        public string CatalogGame { get; set; }

        /// <summary>
        /// <see cref="Games"/> are more games inside the app's own one (F-Zero AX in F-Zero GX), not the games of a launcher:
        /// the app stays in Playnite as it is, and the ones that are set up are added next to it.
        /// </summary>
        [DataMember(Name = "gamesAreExtra", Order = 17, EmitDefaultValue = false)]
        public bool GamesAreExtra { get; set; }

        /// <summary>
        /// <see cref="Games"/> as entries that can be matched to an app: with the launcher's folder name, repository and
        /// reviewed mark. Only items with a key, a name, a play program and a <see cref="SetupInfo.Built"/>.
        /// </summary>
        public List<ExecutableEntry> GameEntries()
        {
            var entries = new List<ExecutableEntry>();
            foreach (var game in Games ?? new List<ExecutableEntry>())
            {
                if (string.IsNullOrWhiteSpace(game?.Key) || string.IsNullOrWhiteSpace(game.Name) || game.Play == null ||
                    string.IsNullOrWhiteSpace(game.Setup?.Built))
                {
                    continue;
                }

                var entry = (ExecutableEntry)game.MemberwiseClone();
                entry.FolderName = FolderName;
                entry.Repository = Repository;
                entry.Reviewed = Reviewed;
                entry.Games = null;
                entry.GamesAreExtra = GamesAreExtra;
                entries.Add(entry);
            }

            return entries;
        }

        public bool HasLaunchInfo => Play != null || (Others != null && Others.Count > 0);

        public bool IsStandalone => Standalone != null && !string.IsNullOrWhiteSpace(FolderName);
    }

    /// <summary>An app outside Quiver Launcher (<see cref="ExecutableEntry.Standalone"/>).</summary>
    [DataContract]
    public class StandaloneInfo
    {
        /// <summary>The project's name, shown after the game's name when another app has the same name (as Quiver's projects).</summary>
        [DataMember(Name = "project", Order = 1, EmitDefaultValue = false)]
        public string Project { get; set; }

        /// <summary>
        /// The release file to install, as a file name pattern (<c>*</c> and <c>?</c>), for example <c>*-windows.zip</c>.
        /// Only zip files are installed; empty: no install or update from GitHub.
        /// </summary>
        [DataMember(Name = "asset", Order = 2, EmitDefaultValue = false)]
        public string Asset { get; set; }

        [DataMember(Name = "notes", Order = 3, EmitDefaultValue = false)]
        public string Notes { get; set; }
    }

    /// <summary>
    /// How the display settings reach a game (<see cref="DisplayPlanner"/>): command-line options added to the play
    /// program's arguments and/or <c>key = value</c> lines written to one of its settings files before it starts.
    /// <c>{Scale}</c> in them is the internal resolution scale: the chosen height divided by <see cref="NativeHeight"/>.
    /// </summary>
    [DataContract]
    public class DisplayInfo
    {
        /// <summary>The game's own render height (720 for most Xbox 360 games); needed for the resolution.</summary>
        [DataMember(Name = "nativeHeight", Order = 1, EmitDefaultValue = false)]
        public int NativeHeight { get; set; }

        /// <summary>The scale is a whole number (ReXGlue's <c>draw_resolution_scale</c>): rounded, halves up.</summary>
        [DataMember(Name = "integerScale", Order = 2, EmitDefaultValue = false)]
        public bool IntegerScale { get; set; }

        /// <summary>Largest scale the game accepts; 0 = no limit.</summary>
        [DataMember(Name = "maxScale", Order = 3, EmitDefaultValue = false)]
        public double MaxScale { get; set; }

        /// <summary>Command-line options for full screen. An option already in the arguments (<c>--name=</c>) is replaced.</summary>
        [DataMember(Name = "fullscreenArguments", Order = 4, EmitDefaultValue = false)]
        public string FullscreenArguments { get; set; }

        /// <summary>Command-line options for the resolution, with <c>{Scale}</c>.</summary>
        [DataMember(Name = "scaleArguments", Order = 5, EmitDefaultValue = false)]
        public string ScaleArguments { get; set; }

        /// <summary>
        /// Settings file the lines below are written to: relative to the play program's folder, or with
        /// <c>{AppDir}</c>/<c>{ExeDir}</c>/environment variables. Only existing <c>key =</c> lines are replaced.
        /// </summary>
        [DataMember(Name = "configFile", Order = 6, EmitDefaultValue = false)]
        public string ConfigFile { get; set; }

        /// <summary><c>key = value</c> lines for full screen, separated by <c>;</c>.</summary>
        [DataMember(Name = "fullscreenConfig", Order = 7, EmitDefaultValue = false)]
        public string FullscreenConfig { get; set; }

        /// <summary><c>key = value</c> lines for the resolution, with <c>{Scale}</c>, separated by <c>;</c>.</summary>
        [DataMember(Name = "scaleConfig", Order = 8, EmitDefaultValue = false)]
        public string ScaleConfig { get; set; }

        /// <summary>How the game already behaves or why something is missing (documentation only).</summary>
        [DataMember(Name = "notes", Order = 9, EmitDefaultValue = false)]
        public string Notes { get; set; }

        public bool SupportsFullscreen => !string.IsNullOrWhiteSpace(FullscreenArguments) || !string.IsNullOrWhiteSpace(FullscreenConfig);

        public bool SupportsResolution => NativeHeight > 0 &&
                                          (!string.IsNullOrWhiteSpace(ScaleArguments) || !string.IsNullOrWhiteSpace(ScaleConfig));
    }

    [DataContract]
    public class UserDataInfo
    {
        /// <summary>The app already keeps its data in its own folder.</summary>
        public const string Builtin = "builtin";

        /// <summary>The app can't be made portable.</summary>
        public const string None = "none";

        /// <summary>The usual marker file, created next to the play program.</summary>
        public const string DefaultMarker = "portable.txt";

        /// <summary>
        /// <see cref="Builtin"/>, <see cref="None"/>, or the name of the marker file that makes the
        /// app portable when it sits next to its play program.
        /// </summary>
        [DataMember(Name = "portable", Order = 1)]
        public string Portable { get; set; }

        /// <summary>Data folder when not portable; may contain environment variables (<c>%LOCALAPPDATA%</c>).</summary>
        [DataMember(Name = "appData", Order = 2, EmitDefaultValue = false)]
        public string AppData { get; set; }

        /// <summary>Data folder when portable, relative to the app folder ("" = the app folder itself).</summary>
        [DataMember(Name = "local", Order = 3, EmitDefaultValue = false)]
        public string Local { get; set; }

        /// <summary>
        /// Saves inside both data folders: a folder, a file or a pattern (<c>*.sav</c>), several separated
        /// by <c>;</c>; empty when the saves are the data folder itself.
        /// </summary>
        [DataMember(Name = "saves", Order = 4, EmitDefaultValue = false)]
        public string Saves { get; set; }

        /// <summary><see cref="Saves"/> split; a single empty item for none.</summary>
        public List<string> SaveItems
        {
            get
            {
                var items = (Saves ?? string.Empty).Split(';').Select(s => s.Trim()).Where(s => s.Length > 0).ToList();
                return items.Count > 0 ? items : new List<string> { string.Empty };
            }
        }

        public bool IsBuiltin => string.Equals(Portable, Builtin, System.StringComparison.OrdinalIgnoreCase);

        public bool IsUnsupported => string.Equals(Portable, None, System.StringComparison.OrdinalIgnoreCase);

        /// <summary>The marker file name, or null for <see cref="Builtin"/> and <see cref="None"/>.</summary>
        public string Marker => IsBuiltin || IsUnsupported ? null : (string.IsNullOrWhiteSpace(Portable) ? DefaultMarker : Portable);
    }

    [DataContract]
    public class SetupInfo
    {
        /// <summary>
        /// Quiver's download is an installer that builds or installs the game into another folder
        /// (one the player chooses, usually <c>game\</c> inside the app). An update from Quiver only
        /// replaces the installer: the installed game stays as it was until the installer runs again.
        /// </summary>
        public const string Installer = "installer";

        /// <summary>
        /// Quiver's download is a launcher that builds the game in the app folder from the player's
        /// disc. After an update from Quiver the launcher may have to build the game again.
        /// </summary>
        public const string Builder = "builder";

        /// <summary><see cref="Installer"/> or <see cref="Builder"/>; apps without it are ready to play as downloaded.</summary>
        [DataMember(Name = "kind", Order = 1)]
        public string Kind { get; set; }

        /// <summary>
        /// Unattended install from the command line, when the installer has one. <see cref="ExecutableTarget.File"/>
        /// is relative to the app folder; besides the usual variables the arguments name what the player has to
        /// supply: <c>{Image}</c> (disc image), <c>{InstallDir}</c> (where the game goes) and others told in <see cref="Notes"/>.
        /// </summary>
        [DataMember(Name = "install", Order = 2, EmitDefaultValue = false)]
        public ExecutableTarget Install { get; set; }

        /// <summary>
        /// Updating an installed game after Quiver downloads a new installer, from the command line.
        /// <c>{GameDir}</c> is the folder of the installed game's play program. Null when the installer has no
        /// such command (or it is not known): then it runs again with its window.
        /// </summary>
        [DataMember(Name = "update", Order = 3, EmitDefaultValue = false)]
        public ExecutableTarget Update { get; set; }

        /// <summary>What else to know to install or update it (what it asks for, known problems).</summary>
        [DataMember(Name = "notes", Order = 4, EmitDefaultValue = false)]
        public string Notes { get; set; }

        /// <summary>
        /// A file the installer leaves in the installed game's folder, as a path relative to that folder
        /// (<c>xcx-install.json</c>, <c>data\install.json</c>): looked for in the app folder and its subfolders to
        /// find <c>{GameDir}</c>. Without it, <c>{GameDir}</c> is the play program's folder.
        /// </summary>
        [DataMember(Name = "installMarker", Order = 5, EmitDefaultValue = false)]
        public string InstallMarker { get; set; }

        /// <summary>
        /// Where the installer puts the game unless the player chooses another folder (environment variables allowed):
        /// a game left there is outside the app folder, so uninstalling the app in Quiver doesn't remove it.
        /// </summary>
        [DataMember(Name = "defaultInstallDir", Order = 7, EmitDefaultValue = false)]
        public string DefaultInstallDir { get; set; }

        /// <summary>Why <see cref="Update"/> can't be run as it is (it stays documented): the player updates by hand.</summary>
        [DataMember(Name = "updateProblem", Order = 6, EmitDefaultValue = false)]
        public string UpdateProblem { get; set; }

        /// <summary>
        /// A file or folder, relative to the app folder (wildcards allowed as in <see cref="ExecutableTarget.File"/>),
        /// that only exists once the game is built or set up: for apps whose play program is there from the
        /// download (a launcher that falls back to its window, a prebuilt exe that needs the unpacked disc).
        /// Kind is optional: an app set up once and not again after updates leaves it out.
        /// </summary>
        [DataMember(Name = "built", Order = 8, EmitDefaultValue = false)]
        public string Built { get; set; }

        public bool IsInstaller => string.Equals(Kind, Installer, System.StringComparison.OrdinalIgnoreCase);

        public bool IsBuilder => string.Equals(Kind, Builder, System.StringComparison.OrdinalIgnoreCase);
    }

    [DataContract]
    public class AchievementsInfo
    {
        /// <summary>The ReXGlue runtime's own achievements (Xbox 360 recompilations).</summary>
        public const string ReXGlue = "rexglue";

        /// <summary>Unlocked on the player's RetroAchievements account (rcheevos built in).</summary>
        public const string RetroAchievements = "retroachievements";

        /// <summary>PS4 trophies (<c>sceNpTrophy</c>).</summary>
        public const string Ps4Trophy = "ps4trophy";

        /// <summary>The app's own achievement system.</summary>
        public const string Custom = "custom";

        /// <summary>Checked: the app has no achievements.</summary>
        public const string None = "none";

        /// <summary><see cref="ReXGlue"/>, <see cref="RetroAchievements"/>, <see cref="Ps4Trophy"/>, <see cref="Custom"/> or <see cref="None"/>.</summary>
        [DataMember(Name = "kind", Order = 1)]
        public string Kind { get; set; }

        /// <summary>
        /// File with the unlocked achievements, relative to the app folder; may contain environment
        /// variables (<c>%APPDATA%</c>). Several places are separated by <c>;</c>, the one in use
        /// first (portable before AppData). Empty while unknown.
        /// </summary>
        [DataMember(Name = "file", Order = 2, EmitDefaultValue = false)]
        public string File { get; set; }

        /// <summary>
        /// The game's id on retroachievements.org (<c>/game/&lt;id&gt;</c>) for <see cref="RetroAchievements"/>;
        /// 0 while unknown.
        /// </summary>
        [DataMember(Name = "retroAchievementsId", Order = 3, EmitDefaultValue = false)]
        public int RetroAchievementsId { get; set; }
    }

    [DataContract]
    public class ExecutableTarget
    {
        /// <summary>Action name; ignored for <see cref="ExecutableEntry.Play"/>.</summary>
        [DataMember(Name = "name", Order = 1, EmitDefaultValue = false)]
        public string Name { get; set; }

        /// <summary>
        /// Path relative to the app folder. The file name and the folder names may contain
        /// <c>*</c>/<c>?</c>; with several matches the highest version wins ("App-0.1.60.exe" over
        /// "App-0.1.57.exe", <c>versions\0.3.0</c> over <c>versions\0.2.0</c>).
        /// </summary>
        [DataMember(Name = "file", Order = 2)]
        public string File { get; set; }

        /// <summary>
        /// May contain environment variables (<c>%LOCALAPPDATA%</c>) and <c>{AppDir}</c>/<c>{ExeDir}</c>
        /// (see <see cref="ExecutablePlanner.ExpandVariables"/>).
        /// </summary>
        [DataMember(Name = "arguments", Order = 3, EmitDefaultValue = false)]
        public string Arguments { get; set; }

        /// <summary>
        /// <see cref="File"/> is a file name looked for in the app folder and all its subfolders,
        /// the shallowest match winning: for apps whose installer lets the player choose where the game
        /// goes. A play program set this way never falls back to the automatic choice (that would
        /// be the installer).
        /// </summary>
        [DataMember(Name = "searchSubfolders", Order = 4, EmitDefaultValue = false)]
        public bool SearchSubfolders { get; set; }

        /// <summary>
        /// The game sits where its installer put it, not in the app folder as Quiver unpacked it:
        /// <see cref="SearchSubfolders"/>, or <see cref="File"/> in the shared games folder
        /// (<see cref="ExecutablePlanner.GamesDirVariable"/>): the "local" user data folder is relative
        /// to the play program's folder.
        /// </summary>
        public bool IsInstalledGame
        {
            get
            {
                return SearchSubfolders || (File != null &&
                    File.TrimStart().StartsWith(ExecutablePlanner.GamesDirVariable, System.StringComparison.OrdinalIgnoreCase));
            }
        }

        /// <summary>
        /// Environment variables the program needs (what its own launcher sets), values expanded like
        /// <see cref="Arguments"/>. Play program only: Playnite's other actions can't set them.
        /// </summary>
        [DataMember(Name = "environment", Order = 5, EmitDefaultValue = false)]
        public List<EnvironmentVariable> Environment { get; set; }

        /// <summary>
        /// A console program that opens the game window itself: started without a console window, as its
        /// own launcher does (only for the play program, which this extension starts).
        /// </summary>
        [DataMember(Name = "hideConsole", Order = 6, EmitDefaultValue = false)]
        public bool HideConsole { get; set; }

        /// <summary>
        /// Play program only: the program actually started, relative to the folder of <see cref="File"/>
        /// (wildcards allowed), for games whose launcher can be skipped by starting the engine directly
        /// with the launcher's arguments. <see cref="File"/> still marks where the game is (<c>{ExeDir}</c>,
        /// working folder, saves, setup); when this program isn't there, <see cref="File"/> is started
        /// as is, without <see cref="Arguments"/>, <see cref="Environment"/> or <see cref="Borderless"/>.
        /// </summary>
        [DataMember(Name = "launch", Order = 7, EmitDefaultValue = false)]
        public string Launch { get; set; }

        /// <summary>
        /// Play program only: once the game window appears, it loses its borders and covers its whole
        /// monitor, for games whose own full screen option doesn't work.
        /// </summary>
        [DataMember(Name = "borderless", Order = 8, EmitDefaultValue = false)]
        public bool Borderless { get; set; }

        /// <summary>
        /// Values written into the program's JSON settings file just before it starts (a launcher that remembers which game
        /// to open). Only top-level string values; the rest of the file is kept as it is.
        /// </summary>
        [DataMember(Name = "jsonSettings", Order = 9, EmitDefaultValue = false)]
        public List<JsonSetting> JsonSettings { get; set; }
    }

    [DataContract]
    public class JsonSetting
    {
        /// <summary>The JSON file, relative to the app folder.</summary>
        [DataMember(Name = "file", Order = 1)]
        public string File { get; set; }

        [DataMember(Name = "key", Order = 2)]
        public string Key { get; set; }

        [DataMember(Name = "value", Order = 3)]
        public string Value { get; set; }
    }

    [DataContract]
    public class EnvironmentVariable
    {
        [DataMember(Name = "name", Order = 1)]
        public string Name { get; set; }

        [DataMember(Name = "value", Order = 2)]
        public string Value { get; set; }
    }

    /// <summary>A resolved program of an installed app.</summary>
    public class LaunchTarget
    {
        public string Name { get; set; }

        /// <summary>Absolute path.</summary>
        public string Path { get; set; }

        public string Arguments { get; set; }

        /// <summary>Expanded environment variables to set; empty when the program needs none.</summary>
        public Dictionary<string, string> Environment { get; set; } = new Dictionary<string, string>(System.StringComparer.OrdinalIgnoreCase);

        /// <summary>See <see cref="ExecutableTarget.HideConsole"/>.</summary>
        public bool HideConsole { get; set; }

        /// <summary>
        /// The program to start when it isn't <see cref="Path"/> (<see cref="ExecutableTarget.Launch"/>);
        /// null otherwise. <see cref="Path"/> stays the game's program for everything else.
        /// </summary>
        public string Program { get; set; }

        /// <summary>See <see cref="ExecutableTarget.Borderless"/>.</summary>
        public bool Borderless { get; set; }

        /// <summary>See <see cref="ExecutableTarget.JsonSettings"/>, with absolute file paths.</summary>
        public List<JsonSetting> JsonSettings { get; set; } = new List<JsonSetting>();

        /// <summary>The file to start: <see cref="Program"/> or <see cref="Path"/>.</summary>
        public string StartPath => Program ?? Path;
    }

    public class ExecutablePlan
    {
        /// <summary>Null when the game's program can't be decided.</summary>
        public LaunchTarget Play { get; set; }

        public List<LaunchTarget> Others { get; set; } = new List<LaunchTarget>();

        /// <summary>See <see cref="ExecutableEntry.PlayChoices"/>: the ones found; empty when there are none or the player chose a program.</summary>
        public List<LaunchTarget> PlayChoices { get; set; } = new List<LaunchTarget>();

        /// <summary>
        /// The database entry names a play program that isn't there yet: the game still has to be
        /// built or installed by its launcher or installer. False when the player chose a program.
        /// </summary>
        public bool PlayMissing { get; set; }
    }
}
