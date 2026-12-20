using System;
using System.Threading;
using System.Threading.Tasks;
using Playnite.SDK;
using Playnite.SDK.Models;
using Playnite.SDK.Plugins;
using QuiverLibrary.Core;
using QuiverLibrary.Core.Cli;

namespace QuiverLibrary.Playnite.Controllers
{
    /// <summary>
    /// Quiver Launcher 3: runs <c>QuiverLauncher.exe --download &lt;folderName&gt;</c> in the background; Playnite only
    /// tracks the result. Quiver Launcher 4: opens the app's page in Quiver and waits for the player to install it there.
    /// </summary>
    public class QuiverInstallController : InstallController
    {
        private static readonly ILogger Logger = LogManager.GetLogger();
        private readonly QuiverLibraryPlugin _plugin;

        public QuiverInstallController(Game game, QuiverLibraryPlugin plugin) : base(game)
        {
            _plugin = plugin;
            Name = QuiverLibraryPlugin.Loc("LOCQuiverInstallActionName");
        }

        /// <summary>Quiver Launcher 4: no more waiting once Playnite drops this controller.</summary>
        private readonly CancellationTokenSource _cancel = new CancellationTokenSource();

        /// <summary>Longest Playnite waits for the player to install the app in Quiver Launcher 4's window.</summary>
        private static readonly TimeSpan QuiverInstallTimeout = TimeSpan.FromHours(2);

        public override void Install(InstallActionArgs args)
        {
            // Throws straight to Playnite (shown as an install error) when Quiver isn't configured.
            var install = _plugin.RequireInstallation();
            var gameId = Game.GameId;
            var gameName = Game.Name;

            // Installed in Quiver but without the ready tag: nothing to install, Quiver has to mark it ready first.
            var current = _plugin.GetAppState(gameId);
            if (current != null && current.AwaitingReadyTag)
            {
                throw new Exception(_plugin.AwaitingReadyTagText(gameName));
            }

            if (install.IsV4)
            {
                InstallInQuiverWindow(install, gameId, gameName);
                return;
            }

            Task.Run(() =>
            {
                QuiverCliResult result = null;
                string reason;
                try
                {
                    result = _plugin.RunDownload(install, gameId);
                    var state = _plugin.GetAppState(gameId);
                    if (result.Success && state != null && state.AwaitingReadyTag)
                    {
                        _plugin.Notify($"install-{gameId}", _plugin.AwaitingReadyTagText(gameName), NotificationType.Info);
                        InvokeOnInstallationCancelled(new GameInstallationCancelledEventArgs());
                        return;
                    }

                    if (result.Success && state != null && state.IsInstalled)
                    {
                        InvokeOnInstalled(new GameInstalledEventArgs(new GameInstallationData
                        {
                            InstallDirectory = state.InstallDirectory,
                        }));
                        return;
                    }

                    Logger.Warn($"Quiver --download {gameId} exited with {result.ExitCode}:{Environment.NewLine}{result.Output}");
                    reason = result.Success ? QuiverLibraryPlugin.Loc("LOCQuiverInstallNoFiles") : result.Summary();
                }
                catch (Exception e)
                {
                    Logger.Error(e, $"Quiver install of {gameId} failed.");
                    reason = e.Message;
                }

                _plugin.NotifyInstallFailed(gameId, gameName, result, reason);
                InvokeOnInstallationCancelled(new GameInstallationCancelledEventArgs());
            });
        }

        /// <summary>
        /// Quiver Launcher 4 has no command line to install with: its window opens on the app's page, the player
        /// installs it there, and the game is marked installed once Quiver's <c>installs.json</c> lists it.
        /// </summary>
        private void InstallInQuiverWindow(QuiverInstallation install, string gameId, string gameName)
        {
            var app = _plugin.GetData(install).FindApp(gameId)
                      ?? throw new Exception(string.Format(QuiverLibraryPlugin.Loc("LOCQuiverPlayNotInLibrary"), gameName));
            if (!_plugin.OpenQuiverPage(install, app))
            {
                throw new Exception(string.Format(QuiverLibraryPlugin.Loc("LOCQuiverInstallFailed"), gameName, QuiverLibraryPlugin.Loc("LOCQuiverNotFound")));
            }

            _plugin.Notify($"install-{gameId}", string.Format(QuiverLibraryPlugin.Loc("LOCQuiverInstallInQuiver"), gameName), NotificationType.Info);
            var token = _cancel.Token;
            Task.Run(() =>
            {
                try
                {
                    var result = _plugin.WaitForQuiver(install, app, true, token, QuiverInstallTimeout);
                    var state = result == QuiverLibraryPlugin.QuiverWait.Done ? _plugin.GetAppState(gameId) : null;
                    if (state != null && state.AwaitingReadyTag)
                    {
                        Logger.Info($"Quiver Launcher installed {gameId}; it is not marked ready there yet.");
                        _plugin.Notify($"install-{gameId}", _plugin.AwaitingReadyTagText(gameName), NotificationType.Info);
                        InvokeOnInstallationCancelled(new GameInstallationCancelledEventArgs());
                        return;
                    }

                    if (state != null && state.IsInstalled)
                    {
                        Logger.Info($"Quiver Launcher installed {gameId} in {state.InstallDirectory}.");
                        InvokeOnInstalled(new GameInstalledEventArgs(new GameInstallationData { InstallDirectory = state.InstallDirectory }));
                        return;
                    }

                    Logger.Info($"Stopped waiting for Quiver Launcher to install {gameId}: {result}.");
                    if (result != QuiverLibraryPlugin.QuiverWait.Cancelled)
                    {
                        _plugin.Notify($"install-{gameId}", string.Format(QuiverLibraryPlugin.Loc("LOCQuiverInstallNotDone"), gameName, QuiverLibraryPlugin.Describe(result)), NotificationType.Info);
                    }
                }
                catch (Exception e)
                {
                    Logger.Error(e, $"Waiting for Quiver Launcher to install {gameId} failed.");
                }

                InvokeOnInstallationCancelled(new GameInstallationCancelledEventArgs());
            });
        }

        public override void Dispose()
        {
            _cancel.Cancel();
            base.Dispose();
        }
    }
}
