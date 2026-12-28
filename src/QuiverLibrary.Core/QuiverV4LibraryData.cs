using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace QuiverLibrary.Core
{
    /// <summary>
    /// Quiver Launcher 4's library, read from its data folder (version 4.0.0, apps/launcher/src/store.tsx):
    /// <c>library.json</c> (the apps the player added), <c>catalog.json</c> (the catalog's data for them: name,
    /// tags, artwork, folder name) and <c>installs.json</c> (the installed ones: folder, version, programs, last
    /// played). An app is installed when it's in <c>installs.json</c>, which Quiver writes once an install is done,
    /// and its folder is there.
    /// <para>
    /// Every app keeps the folder name it had in Quiver Launcher 3 (installs brought over keep their folder, and the
    /// catalog's <c>launcher.folderName</c> is version 3's), which is this extension's id of the game in Playnite.
    /// A Quiver Launcher 3 library left from before (<see cref="LegacyDataRoot"/>) fills in what version 4's files
    /// don't say: the GitHub repository and mod sites of catalog apps.
    /// </para>
    /// </summary>
    public class QuiverV4LibraryData : QuiverLibraryData
    {
        public const string LibraryFileName = "library.json";
        public const string InstallsFileName = "installs.json";
        public const string CatalogFileName = "catalog.json";
        public const string AppsFolderFileName = "apps-folder.json";
        public const string DefaultAppsFolderName = "apps";

        private Dictionary<string, QuiverV4Install> _installs;

        public QuiverV4LibraryData(string dataRoot, string legacyDataRoot = null) : base(dataRoot)
        {
            LegacyDataRoot = legacyDataRoot;
        }

        public string LegacyDataRoot { get; }

        public override bool IsV4 => true;

        public string LibraryPath => Path.Combine(DataRoot, LibraryFileName);

        public string InstallsPath => Path.Combine(DataRoot, InstallsFileName);

        public override string LibraryFilePath => LibraryPath;

        public override bool HasLibraryFile => File.Exists(LibraryPath);

        /// <summary>The portable copy's folder, which relative paths in Quiver's files start from (null if not portable).</summary>
        public string PortableRoot => QuiverV4Paths.PortableRoot(DataRoot);

        /// <summary><c>apps-folder.json</c>'s folder (relative to the portable copy's folder, or the data folder), or <c>apps</c> in the data folder.</summary>
        public override string AppsFolder
        {
            get
            {
                if (QuiverJson.TryReadFile<QuiverV4AppsFolder>(Path.Combine(DataRoot, AppsFolderFileName), out var saved))
                {
                    var path = QuiverV4Paths.Resolve(saved.Path, QuiverV4Paths.BaseFor(DataRoot));
                    if (path != null)
                    {
                        return path;
                    }
                }

                return Path.Combine(DataRoot, DefaultAppsFolderName);
            }
        }

        protected override List<QuiverApp> LoadLibraryApps()
        {
            if (!HasLibraryFile)
            {
                throw new FileNotFoundException("Quiver library file not found.", LibraryPath);
            }

            var items = QuiverJson.ReadFile<List<QuiverV4LibraryItem>>(LibraryPath) ?? new List<QuiverV4LibraryItem>();
            var catalog = ReadDictionary<QuiverV4CatalogEntry>(Path.Combine(DataRoot, CatalogFileName));
            var installs = ReadDictionary<QuiverV4Install>(InstallsPath);
            _installs = installs;
            var appsFolder = AppsFolder;
            var portableRoot = PortableRoot;
            var legacy = LoadLegacyApps();
            var legacyByFolder = legacy
                .GroupBy(a => a.FolderName, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);
            var legacyByRepository = legacy
                .Where(a => !string.IsNullOrWhiteSpace(a.Repository))
                .GroupBy(a => NormalizeRepository(a.Repository), StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

            var apps = new List<QuiverApp>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            // Installed apps first: two library apps can share a folder name (two projects of one repository, as CTR
            // Nitro-Fueled's), and the installed one must be the one that keeps it.
            foreach (var item in items.Where(i => i?.Id != null).OrderBy(i => installs.ContainsKey(i.Id) ? 0 : 1))
            {
                if (item == null || string.IsNullOrWhiteSpace(item.Id) || item.Removed == true)
                {
                    continue;
                }

                catalog.TryGetValue(item.Id, out var entry);
                installs.TryGetValue(item.Id, out var install);
                var repository = NullIfBlank(item.Custom?.Repository);
                QuiverApp old = null;
                if (repository != null)
                {
                    legacyByRepository.TryGetValue(NormalizeRepository(repository), out old);
                }

                var installDir = install == null ? null : InstallDirectory(install, appsFolder, portableRoot);
                var folder = Folder(installDir, entry?.Launcher?.FolderName)
                             ?? NullIfBlank(old?.FolderName)
                             ?? NullIfBlank(entry?.Launcher?.FolderName)
                             ?? NullIfBlank(item.Slug)
                             ?? NullIfBlank(repository?.Split('/').Last())
                             ?? item.Id;
                if (old == null)
                {
                    legacyByFolder.TryGetValue(folder, out old);
                }

                if (!seen.Add(folder))
                {
                    continue;
                }

                var catalogTags = entry?.Tags?.Where(t => !string.IsNullOrWhiteSpace(t)).ToList();
                apps.Add(new QuiverApp
                {
                    Id = item.Id,
                    Slug = NullIfBlank(item.Slug) ?? NullIfBlank(entry?.Slug),
                    FolderName = folder,
                    InstallPath = installDir,
                    Name = NullIfBlank(entry?.Name) ?? NullIfBlank(item.Custom?.Name) ?? NullIfBlank(old?.Name) ?? folder,
                    CustomDisplayName = NullIfBlank(item.Overrides?.Name),
                    Project = NullIfBlank(old?.Project) ?? NullIfBlank(entry?.ProjectName),
                    Repository = repository ?? NullIfBlank(old?.Repository),
                    AppIconUrl = Picture(item.Overrides?.Pictures?.Icon) ?? NullIfBlank(entry?.Artwork) ?? NullIfBlank(item.Art?.Artwork) ?? NullIfBlank(old?.AppIconUrl),
                    Tags = item.Overrides?.Tags ?? (catalogTags != null && catalogTags.Count > 0 ? catalogTags : old?.Tags),
                    Mods = old?.Mods,
                    LibraryArt = entry?.LibraryArt ?? item.Art?.LibraryArt,
                    CatalogGameCovers = Covers(entry?.Games),
                });
            }

            return apps;
        }

        protected override QuiverAppState ReadState(QuiverApp app, string appsFolder)
        {
            if (app.IsStandalone)
            {
                return StandaloneState(app, appsFolder);
            }

            if (_installs == null)
            {
                _installs = ReadDictionary<QuiverV4Install>(InstallsPath);
            }

            QuiverV4Install install = null;
            if (!string.IsNullOrWhiteSpace(app.Id))
            {
                _installs.TryGetValue(app.Id, out install);
            }

            var portableRoot = install == null ? null : PortableRoot;
            var dir = install == null ? GetInstallDirectory(app, appsFolder) : InstallDirectory(install, appsFolder, portableRoot);
            var state = new QuiverAppState { App = app, InstallDirectory = dir };
            try
            {
                if (install == null || string.IsNullOrWhiteSpace(dir) || !Directory.Exists(dir))
                {
                    return state;
                }

                state.IsInstalled = true;
                state.Version = NullIfBlank(install.Version);
                state.Build = Checksum(install.Checksum);
                state.QuiverPrograms = Programs(install, dir, appsFolder, portableRoot);
                state.LastPlayed = FromUnixMilliseconds(install.LastPlayed);
                state.PlayTime = install.PlayTime > 0 ? (ulong)install.PlayTime.Value : 0;
            }
            catch
            {
                state.IsInstalled = false;
            }

            return state;
        }

        /// <summary>
        /// Quiver's programs for an install (<see cref="QuiverAppState.QuiverPrograms"/>): the program the player picked
        /// or a Windows installer installed (made absolute), else the launch options' programs (relative to the app's
        /// folder) and then the catalog's patterns.
        /// </summary>
        public static List<string> Programs(QuiverV4Install install, string dir, string appsFolder, string portableRoot)
        {
            var program = Resolve(install.Program, appsFolder, portableRoot);
            if (program != null)
            {
                return new List<string> { program };
            }

            var programs = new List<string>();
            foreach (var raw in install.Launch?.Programs ?? new List<string>())
            {
                var trimmed = raw?.Trim();
                if (string.IsNullOrEmpty(trimmed))
                {
                    continue;
                }

                // Plain names are relative to the app's folder; an explicit prefix ("./Apps/…") or an absolute path is
                // made relative to it, so that it only settles a tie like the rest (and is left out if it's elsewhere).
                if (QuiverV4Paths.IsFullAbsolute(trimmed) || (portableRoot != null && QuiverV4Paths.IsExplicitRelative(trimmed)))
                {
                    var full = QuiverV4Paths.Resolve(trimmed, portableRoot);
                    var root = dir?.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
                    if (full == null || dir == null || !full.StartsWith(root, StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    trimmed = full.Substring(root.Length);
                }

                programs.Add(trimmed);
            }

            programs.AddRange((install.Executables ?? new List<string>()).Where(e => !string.IsNullOrWhiteSpace(e)));
            return programs;
        }

        /// <summary>
        /// A path of <c>installs.json</c> (<c>dir</c>, <c>program</c>) as a full path: relative ones against the portable
        /// copy's folder, or the apps folder when Quiver isn't portable (portable_paths.rs, <c>resolve_installs</c>).
        /// </summary>
        public static string Resolve(string raw, string appsFolder, string portableRoot)
        {
            var path = QuiverV4Paths.Resolve(raw, portableRoot ?? appsFolder);
            return path != null && Path.IsPathRooted(path) ? path : null;
        }

        /// <summary>
        /// An install's folder: its own (<c>dir</c>, absolute or relative: see <see cref="Resolve"/>), else
        /// <c>&lt;apps folder&gt;\[group\]folder</c>, where a group may be a path of plain folder names ("Ports/N64").
        /// </summary>
        public static string InstallDirectory(QuiverV4Install install, string appsFolder, string portableRoot = null)
        {
            var own = Resolve(install.Dir, appsFolder, portableRoot);
            if (own != null)
            {
                return own;
            }

            if (string.IsNullOrWhiteSpace(install.Folder) || string.IsNullOrWhiteSpace(appsFolder))
            {
                return null;
            }

            var dir = appsFolder;
            foreach (var part in (install.Group ?? string.Empty).Split('/', '\\').Select(p => p.Trim()).Where(p => p.Length > 0))
            {
                if (part == "." || part == ".." || part.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
                {
                    dir = appsFolder;
                    break;
                }

                dir = Path.Combine(dir, part);
            }

            return Path.Combine(dir, install.Folder.Trim());
        }

        /// <summary>
        /// The app's folder name (this extension's id of the game): its install folder's name, except when Quiver
        /// installed it beside a folder that was in the way and numbered it (<c>new_folder_in</c> in install.rs:
        /// "Game 2", seen as "Game (2)" too): then the catalog's folder name, so the game keeps its id.
        /// </summary>
        public static string Folder(string installDir, string catalogFolder)
        {
            var name = NullIfBlank(installDir == null ? null : Path.GetFileName(installDir.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)));
            var catalog = NullIfBlank(catalogFolder);
            if (name == null || catalog == null || name.Length <= catalog.Length ||
                !name.StartsWith(catalog, StringComparison.OrdinalIgnoreCase))
            {
                return name;
            }

            var suffix = name.Substring(catalog.Length);
            return System.Text.RegularExpressions.Regex.IsMatch(suffix, @"^ (\(\d+\)|\d+)$") ? catalog : name;
        }

        /// <summary>Quiver's <c>sha256:&lt;hex&gt;</c> as the bare hash Quiver Launcher 3 kept in <c>installed-build.txt</c>.</summary>
        public static string Checksum(string checksum)
        {
            if (string.IsNullOrWhiteSpace(checksum))
            {
                return null;
            }

            var value = checksum.Trim();
            var colon = value.IndexOf(':');
            return colon >= 0 ? NullIfBlank(value.Substring(colon + 1)) : value;
        }

        public static DateTime? FromUnixMilliseconds(double? milliseconds)
        {
            if (milliseconds == null || milliseconds <= 0 || double.IsNaN(milliseconds.Value) || milliseconds > 253402300799000d)
            {
                return null;
            }

            return new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddMilliseconds(milliseconds.Value).ToLocalTime();
        }

        private List<QuiverApp> LoadLegacyApps()
        {
            try
            {
                return string.IsNullOrWhiteSpace(LegacyDataRoot)
                    ? new List<QuiverApp>()
                    : new QuiverLibraryData(LegacyDataRoot).LoadApps();
            }
            catch
            {
                return new List<QuiverApp>();
            }
        }

        private static Dictionary<string, T> ReadDictionary<T>(string path) where T : class
        {
            return QuiverJson.TryReadFile<Dictionary<string, T>>(path, out var values, simpleDictionaries: true)
                ? new Dictionary<string, T>(values.Where(v => v.Value != null).ToDictionary(v => v.Key, v => v.Value), StringComparer.Ordinal)
                : new Dictionary<string, T>(StringComparer.Ordinal);
        }

        /// <summary>A picture the player chose: an https address, or a file of theirs that is there.</summary>
        private static string Picture(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return null;
            }

            var picture = value.Trim();
            if (picture.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || picture.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            {
                return picture;
            }

            try
            {
                return Path.IsPathRooted(picture) && File.Exists(picture) ? picture : null;
            }
            catch (ArgumentException)
            {
                return null;
            }
        }

        private static Dictionary<string, string> Covers(IEnumerable<QuiverV4CatalogGame> games)
        {
            return games?.Where(g => !string.IsNullOrWhiteSpace(g?.Slug) && !string.IsNullOrWhiteSpace(g.Art))
                .GroupBy(g => g.Slug, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => g.First().Art, StringComparer.OrdinalIgnoreCase);
        }

        private static string NormalizeRepository(string repository)
        {
            var value = repository.Trim().TrimEnd('/');
            const string github = "github.com/";
            var at = value.IndexOf(github, StringComparison.OrdinalIgnoreCase);
            if (at >= 0)
            {
                value = value.Substring(at + github.Length);
            }

            return value.EndsWith(".git", StringComparison.OrdinalIgnoreCase) ? value.Substring(0, value.Length - 4) : value;
        }

        private static string NullIfBlank(string value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }
}
