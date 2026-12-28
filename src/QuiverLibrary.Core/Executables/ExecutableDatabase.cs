using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace QuiverLibrary.Core.Executables
{
    /// <summary>
    /// The shipped database (<c>executables.json</c>, checked by hand against each project's
    /// documentation) plus the local one, which records on its own every installed app with
    /// several programs and no entry yet (<c>"reviewed": false</c>), so new Quiver apps show up
    /// there to be checked. A local entry set to <c>"reviewed": true</c> is never rewritten and
    /// wins over the shipped one.
    /// </summary>
    public class ExecutableDatabase
    {
        public const string LocalFileName = "executables.local.json";

        internal const string BundledResourceName = "QuiverLibrary.Core.Executables.executables.json";

        internal const string DetectedSource = "Detected automatically; not reviewed yet.";

        private readonly List<ExecutableEntry> bundled;
        private readonly List<ExecutableEntry> local;

        public string LocalPath { get; }

        public ExecutableDatabase(IEnumerable<ExecutableEntry> bundled, string localPath)
        {
            this.bundled = Clean(bundled);
            LocalPath = localPath;
            local = localPath != null && QuiverJson.TryReadFile<ExecutableDatabaseFile>(localPath, out var file)
                ? Clean(file.Apps)
                : new List<ExecutableEntry>();
        }

        /// <summary>The shipped database plus the local file at <paramref name="localPath"/> (may not exist yet).</summary>
        public static ExecutableDatabase Load(string localPath)
        {
            return new ExecutableDatabase(LoadBundled(), localPath);
        }

        public static List<ExecutableEntry> LoadBundled()
        {
            using (var stream = typeof(ExecutableDatabase).Assembly.GetManifestResourceStream(BundledResourceName))
            using (var reader = new StreamReader(stream))
            {
                return QuiverJson.ReadText<ExecutableDatabaseFile>(reader.ReadToEnd())?.Apps ?? new List<ExecutableEntry>();
            }
        }

        public IReadOnlyList<ExecutableEntry> LocalEntries => local;

        /// <summary>
        /// The entry that decides the app's programs: a reviewed local one, else a shipped one; null
        /// when the app has none (entries with only <see cref="ExecutableEntry.UserData"/> don't count).
        /// </summary>
        public ExecutableEntry Find(QuiverApp app)
        {
            return Match(Reviewed(app).Where(e => e.HasLaunchInfo), app) ?? Match(Bundled(app).Where(e => e.HasLaunchInfo), app) ??
                   (HasEntry(app) ? null : FromRecompLauncher(app));
        }

        /// <summary>
        /// The apps outside Quiver Launcher (<see cref="ExecutableEntry.Standalone"/>), one per folder name: a reviewed
        /// local entry wins over a shipped one.
        /// </summary>
        public List<ExecutableEntry> StandaloneEntries()
        {
            var entries = new List<ExecutableEntry>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var entry in local.Where(e => e.Reviewed).Concat(bundled).Where(e => e.IsStandalone))
            {
                if (seen.Add(entry.FolderName.Trim()))
                {
                    entries.Add(entry);
                }
            }

            return entries;
        }

        /// <summary>The standalone entry of an app (see <see cref="StandaloneEntries"/>); null for Quiver's apps.</summary>
        public ExecutableEntry FindStandalone(string folderName)
        {
            return string.IsNullOrWhiteSpace(folderName)
                ? null
                : StandaloneEntries().FirstOrDefault(e => string.Equals(e.FolderName.Trim(), folderName.Trim(), StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>The games an app is split into (<see cref="ExecutableEntry.Games"/>), from the entry that decides its programs; empty for most apps.</summary>
        public List<ExecutableEntry> FindGames(QuiverApp app)
        {
            return app == null || app.GameKey != null ? new List<ExecutableEntry>() : Find(app)?.GameEntries() ?? new List<ExecutableEntry>();
        }

        /// <summary>The app's user data from a reviewed local entry, else from a shipped one; null when unknown.</summary>
        public UserDataInfo FindUserData(QuiverApp app)
        {
            return Match(Reviewed(app).Where(e => e.UserData != null), app)?.UserData ?? Match(Bundled(app).Where(e => e.UserData != null), app)?.UserData ??
                   (HasEntry(app) ? null : FromRecompLauncher(app)?.UserData);
        }

        /// <summary>The app's achievements from a reviewed local entry, else from a shipped one; null when unknown.</summary>
        public AchievementsInfo FindAchievements(QuiverApp app)
        {
            return Match(Reviewed(app).Where(e => e.Achievements != null), app)?.Achievements ?? Match(Bundled(app).Where(e => e.Achievements != null), app)?.Achievements;
        }

        /// <summary>How the app gets its game, from a reviewed local entry, else from a shipped one; null when ready to play or unknown.</summary>
        public SetupInfo FindSetup(QuiverApp app)
        {
            var setup = Match(Reviewed(app).Where(e => e.Setup != null), app)?.Setup ?? Match(Bundled(app).Where(e => e.Setup != null), app)?.Setup;
            if (setup != null)
            {
                return setup;
            }

            // The port's own file only when it is what decides the programs (no entry of ours).
            var entry = Find(app);
            return entry != null && entry.Source == RecompLauncherSource ? entry.Setup : null;
        }

        /// <summary>
        /// Whether the app has any entry of ours (reviewed local or shipped), even one with only user data or achievements:
        /// then its recomplauncher.json is left alone, as it may move the saves we know of (GoldenEye 007: Reloaded's sets
        /// REX_USER_DATA_ROOT to recompdata\user, away from Documents).
        /// </summary>
        private bool HasEntry(QuiverApp app) => Match(Reviewed(app), app) != null || Match(Bundled(app), app) != null;

        /// <summary>The reviewed local entries an app is matched against: for a game of a launcher, the items of their <see cref="ExecutableEntry.Games"/>.</summary>
        private IEnumerable<ExecutableEntry> Reviewed(QuiverApp app) => EntriesFor(local.Where(e => e.Reviewed), app);

        private IEnumerable<ExecutableEntry> Bundled(QuiverApp app) => EntriesFor(bundled, app);

        private static IEnumerable<ExecutableEntry> EntriesFor(IEnumerable<ExecutableEntry> entries, QuiverApp app)
        {
            return app.GameKey == null ? entries : entries.SelectMany(e => e.GameEntries());
        }

        internal const string RecompLauncherSource = "recomplauncher.json in the app's folder.";

        private readonly Dictionary<string, KeyValuePair<DateTime, ExecutableEntry>> recompLauncherCache =
            new Dictionary<string, KeyValuePair<DateTime, ExecutableEntry>>(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// The app's <c>recomplauncher.json</c> (<see cref="RecompLauncherFile"/>) as an entry, for an installed app
        /// (<see cref="QuiverApp.InstallPath"/>) with no entry of its own; null without one. Read again when it changes.
        /// </summary>
        public ExecutableEntry FromRecompLauncher(QuiverApp app)
        {
            var dir = app?.InstallPath;
            if (string.IsNullOrWhiteSpace(dir))
            {
                return null;
            }

            try
            {
                var path = Path.Combine(dir, RecompLauncherFile.FileName);
                var stamp = File.Exists(path) ? File.GetLastWriteTimeUtc(path) : DateTime.MinValue;
                // Whether the port keeps its data in recompdata changes the entry (RecompLauncherFile.UsesDataFolder).
                if (stamp != DateTime.MinValue && RecompLauncherFile.UsesDataFolder(dir))
                {
                    stamp = stamp.AddTicks(1);
                }

                lock (recompLauncherCache)
                {
                    if (recompLauncherCache.TryGetValue(dir, out var cached) && cached.Key == stamp)
                    {
                        return cached.Value;
                    }
                }

                var entry = stamp == DateTime.MinValue ? null : RecompLauncherFile.Read(dir)?.ToEntry(dir, app.FolderName);
                lock (recompLauncherCache)
                {
                    recompLauncherCache[dir] = new KeyValuePair<DateTime, ExecutableEntry>(stamp, entry);
                }

                return entry;
            }
            catch
            {
                return null;
            }
        }

        /// <summary>
        /// Writes, refreshes or drops the automatic local entry of an app. Returns true when the
        /// local entries changed (save them with <see cref="SaveLocal"/>).
        /// </summary>
        public bool RecordDetected(QuiverAppState state)
        {
            var app = state?.App;
            if (app == null || string.IsNullOrWhiteSpace(app.FolderName))
            {
                return false;
            }

            var current = local.FirstOrDefault(e => !e.Reviewed && string.Equals(e.FolderName, app.FolderName, StringComparison.OrdinalIgnoreCase));
            if (Find(app) != null)
            {
                // Reviewed meanwhile (here or in a newer shipped database): the automatic entry is obsolete.
                return current != null && local.Remove(current);
            }

            var detected = (state.IsInstalled || state.InstalledInQuiver) ? Detect(app, state.InstallDirectory, state.QuiverPrograms) : null;
            if (detected == null)
            {
                // Uninstalled apps keep what was found: the folder may come back with the same programs.
                if (current == null || !(state.IsInstalled || state.InstalledInQuiver))
                {
                    return false;
                }

                local.Remove(current);
                return true;
            }

            if (current != null && Same(current, detected))
            {
                return false;
            }

            if (current != null)
            {
                local[local.IndexOf(current)] = detected;
            }
            else
            {
                local.Add(detected);
            }

            return true;
        }

        public void SaveLocal()
        {
            QuiverJson.WriteFile(LocalPath, new ExecutableDatabaseFile
            {
                Apps = local.OrderBy(e => e.Name ?? e.FolderName, StringComparer.OrdinalIgnoreCase).ToList(),
            });
        }

        /// <summary>An automatic entry when the app has more than one candidate besides the helpers; null otherwise.</summary>
        internal static ExecutableEntry Detect(QuiverApp app, string dir, IList<string> quiverPrograms = null)
        {
            if (string.IsNullOrWhiteSpace(dir) || !Directory.Exists(dir) ||
                File.Exists(Path.Combine(dir, QuiverLibraryData.WindowsInstallerReceiptFileName)))
            {
                return null;
            }

            var play = QuiverLibraryData.ResolveExecutable(dir, quiverPrograms);
            var others = ExecutablePlanner.AutomaticOthers(dir, play);
            if ((play == null ? 0 : 1) + others.Count < 2)
            {
                return null;
            }

            return new ExecutableEntry
            {
                Name = app.Name,
                Repository = app.Repository,
                FolderName = app.FolderName,
                Play = play == null ? null : new ExecutableTarget { File = ExecutablePlanner.RelativePath(dir, play) },
                Others = others.Select(o => new ExecutableTarget { Name = o.Name, File = ExecutablePlanner.RelativePath(dir, o.Path) }).ToList(),
                Reviewed = false,
                Source = DetectedSource,
            };
        }

        private static ExecutableEntry Match(IEnumerable<ExecutableEntry> entries, QuiverApp app)
        {
            // A game of a launcher (QuiverApp.GameKey) only matches its own item of the launcher's entry.
            var list = app.GameKey == null ? entries.ToList() : entries.Where(e => string.Equals(e.Key, app.GameKey, StringComparison.OrdinalIgnoreCase)).ToList();
            var folder = app.GameKey == null ? app.FolderName : app.LauncherFolderName;
            return list.FirstOrDefault(e => !string.IsNullOrWhiteSpace(e.FolderName) &&
                                            string.Equals(e.FolderName, folder, StringComparison.OrdinalIgnoreCase))
                   ?? list.FirstOrDefault(e => string.IsNullOrWhiteSpace(e.FolderName) && !string.IsNullOrWhiteSpace(e.Repository) &&
                                               string.Equals(e.Repository, app.Repository, StringComparison.OrdinalIgnoreCase));
        }

        private static bool Same(ExecutableEntry a, ExecutableEntry b)
        {
            string Describe(ExecutableEntry e) => string.Join("|",
                new[] { e.Name, e.Repository, e.Play?.File }
                    .Concat((e.Others ?? new List<ExecutableTarget>()).Select(o => o?.Name + ">" + o?.File + ">" + o?.Arguments)));
            return string.Equals(Describe(a), Describe(b), StringComparison.Ordinal);
        }

        private static List<ExecutableEntry> Clean(IEnumerable<ExecutableEntry> entries)
        {
            return (entries ?? Enumerable.Empty<ExecutableEntry>()).Where(e => e != null).ToList();
        }
    }
}
