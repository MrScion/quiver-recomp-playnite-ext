using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using Playnite.SDK;
using Playnite.SDK.Plugins;
using QuiverLibrary.Core;
using QuiverLibrary.Core.Executables;

namespace QuiverLibrary.Playnite
{
    /// <summary>
    /// Launchers whose games are imported on their own (executables.json <c>games</c>, <see cref="QuiverLibraryData.GamesOf"/>).
    /// The launcher itself is a tool: in the extension's menu and among the other actions of its games. (Playnite's own
    /// Tools can't be added by an extension: the SDK doesn't give access to them.)
    /// </summary>
    public partial class QuiverLibraryPlugin
    {
        private static readonly TimeSpan LauncherPollInterval = TimeSpan.FromSeconds(5);

        /// <summary>A game counts as set up in its launcher once what marks it has been there, unchanged, for this many checks.</summary>
        private const int LauncherSettledChecks = 6;

        /// <summary>
        /// Opens the launcher of a game (its id is <see cref="QuiverApp.GameFolderName"/>) and returns the launcher's name.
        /// Throws, with a message for the player, when it isn't installed or can't be started.
        /// </summary>
        internal string OpenLauncherOf(string gameId, string gameName)
        {
            var data = GetData();
            var app = data.FindWholeApp(QuiverApp.LauncherOf(gameId))
                      ?? throw new Exception(string.Format(Loc("LOCQuiverPlayNotInLibrary"), gameName));
            var name = QuiverGameNaming.DisplayName(app);
            var state = data.GetState(app, data.AppsFolder);
            if (!state.InstalledInQuiver)
            {
                throw new Exception(string.Format(Loc("LOCQuiverLauncherGameNoLauncher"), gameName, name));
            }

            StartLauncher(state);
            return name;
        }

        /// <summary>The name of the app a game is in.</summary>
        internal string LauncherNameOf(string gameId)
        {
            var folder = QuiverApp.LauncherOf(gameId);
            var app = GetData().FindWholeApp(folder);
            return app == null ? folder : QuiverGameNaming.DisplayName(app);
        }

        private void StartLauncher(QuiverAppState state)
        {
            var plan = ExecutablePlanner.Plan(state.InstallDirectory, LoadExecutables().Find(state.App),
                ChosenExecutable(LoadSettings(), state.App.FolderName), state.QuiverPrograms);
            var program = plan.Play ?? throw new Exception(string.Format(Loc("LOCQuiverPlayNoExecutable"), QuiverGameNaming.DisplayName(state.App)));
            Process.Start(new ProcessStartInfo(program.Path, program.Arguments ?? string.Empty)
            {
                UseShellExecute = false,
                WorkingDirectory = Path.GetDirectoryName(program.Path),
            });
            Logger.Info($"Opened {program.Path}.");
        }

        /// <summary>Waits until the game is set up (or gone, with <paramref name="installed"/> false) in its launcher; false when cancelled or out of time.</summary>
        internal bool WaitForLauncherGame(string gameId, bool installed, CancellationToken token, TimeSpan timeout)
        {
            var started = DateTime.UtcNow;
            string previous = null;
            var settled = 0;
            while (DateTime.UtcNow - started < timeout)
            {
                try
                {
                    // Null: none of the launcher's games is set up, so the launcher isn't split.
                    var state = GetAppState(gameId);
                    var current = state != null && state.InstalledInQuiver ? BuiltFingerprint(state) : null;
                    if (!installed && current == null)
                    {
                        return true;
                    }

                    settled = current != null && current == previous ? settled + 1 : 0;
                    previous = current;
                    if (installed && settled >= LauncherSettledChecks)
                    {
                        return true;
                    }
                }
                catch (Exception e)
                {
                    Logger.Warn(e, $"Cannot read the state of {gameId} while waiting for its launcher.");
                }

                if (token.WaitHandle.WaitOne(LauncherPollInterval))
                {
                    return false;
                }
            }

            return false;
        }

        /// <summary>The folders that hold what marks the game as set up: the launcher is still working while they change.</summary>
        private static string BuiltFingerprint(QuiverAppState state)
        {
            var folders = state.App.GameBuilt.Split(';')
                .Select(b => ExecutablePlanner.FindFile(state.InstallDirectory, b.Trim()))
                .Where(f => f != null)
                .Select(Path.GetDirectoryName)
                .Distinct(StringComparer.OrdinalIgnoreCase);
            return string.Join("/", folders.Select(QuiverLibraryData.FolderFingerprint));
        }

        /// <summary>The extension's menu: one item per launcher whose games are in Playnite in its place.</summary>
        private List<MainMenuItem> LauncherMenuItems()
        {
            var items = new List<MainMenuItem>();
            try
            {
                var data = GetData();
                var launchers = data.LoadApps().Where(a => a.GameKey != null && !a.IsExtraGame).Select(a => a.LauncherFolderName).Distinct(StringComparer.OrdinalIgnoreCase);
                foreach (var app in launchers.Select(data.FindWholeApp).Where(a => a != null))
                {
                    var name = QuiverGameNaming.DisplayName(app);
                    items.Add(new MainMenuItem
                    {
                        MenuSection = MenuSection,
                        Description = string.Format(Loc("LOCQuiverMenuOpenLauncher"), name),
                        Action = a =>
                        {
                            try
                            {
                                StartLauncher(data.GetState(app, data.AppsFolder));
                            }
                            catch (Exception e)
                            {
                                Logger.Error(e, $"Cannot open {name}.");
                                PlayniteApi.Dialogs.ShowErrorMessage(e.Message, name);
                            }
                        },
                    });
                }
            }
            catch (Exception e)
            {
                Logger.Warn(e, "Cannot list the launchers of the imported games.");
            }

            return items;
        }
    }
}
