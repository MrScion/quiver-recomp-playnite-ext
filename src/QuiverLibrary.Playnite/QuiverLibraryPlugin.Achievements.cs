using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Playnite.SDK.Events;
using Playnite.SDK.Models;
using QuiverLibrary.Core.Achievements;
using QuiverLibrary.Core.Executables;

namespace QuiverLibrary.Playnite
{
    /// <summary>Experimental: the recomps' achievements in the Playnite Achievements extension, without the player's help.</summary>
    public partial class QuiverLibraryPlugin
    {
        private readonly object _achievementsPass = new object();

        /// <summary>
        /// Updates each installed game's achievements CSV and links it in Playnite Achievements. After the update, not in
        /// <see cref="GetGames"/>: the new games are in Playnite's database only now.
        /// </summary>
        public override void OnLibraryUpdated(OnLibraryUpdatedEventArgs args)
        {
            if (LoadSettings().AchievementsExport)
            {
                Task.Run(() => LinkAllAchievements());
            }
        }

        private void LinkAllAchievements()
        {
            lock (_achievementsPass)
            {
                try
                {
                    var linker = FindAchievementsLinker();
                    if (linker == null)
                    {
                        return;
                    }

                    var executables = LoadExecutables();
                    var trophies = ReadRpcs3Trophies();
                    foreach (var game in PlayniteApi.Database.Games.Where(g => g.PluginId == Id && g.IsInstalled).ToList())
                    {
                        try
                        {
                            LinkAchievements(linker, game, executables, trophies);
                        }
                        catch (Exception e)
                        {
                            Logger.Error(e, $"Cannot link the achievements of {game.Name} in Playnite Achievements.");
                        }
                    }
                }
                catch (Exception e)
                {
                    Logger.Error(e, "Cannot link the achievements in Playnite Achievements.");
                }
            }
        }

        private void LinkAchievements(PlayniteAchievementsLinker linker, Game game, ExecutableDatabase executables, List<Rpcs3TrophySet> trophies)
        {
            var state = GetAppState(game.GameId);
            var info = state == null ? null : executables.FindAchievements(state.App);
            if (state == null || !state.IsInstalled || !RecompAchievements.CanRead(info))
            {
                return;
            }

            var path = WriteAchievementsCsv(game, state.InstallDirectory, info, out var achievements);
            if (path == null)
            {
                return;
            }

            RestoreAchievements(game, state.InstallDirectory, info, achievements);
            var folderName = state.App.FolderName;
            if (info.Kind == AchievementsInfo.ReXGlue)
            {
                OfferTrophies(game, folderName, FindTrophies(trophies, state.InstallDirectory, info, achievements));
            }

            var linkedBefore = LoadSettings().AchievementsLinked.Contains(folderName, StringComparer.OrdinalIgnoreCase);
            var result = linker.Link(game.Id, path, achievements.Select(a => a.Id), linkedBefore, IsWindowsOnly(game));
            if (result == AchievementsLinkResult.Linked || result == AchievementsLinkResult.AlreadyLinked)
            {
                if (!linkedBefore)
                {
                    RememberAchievementsLink(folderName);
                }

                var status = linker.Sync(game.Id);
                Logger.Info($"Achievements of {game.Name} in Playnite Achievements: {result}, read: {status}.");
            }
            else
            {
                Logger.Info($"Achievements of {game.Name} not linked in Playnite Achievements: {result}.");
            }
        }

        /// <summary>No console among its platforms: Playnite Achievements won't look for it in RetroAchievements by name.</summary>
        private static bool IsWindowsOnly(Game game)
        {
            var platforms = game.Platforms;
            return platforms != null && platforms.Count > 0 && platforms.All(p => p.SpecificationId == WindowsPlatform);
        }

        /// <summary>See <see cref="QuiverSettings.AchievementsLinked"/>. On the UI thread, where the settings are saved.</summary>
        private void RememberAchievementsLink(string folderName)
        {
            PlayniteApi.MainView.UIDispatcher.Invoke(() =>
            {
                var settings = LoadSettings();
                settings.AchievementsLinked.Add(folderName);
                SavePluginSettings(settings);
            });
        }

        /// <summary>
        /// Has Playnite Achievements read the CSV again after the game: it reads linked files when the game stops too,
        /// maybe before the last unlock was in the CSV.
        /// </summary>
        private void SyncAchievements(Game game, string csvPath)
        {
            Task.Run(() =>
            {
                try
                {
                    var linker = FindAchievementsLinker();
                    if (linker != null && linker.IsLinked(game.Id, csvPath))
                    {
                        linker.Sync(game.Id);
                    }
                }
                catch (Exception e)
                {
                    Logger.Error(e, $"Cannot update the achievements of {game.Name} in Playnite Achievements.");
                }
            });
        }

        /// <summary>Null, with the reason in the log, without Playnite Achievements or with a version that can't be used.</summary>
        private PlayniteAchievementsLinker FindAchievementsLinker()
        {
            var id = Guid.Parse(PlayniteAchievementsLinker.PluginGuid);
            var plugin = PlayniteApi.Addons.Plugins.FirstOrDefault(p => p.Id == id);
            if (plugin == null)
            {
                Logger.Info("Playnite Achievements isn't installed or is disabled: no achievements linked.");
                return null;
            }

            try
            {
                return PlayniteAchievementsLinker.Create(plugin);
            }
            catch (NotSupportedException e)
            {
                Logger.Warn("Achievements not linked, the CSV can still be linked by hand: " + e.Message);
                return null;
            }
        }
    }
}
