using System;
using System.IO;
using System.Windows;
using Playnite.SDK;
using Playnite.SDK.Models;
using Playnite.SDK.Plugins;

namespace QuiverLibrary.Playnite.Controllers
{
    /// <summary>
    /// Installs an app outside Quiver Launcher from its latest GitHub release into its folder in the apps folder
    /// (see <see cref="QuiverLibraryPlugin.RunStandaloneInstall"/>). Synchronous with a progress window; a failure is
    /// thrown, so Playnite shows it and keeps the game uninstalled.
    /// </summary>
    public class StandaloneInstallController : InstallController
    {
        private static readonly ILogger Logger = LogManager.GetLogger();
        private readonly QuiverLibraryPlugin _plugin;

        public StandaloneInstallController(Game game, QuiverLibraryPlugin plugin) : base(game)
        {
            _plugin = plugin;
            Name = QuiverLibraryPlugin.Loc("LOCQuiverStandaloneInstallActionName");
        }

        public override void Install(InstallActionArgs args)
        {
            var state = _plugin.GetAppState(Game.GameId)
                        ?? throw new Exception(string.Format(QuiverLibraryPlugin.Loc("LOCQuiverPlayNotInLibrary"), Game.Name));
            var entry = _plugin.LoadExecutables().FindStandalone(Game.GameId)
                        ?? throw new Exception(string.Format(QuiverLibraryPlugin.Loc("LOCQuiverPlayNotInLibrary"), Game.Name));

            QuiverLibraryPlugin.StandaloneCheck check = null;
            Exception error = null;
            _plugin.PlayniteApi.Dialogs.ActivateGlobalProgress(progress =>
            {
                try
                {
                    check = _plugin.CheckStandalone(state, entry, null);
                }
                catch (Exception e)
                {
                    error = e;
                }
            }, new GlobalProgressOptions(string.Format(QuiverLibraryPlugin.Loc("LOCQuiverStandaloneProgressChecking"), Game.Name), false) { IsIndeterminate = true });

            if (error != null)
            {
                Logger.Error(error, $"Cannot read the GitHub releases of {Game.GameId}.");
                throw new Exception(string.Format(QuiverLibraryPlugin.Loc("LOCQuiverStandaloneCheckFailed"), Game.Name, error.Message), error);
            }

            if (check.Problem != null)
            {
                throw new Exception(string.Format(QuiverLibraryPlugin.Loc("LOCQuiverStandaloneFailed"), Game.Name, check.Problem));
            }

            var failure = _plugin.RunStandaloneInstall(Game.Name, state.InstallDirectory, check);
            if (failure != null)
            {
                throw new Exception(string.Format(QuiverLibraryPlugin.Loc("LOCQuiverStandaloneFailed"), Game.Name, failure));
            }

            InvokeOnInstalled(new GameInstalledEventArgs(new GameInstallationData { InstallDirectory = state.InstallDirectory }));
        }
    }

    /// <summary>
    /// Uninstalls an app outside Quiver Launcher: after asking, its whole folder goes to the Recycle Bin (as Quiver does
    /// with its own apps), so it can be brought back. Cancelling or a failure is thrown, so the game stays installed.
    /// </summary>
    public class StandaloneUninstallController : UninstallController
    {
        private static readonly ILogger Logger = LogManager.GetLogger();
        private readonly QuiverLibraryPlugin _plugin;

        public StandaloneUninstallController(Game game, QuiverLibraryPlugin plugin) : base(game)
        {
            _plugin = plugin;
            Name = QuiverLibraryPlugin.Loc("LOCQuiverUninstallActionName");
        }

        public override void Uninstall(UninstallActionArgs args)
        {
            var state = _plugin.GetAppState(Game.GameId);
            var dir = state?.InstallDirectory;
            if (string.IsNullOrWhiteSpace(dir) || !Directory.Exists(dir))
            {
                InvokeOnUninstalled();
                return;
            }

            var answer = _plugin.PlayniteApi.Dialogs.ShowMessage(
                string.Format(QuiverLibraryPlugin.Loc("LOCQuiverStandaloneUninstallConfirm"), Game.Name, dir),
                Game.Name, MessageBoxButton.YesNo, MessageBoxImage.Warning);
            if (answer != MessageBoxResult.Yes)
            {
                throw new Exception(string.Format(QuiverLibraryPlugin.Loc("LOCQuiverStandaloneUninstallFailed"), Game.Name, QuiverLibraryPlugin.Loc("LOCQuiverWaitCancelled")));
            }

            try
            {
                Microsoft.VisualBasic.FileIO.FileSystem.DeleteDirectory(dir,
                    Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs,
                    Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin);
                Logger.Info($"Sent {dir} to the Recycle Bin ({Game.GameId}, outside Quiver).");
            }
            catch (Exception e)
            {
                Logger.Error(e, $"Cannot send {dir} to the Recycle Bin.");
                throw new Exception(string.Format(QuiverLibraryPlugin.Loc("LOCQuiverStandaloneUninstallFailed"), Game.Name, e.Message), e);
            }

            InvokeOnUninstalled();
        }
    }
}
