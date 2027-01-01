using System;
using System.Threading;
using System.Threading.Tasks;
using Playnite.SDK;
using Playnite.SDK.Models;
using Playnite.SDK.Plugins;

namespace QuiverLibrary.Playnite.Controllers
{
    /// <summary>
    /// A game of a launcher that sets up several (executables.json <c>games</c>): it is installed in that launcher, so
    /// its window opens and the game is marked installed once it is set up there.
    /// </summary>
    public class LauncherGameInstallController : InstallController
    {
        private static readonly ILogger Logger = LogManager.GetLogger();
        private static readonly TimeSpan Timeout = TimeSpan.FromHours(2);
        private readonly QuiverLibraryPlugin _plugin;
        private readonly CancellationTokenSource _cancel = new CancellationTokenSource();

        public LauncherGameInstallController(Game game, QuiverLibraryPlugin plugin) : base(game)
        {
            _plugin = plugin;
            Name = QuiverLibraryPlugin.Loc("LOCQuiverInstallActionName");
        }

        public override void Install(InstallActionArgs args)
        {
            var gameId = Game.GameId;
            var gameName = Game.Name;
            var current = _plugin.GetAppState(gameId);
            if (current != null && current.AwaitingReadyTag)
            {
                throw new Exception(_plugin.AwaitingReadyTagText(gameName));
            }

            var launcher = _plugin.OpenLauncherOf(gameId, gameName);
            _plugin.Notify($"install-{gameId}", string.Format(QuiverLibraryPlugin.Loc("LOCQuiverLauncherGameInstall"), gameName, launcher), NotificationType.Info);
            var token = _cancel.Token;
            Task.Run(() =>
            {
                try
                {
                    if (_plugin.WaitForLauncherGame(gameId, true, token, Timeout))
                    {
                        var state = _plugin.GetAppState(gameId);
                        if (state != null && state.IsInstalled)
                        {
                            InvokeOnInstalled(new GameInstalledEventArgs(new GameInstallationData { InstallDirectory = state.InstallDirectory }));
                            return;
                        }
                    }
                }
                catch (Exception e)
                {
                    Logger.Error(e, $"Waiting for {launcher} to install {gameId} failed.");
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

    /// <summary>
    /// Uninstalls it in its launcher too, never in Quiver: Quiver would remove the launcher with all of its games.
    /// </summary>
    public class LauncherGameUninstallController : UninstallController
    {
        private static readonly TimeSpan Timeout = TimeSpan.FromHours(1);
        private readonly QuiverLibraryPlugin _plugin;

        public LauncherGameUninstallController(Game game, QuiverLibraryPlugin plugin) : base(game)
        {
            _plugin = plugin;
            Name = QuiverLibraryPlugin.Loc("LOCQuiverUninstallActionName");
        }

        public override void Uninstall(UninstallActionArgs args)
        {
            var state = _plugin.GetAppState(Game.GameId);
            if (state?.App.IsExtraGame == true)
            {
                throw new Exception(string.Format(QuiverLibraryPlugin.Loc("LOCQuiverExtraGameUninstall"), Game.Name, _plugin.LauncherNameOf(Game.GameId)));
            }

            var launcher = _plugin.OpenLauncherOf(Game.GameId, Game.Name);
            var done = false;
            _plugin.PlayniteApi.Dialogs.ActivateGlobalProgress(progress =>
            {
                done = _plugin.WaitForLauncherGame(Game.GameId, false, progress.CancelToken, Timeout);
            }, new GlobalProgressOptions(string.Format(QuiverLibraryPlugin.Loc("LOCQuiverLauncherGameUninstall"), Game.Name, launcher), true));

            if (!done)
            {
                throw new Exception(string.Format(QuiverLibraryPlugin.Loc("LOCQuiverUninstallFailed"), Game.Name, QuiverLibraryPlugin.Loc("LOCQuiverWaitCancelled")));
            }

            InvokeOnUninstalled();
        }
    }
}
