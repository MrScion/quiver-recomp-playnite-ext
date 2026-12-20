using System;
using System.Threading;
using Playnite.SDK;
using Playnite.SDK.Models;
using Playnite.SDK.Plugins;
using QuiverLibrary.Core;
using QuiverLibrary.Core.Cli;

namespace QuiverLibrary.Playnite.Controllers
{
    /// <summary>
    /// Quiver Launcher 3: runs <c>QuiverLauncher.exe --uninstall &lt;folderName&gt;</c>; Quiver Launcher 4: opens the
    /// app's page in Quiver and waits for the player to uninstall it there. Synchronous on purpose:
    /// <see cref="UninstallController"/> has no "cancelled" callback, so a failure is
    /// reported by throwing — Playnite shows the message and keeps the game installed.
    /// </summary>
    public class QuiverUninstallController : UninstallController
    {
        private static readonly ILogger Logger = LogManager.GetLogger();
        private readonly QuiverLibraryPlugin _plugin;

        public QuiverUninstallController(Game game, QuiverLibraryPlugin plugin) : base(game)
        {
            _plugin = plugin;
            Name = QuiverLibraryPlugin.Loc("LOCQuiverUninstallActionName");
        }

        /// <summary>Longest Playnite waits for the player to uninstall the app in Quiver Launcher 4's window.</summary>
        private static readonly TimeSpan QuiverUninstallTimeout = TimeSpan.FromHours(1);

        public override void Uninstall(UninstallActionArgs args)
        {
            var install = _plugin.RequireInstallation();
            if (install.IsV4)
            {
                UninstallInQuiverWindow(install);
                return;
            }

            var cliExe = install.CliExe;
            QuiverCliResult result = null;
            Exception error = null;

            _plugin.PlayniteApi.Dialogs.ActivateGlobalProgress(progress =>
            {
                try
                {
                    result = QuiverCli.Run(cliExe, new[] { "--uninstall", Game.GameId }, CancellationToken.None);
                }
                catch (Exception e)
                {
                    error = e;
                }
            }, new GlobalProgressOptions(string.Format(QuiverLibraryPlugin.Loc("LOCQuiverProgressUninstalling"), Game.Name), false));

            if (error != null)
            {
                Logger.Error(error, $"Quiver uninstall of {Game.GameId} failed.");
                throw new Exception(string.Format(QuiverLibraryPlugin.Loc("LOCQuiverUninstallFailed"), Game.Name, error.Message), error);
            }

            var state = _plugin.GetAppState(Game.GameId);
            if (!result.Success || (state != null && state.InstalledInQuiver))
            {
                Logger.Warn($"Quiver --uninstall {Game.GameId} exited with {result.ExitCode}:{Environment.NewLine}{result.Output}");
                var reason = result.Success ? QuiverLibraryPlugin.Loc("LOCQuiverUninstallFilesRemain") : result.Summary();
                throw new Exception(string.Format(QuiverLibraryPlugin.Loc("LOCQuiverUninstallFailed"), Game.Name, reason));
            }

            InvokeOnUninstalled();
        }

        /// <summary>
        /// Quiver Launcher 4 has no command line to uninstall with: its window opens on the app's page, and Playnite
        /// waits (cancellable) until Quiver's <c>installs.json</c> no longer lists it.
        /// </summary>
        private void UninstallInQuiverWindow(QuiverInstallation install)
        {
            var app = _plugin.GetData(install).FindApp(Game.GameId)
                      ?? throw new Exception(string.Format(QuiverLibraryPlugin.Loc("LOCQuiverPlayNotInLibrary"), Game.Name));
            if (!_plugin.OpenQuiverPage(install, app))
            {
                throw new Exception(string.Format(QuiverLibraryPlugin.Loc("LOCQuiverUninstallFailed"), Game.Name, QuiverLibraryPlugin.Loc("LOCQuiverNotFound")));
            }

            var result = QuiverLibraryPlugin.QuiverWait.Cancelled;
            _plugin.PlayniteApi.Dialogs.ActivateGlobalProgress(progress =>
            {
                result = _plugin.WaitForQuiver(install, app, false, progress.CancelToken, QuiverUninstallTimeout);
            }, new GlobalProgressOptions(string.Format(QuiverLibraryPlugin.Loc("LOCQuiverWaitingUninstall"), Game.Name), true));

            if (result != QuiverLibraryPlugin.QuiverWait.Done)
            {
                Logger.Info($"Stopped waiting for Quiver Launcher to uninstall {Game.GameId}: {result}.");
                throw new Exception(string.Format(QuiverLibraryPlugin.Loc("LOCQuiverUninstallFailed"), Game.Name, QuiverLibraryPlugin.Describe(result)));
            }

            Logger.Info($"Quiver Launcher uninstalled {Game.GameId}.");
            InvokeOnUninstalled();
        }
    }
}
