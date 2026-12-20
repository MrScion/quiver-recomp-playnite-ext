using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using Playnite.SDK;
using Playnite.SDK.Models;
using QuiverLibrary.Core;
using QuiverLibrary.Core.Executables;
using QuiverLibrary.Core.Releases;
using QuiverLibrary.Playnite.Settings;

namespace QuiverLibrary.Playnite
{
    /// <summary>
    /// Apps outside Quiver Launcher (executables.json <c>standalone</c> entries): imported from the apps folder like
    /// Quiver's, but installed, updated and uninstalled by this extension from their GitHub releases
    /// (<see cref="StandaloneReleases"/>).
    /// </summary>
    public partial class QuiverLibraryPlugin
    {
        /// <summary>A library update asks GitHub about an app at most this often (it allows 60 requests an hour without a token).</summary>
        private static readonly TimeSpan StandaloneCheckInterval = TimeSpan.FromHours(6);

        /// <summary>What GitHub has for an app outside Quiver, against what is installed.</summary>
        internal class StandaloneCheck
        {
            public ExecutableEntry Entry { get; set; }
            public GitHubRelease Release { get; set; }
            public GitHubAsset Asset { get; set; }
            public InstalledRelease Installed { get; set; }

            /// <summary>Why it can't be installed from GitHub (no matching file, not a zip); null when it can.</summary>
            public string Problem { get; set; }

            public bool IsUpdate => Problem == null && StandaloneReleases.IsUpdate(Installed, Release);
        }

        private static string StandaloneNotificationId(string folderName) => $"quiver-standalone-{folderName}";

        /// <summary>Whether the game is an app outside Quiver (a <c>standalone</c> entry that Quiver has no app for).</summary>
        internal bool IsStandaloneGame(Game game)
        {
            try
            {
                return LoadExecutables().FindStandalone(game?.GameId) != null && GetAppState(game.GameId)?.App.IsStandalone == true;
            }
            catch (Exception e)
            {
                Logger.Warn(e, $"Cannot tell whether {game?.Name} is in Quiver Launcher.");
                return false;
            }
        }

        /// <summary>
        /// Asks GitHub for the app's latest release. A copy installed by hand (no record of ours) whose play program is as
        /// new as that release is recorded as it, so it isn't offered again.
        /// </summary>
        internal StandaloneCheck CheckStandalone(QuiverAppState state, ExecutableEntry entry, string playProgram)
        {
            var check = new StandaloneCheck { Entry = entry, Installed = StandaloneReleases.ReadInstalled(state.InstallDirectory) };
            if (GitHubReleases.NormalizeRepository(entry.Repository) == null || string.IsNullOrWhiteSpace(entry.Standalone?.Asset))
            {
                check.Problem = string.Format(Loc("LOCQuiverStandaloneNoSource"), state.App.Name);
                return check;
            }

            check.Release = GitHubReleases.GetLatest(entry.Repository);
            check.Asset = StandaloneReleases.PickAsset(check.Release, entry.Standalone.Asset);
            if (check.Asset == null)
            {
                check.Problem = string.Format(Loc("LOCQuiverStandaloneNoAsset"), check.Release.Tag, entry.Standalone.Asset);
            }
            else if (!check.Asset.Name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
            {
                check.Problem = string.Format(Loc("LOCQuiverStandaloneNotZip"), check.Asset.Name);
            }

            if (check.Installed == null && state.IsInstalled && check.Problem == null && StandaloneReleases.LooksLike(playProgram, check.Release))
            {
                StandaloneReleases.WriteInstalled(state.InstallDirectory, check.Release, check.Asset, recognised: true);
                check.Installed = StandaloneReleases.ReadInstalled(state.InstallDirectory);
                SetGameVersion(state.App.FolderName, check.Release.Tag);
                Logger.Info($"{state.App.FolderName}: the copy installed by hand is taken for {check.Release.Tag} (its program is as new as the release).");
            }

            return check;
        }

        /// <summary>
        /// After a library update: in the background, asks GitHub about the installed apps outside Quiver not checked in the
        /// last hours, and announces a new release with a notification that installs it.
        /// </summary>
        private void CheckStandaloneReleases(List<KeyValuePair<QuiverAppState, ExecutablePlan>> plans, ExecutableDatabase executables)
        {
            var settings = LoadSettings();
            var now = DateTime.UtcNow;
            var due = plans
                .Where(p => p.Key.App.IsStandalone && p.Key.IsInstalled && IsCheckDue(settings, p.Key.App.FolderName, now))
                .Select(p => new { State = p.Key, Play = p.Value?.Play?.Path, Entry = executables.FindStandalone(p.Key.App.FolderName) })
                .Where(x => x.Entry != null)
                .ToList();
            if (due.Count == 0)
            {
                return;
            }

            Task.Run(() =>
            {
                var updates = new List<KeyValuePair<QuiverAppState, StandaloneCheck>>();
                foreach (var item in due)
                {
                    try
                    {
                        var check = CheckStandalone(item.State, item.Entry, item.Play);
                        RecordCheck(item.State.App.FolderName);
                        if (check.Problem != null)
                        {
                            Logger.Warn($"{item.State.App.FolderName}: {check.Problem}");
                        }
                        else if (check.IsUpdate)
                        {
                            Logger.Info($"{item.State.App.FolderName}: {check.Release.Tag} is on GitHub (installed: {check.Installed?.Tag ?? "unknown"}).");
                            updates.Add(new KeyValuePair<QuiverAppState, StandaloneCheck>(item.State, check));
                        }
                    }
                    catch (Exception e)
                    {
                        // Not recorded: the next library update tries again.
                        Logger.Warn(e, $"Cannot check the GitHub releases of {item.State.App.FolderName}.");
                    }
                }

                if (updates.Count > 0)
                {
                    NotifyStandaloneUpdates(updates);
                }
            });
        }

        private static bool IsCheckDue(QuiverSettings settings, string folderName, DateTime now)
        {
            var checks = settings.StandaloneChecks;
            if (checks == null || !checks.TryGetValue(folderName, out var last) ||
                !DateTime.TryParse(last, System.Globalization.CultureInfo.InvariantCulture,
                    System.Globalization.DateTimeStyles.AdjustToUniversal | System.Globalization.DateTimeStyles.AssumeUniversal, out var when))
            {
                return true;
            }

            return now - when >= StandaloneCheckInterval || when > now;
        }

        private readonly object _settingsLock = new object();

        private void RecordCheck(string folderName)
        {
            lock (_settingsLock)
            {
                // Read again just before saving, so nothing saved meanwhile is lost.
                var settings = LoadSettings();
                settings.StandaloneChecks = new Dictionary<string, string>(settings.StandaloneChecks ?? new Dictionary<string, string>(), StringComparer.OrdinalIgnoreCase)
                {
                    [folderName] = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ"),
                };
                SavePluginSettings(settings);
            }
        }

        private const string StandaloneSummaryNotificationId = "quiver-standalone-summary";

        /// <summary>
        /// One notification for the new releases found: clicking it installs the release (choosing which app first,
        /// when several). Apps updated meanwhile are left out when it is clicked.
        /// </summary>
        private void NotifyStandaloneUpdates(List<KeyValuePair<QuiverAppState, StandaloneCheck>> updates)
        {
            string Installed(StandaloneCheck c) => c.Installed?.Tag ?? Loc("LOCQuiverStandaloneUnknownVersion");
            var text = updates.Count == 1
                ? string.Format(Loc("LOCQuiverStandaloneUpdateAvailable"), updates[0].Key.App.Name, updates[0].Value.Release.Tag, Installed(updates[0].Value))
                : string.Format(Loc("LOCQuiverStandaloneSummary"), updates.Count,
                    SummaryList(updates.Select(u => $"{u.Key.App.Name} {u.Value.Release.Tag}").ToList()));
            NotifySummary(StandaloneSummaryNotificationId, text, NotificationType.Info, () => updates
                    .Where(u => StandaloneReleases.IsUpdate(StandaloneReleases.ReadInstalled(u.Key.InstallDirectory), u.Value.Release))
                    .Select(u => new SummaryItem(u.Key.App.Name,
                        string.Format(Loc("LOCQuiverSummaryStandalone"), u.Value.Release.Tag, Installed(u.Value)),
                        () => UpdateStandalone(u.Key.App.FolderName, u.Value)))
                    .ToList(),
                Loc("LOCQuiverStandaloneSummaryCaption"));
        }

        /// <summary>The game menu's "check GitHub": asks now, then offers the update or says it is up to date.</summary>
        internal void CheckStandaloneReleaseNow(Game game)
        {
            StandaloneCheck check = null;
            Exception error = null;
            PlayniteApi.Dialogs.ActivateGlobalProgress(progress =>
            {
                try
                {
                    var state = GetAppState(game.GameId);
                    var executables = LoadExecutables();
                    var entry = executables.FindStandalone(game.GameId) ?? throw new Exception(string.Format(Loc("LOCQuiverPlayNotInLibrary"), game.Name));
                    var play = PlanFor(state, executables, LoadSettings())?.Play?.Path;
                    check = CheckStandalone(state, entry, play);
                    RecordCheck(game.GameId);
                }
                catch (Exception e)
                {
                    error = e;
                }
            }, new GlobalProgressOptions(string.Format(Loc("LOCQuiverStandaloneProgressChecking"), game.Name), false) { IsIndeterminate = true });

            if (error != null)
            {
                Logger.Error(error, $"Cannot check the GitHub releases of {game.GameId}.");
                PlayniteApi.Dialogs.ShowErrorMessage(string.Format(Loc("LOCQuiverStandaloneCheckFailed"), game.Name, error.Message), game.Name);
                return;
            }

            if (check.Problem != null)
            {
                PlayniteApi.Dialogs.ShowMessage(check.Problem, game.Name);
                return;
            }

            if (!check.IsUpdate)
            {
                PlayniteApi.Notifications.Remove(StandaloneNotificationId(game.GameId));
                PlayniteApi.Dialogs.ShowMessage(string.Format(Loc("LOCQuiverStandaloneUpToDate"), game.Name, check.Release.Tag), game.Name);
                return;
            }

            UpdateStandalone(game.GameId, check);
        }

        /// <summary>Asks, then downloads and installs the release over the app's folder (the notification's and the menu's update).</summary>
        internal void UpdateStandalone(string folderName, StandaloneCheck check)
        {
            var game = PlayniteApi.Database.Games.FirstOrDefault(g => g.PluginId == Id && string.Equals(g.GameId, folderName, StringComparison.OrdinalIgnoreCase));
            var name = game?.Name ?? folderName;
            if (game != null && (game.IsRunning || game.IsLaunching || game.IsInstalling || game.IsUninstalling))
            {
                PlayniteApi.Dialogs.ShowMessage(string.Format(Loc("LOCQuiverStandaloneRunning"), name), name);
                return;
            }

            QuiverAppState state;
            try
            {
                state = GetAppState(folderName) ?? throw new Exception(string.Format(Loc("LOCQuiverPlayNotInLibrary"), name));
            }
            catch (Exception e)
            {
                PlayniteApi.Dialogs.ShowErrorMessage(string.Format(Loc("LOCQuiverStandaloneFailed"), name, e.Message), name);
                return;
            }

            var installed = check.Installed?.Tag ?? Loc("LOCQuiverStandaloneUnknownVersion");
            var answer = PlayniteApi.Dialogs.ShowMessage(
                string.Format(Loc("LOCQuiverStandaloneUpdateConfirm"), name, check.Release.Tag, installed, check.Asset.Name, state.InstallDirectory),
                name, MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (answer != MessageBoxResult.Yes)
            {
                return;
            }

            var error = RunStandaloneInstall(name, state.InstallDirectory, check);
            if (error != null)
            {
                PlayniteApi.Notifications.Add(new NotificationMessage(StandaloneNotificationId(folderName),
                    string.Format(Loc("LOCQuiverStandaloneFailed"), name, error), NotificationType.Error));
                return;
            }

            SetGameVersion(folderName, check.Release.Tag);
            PlayniteApi.Notifications.Add(new NotificationMessage(StandaloneNotificationId(folderName),
                string.Format(Loc("LOCQuiverStandaloneUpdated"), name, check.Release.Tag), NotificationType.Info));
        }

        /// <summary>
        /// Downloads the release's file (with a cancellable progress window), checks it and unpacks it over
        /// <paramref name="appDir"/>; records the release there. Returns why it failed, or null.
        /// </summary>
        internal string RunStandaloneInstall(string name, string appDir, StandaloneCheck check)
        {
            string error = null;
            var download = Path.Combine(Path.GetTempPath(), "QuiverLibrary", Path.GetFileName(appDir.TrimEnd(Path.DirectorySeparatorChar)), check.Asset.Name);
            PlayniteApi.Dialogs.ActivateGlobalProgress(progress =>
            {
                try
                {
                    var title = string.Format(Loc("LOCQuiverStandaloneProgressDownloading"), name, check.Release.Tag);
                    var lastPercent = -1;
                    StandaloneReleases.Download(check.Asset, download, (done, total) =>
                    {
                        var percent = total > 0 ? (int)(done * 100 / total) : -1;
                        if (percent == lastPercent)
                        {
                            return;
                        }

                        lastPercent = percent;
                        progress.IsIndeterminate = total <= 0;
                        progress.ProgressMaxValue = 100;
                        progress.CurrentProgressValue = Math.Max(0, percent);
                        progress.Text = total > 0
                            ? $"{title} {done / 1048576} / {total / 1048576} MB"
                            : $"{title} {done / 1048576} MB";
                    }, progress.CancelToken);

                    progress.IsIndeterminate = true;
                    progress.Text = string.Format(Loc("LOCQuiverStandaloneProgressInstalling"), name, check.Release.Tag);
                    var files = StandaloneReleases.ExtractOver(download, appDir, progress.CancelToken);
                    StandaloneReleases.WriteInstalled(appDir, check.Release, check.Asset);
                    Logger.Info($"Installed {check.Asset.Name} ({check.Release.Tag}) over {appDir}: {files} files.");
                }
                catch (OperationCanceledException)
                {
                    error = Loc("LOCQuiverWaitCancelled");
                }
                catch (Exception e) when (progress.CancelToken.IsCancellationRequested)
                {
                    Logger.Info($"Install of {check.Asset.Name} cancelled: {e.Message}");
                    error = Loc("LOCQuiverWaitCancelled");
                }
                catch (Exception e)
                {
                    Logger.Error(e, $"Cannot install {check.Asset.Name} ({check.Release.Tag}) over {appDir}.");
                    error = e.Message;
                }
                finally
                {
                    try
                    {
                        File.Delete(download);
                    }
                    catch
                    {
                        // Left in the temporary folder.
                    }
                }
            }, new GlobalProgressOptions(string.Format(Loc("LOCQuiverStandaloneProgressDownloading"), name, check.Release.Tag), true)
            {
                IsIndeterminate = false,
            });

            return error;
        }

        private void SetGameVersion(string folderName, string version)
        {
            try
            {
                var game = PlayniteApi.Database.Games.FirstOrDefault(g => g.PluginId == Id && string.Equals(g.GameId, folderName, StringComparison.OrdinalIgnoreCase));
                if (game != null && game.Version != version)
                {
                    game.Version = version;
                    PlayniteApi.Database.Games.Update(game);
                }
            }
            catch (Exception e)
            {
                Logger.Warn(e, $"Cannot set the version of {folderName} in Playnite.");
            }
        }
    }
}
