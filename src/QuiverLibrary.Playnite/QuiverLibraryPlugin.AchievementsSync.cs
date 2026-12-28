using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using Playnite.SDK;
using Playnite.SDK.Data;
using Playnite.SDK.Events;
using Playnite.SDK.Models;
using QuiverLibrary.Core;
using QuiverLibrary.Core.Achievements;
using QuiverLibrary.Core.Executables;
using QuiverLibrary.Playnite.Controllers;

namespace QuiverLibrary.Playnite
{
    /// <summary>
    /// Experimental: no achievement is lost. What is unlocked in Playnite never goes back, it is given back to a recomp
    /// that forgot it, and a save moved from the PS3 game brings its RPCS3 trophies.
    /// </summary>
    public partial class QuiverLibraryPlugin
    {
        /// <summary>How many achievements the RPCS3 question lists.</summary>
        private const int TrophiesListed = 15;

        /// <summary>The part of Playnite Achievements' settings with the RPCS3 programs the player set there.</summary>
        internal sealed class TrophySources
        {
            public PersistedPart Persisted { get; set; }

            internal sealed class PersistedPart
            {
                public ProvidersPart ProviderSettings { get; set; }
            }

            internal sealed class ProvidersPart
            {
                public Rpcs3Part RPCS3 { get; set; }
            }

            internal sealed class Rpcs3Part
            {
                public List<string> ExecutablePaths { get; set; }
            }
        }

        private AchievementReadOptions AchievementOptions()
        {
            return new AchievementReadOptions
            {
                PlaceholderName = Loc("LOCQuiverAchievementPlaceholder"),
                Language = XboxLanguage(PlayniteApi.ApplicationSettings.Language),
                CacheDir = Path.Combine(GetPluginUserDataPath(), "achievements", "xbox360"),
            };
        }

        /// <summary>What Playnite already has unlocked: the CSV written last and, for a lost CSV, Playnite Achievements.</summary>
        private List<KnownUnlock> KnownUnlocks(Game game, string csvPath, ICollection<RecompAchievement> achievements)
        {
            var known = PlayniteAchievementsCsv.ReadUnlocked(csvPath);
            try
            {
                var ids = new HashSet<string>(achievements.Select(a => a.Id), StringComparer.OrdinalIgnoreCase);
                var linker = FindAchievementsLinker();
                if (linker != null)
                {
                    known.AddRange(linker.Unlocked(game.Id).Where(u => u.Id != null && ids.Contains(u.Id)));
                }
            }
            catch (Exception e)
            {
                Logger.Warn(e, $"Cannot read the achievements of {game.Name} in Playnite Achievements.");
            }

            return known;
        }

        /// <summary>
        /// Before the game starts, so it already knows them: a recomp installed again after its last library update.
        /// </summary>
        public override void OnGameStarting(OnGameStartingEventArgs args)
        {
            var game = args.Game;
            if (game == null || game.PluginId != Id || !LoadSettings().AchievementsExport)
            {
                return;
            }

            try
            {
                var state = GetAppState(game.GameId);
                var info = state == null ? null : LoadExecutables().FindAchievements(state.App);
                if (state != null && state.IsInstalled && RecompAchievements.FindFileToRestore(state.InstallDirectory, info) != null &&
                    WriteAchievementsCsv(game, state.InstallDirectory, info, out var achievements) != null)
                {
                    RestoreAchievements(game, state.InstallDirectory, info, achievements, true);
                }
            }
            catch (Exception e)
            {
                Logger.Error(e, $"Cannot give {game.Name} its achievements back.");
            }
        }

        /// <summary>
        /// Writes in the game's own file the unlocks it lacks. Only with the game closed: a running one keeps its list in
        /// memory and writes it over.
        /// </summary>
        private void RestoreAchievements(Game game, string appDir, AchievementsInfo info, List<RecompAchievement> achievements, bool starting = false)
        {
            try
            {
                var path = RecompAchievements.FindFileToRestore(appDir, info);
                if (path == null || (!starting && (game.IsRunning || game.IsLaunching)) || IsProgramRunningIn(appDir))
                {
                    return;
                }

                var backup = Path.Combine(GetPluginUserDataPath(), "achievements", "backup",
                    Path.GetFileNameWithoutExtension(path) + "-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + Path.GetExtension(path));
                var restored = ReXGlueAchievements.RestoreUnlocks(path, achievements, backup);
                if (restored > 0)
                {
                    Logger.Info($"{game.Name}: {restored} achievements unlocked in Playnite written in {path}" + (File.Exists(backup) ? $" (the file before: {backup})." : "."));
                }
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Logger.Warn(e, $"Cannot give {game.Name} its achievements back.");
            }
        }

        private static bool IsProgramRunningIn(string appDir)
        {
            var folder = Path.GetFullPath(appDir).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            return ProcessTools.Snapshot().Keys
                .Select(ProcessTools.ProgramOf)
                .Any(p => p != null && p.StartsWith(folder, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>The trophies of every RPCS3 that Playnite or Playnite Achievements knows. Only read.</summary>
        private List<Rpcs3TrophySet> ReadRpcs3Trophies()
        {
            var dirs = new List<string>();
            foreach (var emulator in PlayniteApi.Database.Emulators.Where(e => !string.IsNullOrWhiteSpace(e.InstallDir)))
            {
                var dir = emulator.InstallDir.Replace(ExpandableVariables.PlayniteDirectory, PlayniteApi.Paths.ApplicationPath);
                dirs.Add(dir);
                // RetroBat
                dirs.Add(Path.Combine(dir, "emulators", "rpcs3"));
            }

            var settings = Path.Combine(PlayniteApi.Paths.ExtensionsDataPath, PlayniteAchievementsLinker.PluginGuid, "config.json");
            if (File.Exists(settings) && Serialization.TryFromJsonFile<TrophySources>(settings, out var sources))
            {
                dirs.AddRange((sources.Persisted?.ProviderSettings?.RPCS3?.ExecutablePaths ?? new List<string>())
                    .Where(p => !string.IsNullOrWhiteSpace(p))
                    .Select(Path.GetDirectoryName));
            }

            var sets = new List<Rpcs3TrophySet>();
            foreach (var dir in dirs.Where(d => !string.IsNullOrEmpty(d)).Distinct(StringComparer.OrdinalIgnoreCase))
            {
                try
                {
                    var folder = File.Exists(Path.Combine(dir, "rpcs3.exe")) ? Rpcs3Trophies.FindTrophyFolder(dir) : null;
                    if (folder != null)
                    {
                        sets.AddRange(Rpcs3Trophies.ReadUnlockedSets(folder));
                    }
                }
                catch (Exception e)
                {
                    Logger.Warn(e, $"Cannot read the RPCS3 trophies of {dir}.");
                }
            }

            return sets;
        }

        /// <summary>
        /// The PS3 trophies the game's achievements lack, or with an earlier date; empty when there are none, null when no
        /// PS3 game is this one.
        /// </summary>
        private List<KnownUnlock> FindTrophies(List<Rpcs3TrophySet> sets, string appDir, AchievementsInfo info, List<RecompAchievement> achievements)
        {
            var names = sets.Count == 0 ? null : RecompAchievements.Names(appDir, info, AchievementOptions());
            var trophies = names == null || names.Count == 0 ? null : Rpcs3Trophies.Match(sets, names, out _);
            return trophies?.Where(t =>
            {
                var achievement = achievements.FirstOrDefault(a => a.Id == t.Id);
                return achievement != null && (!achievement.Unlocked || AchievementUnlocks.IsEarlier(t.Time, achievement.UnlockTime));
            }).ToList();
        }

        /// <summary>
        /// One notification per game with trophies to bring, until it is answered: they are only right when the save was
        /// moved too, which only the player knows.
        /// </summary>
        private void OfferTrophies(Game game, string folderName, List<KnownUnlock> trophies)
        {
            if (trophies == null || trophies.Count == 0 || LoadSettings().TrophiesAsked.Contains(folderName, StringComparer.OrdinalIgnoreCase))
            {
                return;
            }

            PlayniteApi.Notifications.Add(new NotificationMessage(TrophiesNotificationId(folderName),
                string.Format(Loc("LOCQuiverTrophiesFound"), game.Name, trophies.Count), NotificationType.Info, () => ImportTrophies(game)));
        }

        private static string TrophiesNotificationId(string folderName) => "quiver-trophies-" + folderName;

        /// <summary>The notification's and the menu's: lists the trophies and, if the player says so, unlocks them.</summary>
        private void ImportTrophies(Game game)
        {
            try
            {
                var state = GetAppState(game.GameId);
                var info = state == null ? null : LoadExecutables().FindAchievements(state.App);
                List<RecompAchievement> achievements = null;
                if (state == null || !state.IsInstalled || !RecompAchievements.CanRead(info) ||
                    WriteAchievementsCsv(game, state.InstallDirectory, info, out achievements) == null)
                {
                    PlayniteApi.Dialogs.ShowMessage(string.Format(Loc("LOCQuiverAchievementsNotYet"), game.Name), game.Name);
                    return;
                }

                var trophies = FindTrophies(ReadRpcs3Trophies(), state.InstallDirectory, info, achievements);
                if (trophies == null || trophies.Count == 0)
                {
                    PlayniteApi.Notifications.Remove(TrophiesNotificationId(state.App.FolderName));
                    PlayniteApi.Dialogs.ShowMessage(string.Format(Loc(trophies == null ? "LOCQuiverTrophiesNone" : "LOCQuiverTrophiesUpToDate"), game.Name), game.Name);
                    return;
                }

                var lines = trophies.OrderBy(t => t.Time).Take(TrophiesListed)
                    .Select(t => "• " + achievements.First(a => a.Id == t.Id).Name + (t.Time.HasValue ? " (" + t.Time.Value.ToString("d") + ")" : ""))
                    .ToList();
                if (trophies.Count > TrophiesListed)
                {
                    lines.Add("…");
                }

                var answer = PlayniteApi.Dialogs.ShowMessage(
                    string.Format(Loc("LOCQuiverTrophiesConfirm"), game.Name, trophies.Count, string.Join(Environment.NewLine, lines)),
                    game.Name, MessageBoxButton.YesNoCancel, MessageBoxImage.Question);
                if (answer != MessageBoxResult.Yes && answer != MessageBoxResult.No)
                {
                    return;
                }

                if (answer == MessageBoxResult.Yes)
                {
                    var path = WriteAchievementsCsv(game, state.InstallDirectory, info, out achievements, trophies);
                    RestoreAchievements(game, state.InstallDirectory, info, achievements);
                    SyncAchievements(game, path);
                    Logger.Info($"{game.Name}: {trophies.Count} trophies of RPCS3 unlocked, as the player asked.");
                }

                var settings = LoadSettings();
                if (!settings.TrophiesAsked.Contains(state.App.FolderName, StringComparer.OrdinalIgnoreCase))
                {
                    settings.TrophiesAsked.Add(state.App.FolderName);
                    SavePluginSettings(settings);
                }

                PlayniteApi.Notifications.Remove(TrophiesNotificationId(state.App.FolderName));
            }
            catch (Exception e)
            {
                Logger.Error(e, $"Cannot bring the RPCS3 trophies of {game.Name}.");
                PlayniteApi.Dialogs.ShowErrorMessage(e.Message, game.Name);
            }
        }
    }
}
