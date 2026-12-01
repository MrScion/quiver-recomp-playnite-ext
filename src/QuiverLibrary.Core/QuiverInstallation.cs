using System;
using System.IO;
using System.Linq;

namespace QuiverLibrary.Core
{
    /// <summary>
    /// Locates a Quiver Launcher install, version 3 or 4.
    /// <para>
    /// Quiver Launcher 3 (Velopack): <c>&lt;root&gt;\QuiverLauncher.exe</c> (stub), <c>&lt;root&gt;\Update.exe</c>,
    /// <c>&lt;root&gt;\.portable</c> and the real app in <c>&lt;root&gt;\current\</c>. It keeps its library
    /// (<c>apps.json</c>, <c>settings.json</c>, <c>Apps\</c>) in the root folder.
    /// </para>
    /// <para>
    /// Quiver Launcher 4 (Tauri, src-tauri/src/lib.rs): one program, with its files in <c>QUIVER_DATA</c>, else in
    /// <c>data</c> beside a portable copy (one with <c>portable.txt</c> next to it), else in the app data folder
    /// (<c>%APPDATA%\com.quiverlauncher.app</c>, the identifier of tauri.conf.json). It has no command line for
    /// installing, uninstalling or updating apps.
    /// </para>
    /// </summary>
    public sealed class QuiverInstallation
    {
        public const string ExeName = "QuiverLauncher.exe";
        public const string CurrentFolderName = "current";

        /// <summary>Beside a portable Quiver Launcher 4: its data is in <see cref="V4DataFolderName"/> there.</summary>
        public const string V4PortableMarker = "portable.txt";

        public const string V4DataFolderName = "data";

        /// <summary>Quiver Launcher 4's app data folder name (its Tauri identifier), in <c>%APPDATA%</c>.</summary>
        public const string V4Identifier = "com.quiverlauncher.app";

        /// <summary>
        /// Program names of Quiver Launcher 4: the portable zip's, then the installer's (Tauri names it after the product,
        /// or the Cargo package: NOT VERIFIED which one).
        /// </summary>
        public static readonly string[] V4ExeNames = { ExeName, "Quiver Launcher.exe", "quiver-launcher.exe" };

        /// <summary>The installer's default folder of Quiver Launcher 4, in <c>%LOCALAPPDATA%</c> (NOT VERIFIED).</summary>
        public const string V4DefaultFolderName = "Quiver Launcher";

        /// <summary>The folder the program is in (Velopack root for version 3).</summary>
        public string RootFolder { get; }

        /// <summary>Version 3's real app (<c>current\QuiverLauncher.exe</c>), used for its command line; null for version 4.</summary>
        public string CliExe { get; }

        /// <summary>What "Open Quiver Launcher" starts: version 3's Velopack stub when present, otherwise the app itself.</summary>
        public string LauncherExe { get; }

        /// <summary>Where Quiver keeps its files: version 3's root, or version 4's data folder.</summary>
        public string DataRoot { get; }

        public bool IsV4 { get; }

        /// <summary>
        /// For version 4: a Quiver Launcher 3 library left from before (its <c>apps.json</c>), which still knows the
        /// GitHub repository and mod sites of the apps; null when there is none.
        /// </summary>
        public string LegacyDataRoot { get; }

        private QuiverInstallation(string rootFolder, string dataRoot, string cliExe, string launcherExe, bool isV4, string legacyDataRoot)
        {
            RootFolder = rootFolder;
            DataRoot = dataRoot;
            CliExe = cliExe;
            LauncherExe = launcherExe;
            IsV4 = isV4;
            LegacyDataRoot = legacyDataRoot;
        }

        /// <summary>
        /// Resolves an install from a folder the user picked — the program's folder, version 3's <c>current\</c>
        /// subfolder, or the path of the program. Returns null when no Quiver executable is found there. Never throws.
        /// <paramref name="roamingAppData"/> and <paramref name="localAppData"/> find an installed version 4's data and
        /// the version 3 library it came from.
        /// </summary>
        public static QuiverInstallation FromPath(string path, string roamingAppData = null, string localAppData = null)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(path))
                {
                    return null;
                }

                var folder = Path.GetFullPath(path.Trim().Trim('"'));
                if (File.Exists(folder))
                {
                    folder = Path.GetDirectoryName(folder);
                }

                if (!Directory.Exists(folder))
                {
                    return null;
                }

                folder = folder.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                if (string.Equals(Path.GetFileName(folder), CurrentFolderName, StringComparison.OrdinalIgnoreCase))
                {
                    var parent = Path.GetDirectoryName(folder);
                    if (parent != null && (File.Exists(Path.Combine(parent, ExeName)) || File.Exists(Path.Combine(parent, "Update.exe"))))
                    {
                        folder = parent;
                    }
                }

                var rootExe = Path.Combine(folder, ExeName);
                var installedDataRoot = string.IsNullOrWhiteSpace(roamingAppData) ? null : Path.Combine(roamingAppData, V4Identifier);

                // A portable version 4 (the portable zip: QuiverLauncher.exe + portable.txt), even when it was unzipped
                // over a portable version 3, whose current\ then stays behind.
                if (File.Exists(rootExe) && File.Exists(Path.Combine(folder, V4PortableMarker)))
                {
                    return V4(folder, rootExe, Path.Combine(folder, V4DataFolderName), localAppData);
                }

                var appExe = Path.Combine(folder, CurrentFolderName, ExeName);
                if (File.Exists(appExe))
                {
                    return new QuiverInstallation(folder, folder, appExe, File.Exists(rootExe) ? rootExe : appExe, false, null);
                }

                // The installer's version 4, whose program isn't called QuiverLauncher.exe.
                var installedExe = V4ExeNames.Skip(1).Select(n => Path.Combine(folder, n)).FirstOrDefault(File.Exists);
                if (installedExe != null && installedDataRoot != null)
                {
                    return V4(folder, installedExe, installedDataRoot, localAppData);
                }

                if (File.Exists(rootExe))
                {
                    // Unpackaged version 3 (its data beside the exe), unless only version 4's data exists.
                    if (!File.Exists(Path.Combine(folder, QuiverLibraryData.AppsJsonFileName)) && installedDataRoot != null &&
                        File.Exists(Path.Combine(installedDataRoot, QuiverV4LibraryData.LibraryFileName)))
                    {
                        return V4(folder, rootExe, installedDataRoot, localAppData);
                    }

                    return new QuiverInstallation(folder, folder, rootExe, rootExe, false, null);
                }

                return null;
            }
            catch
            {
                return null;
            }
        }

        private static QuiverInstallation V4(string folder, string exe, string dataRoot, string localAppData)
        {
            // The version 3 library it came from: beside a portable copy, or version 3's default folder.
            var legacy = new[] { folder, string.IsNullOrWhiteSpace(localAppData) ? null : Path.Combine(localAppData, "QuiverLauncher") }
                .FirstOrDefault(d => d != null && File.Exists(Path.Combine(d, QuiverLibraryData.AppsJsonFileName)));
            return new QuiverInstallation(folder, dataRoot, null, exe, true, legacy);
        }

        /// <summary>The executable paths <see cref="FromPath"/> looks for, for error messages. Never throws.</summary>
        public static string[] SearchedExePaths(string path)
        {
            try
            {
                var folder = Path.GetFullPath(path.Trim().Trim('"')).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                return new[] { Path.Combine(folder, CurrentFolderName, ExeName) }
                    .Concat(V4ExeNames.Select(n => Path.Combine(folder, n)))
                    .ToArray();
            }
            catch
            {
                return new[] { path };
            }
        }

        /// <summary>
        /// The configured folder when set; otherwise Quiver Launcher 4's installer folder
        /// (<c>%LocalAppData%\Quiver Launcher</c>, NOT VERIFIED), then version 3's default per-user install
        /// (<c>%LocalAppData%\QuiverLauncher</c>). A configured folder is never silently replaced by a default, so a
        /// wrong path shows up as an error.
        /// </summary>
        public static QuiverInstallation Detect(string configuredPath, string localAppData, string roamingAppData = null)
        {
            if (!string.IsNullOrWhiteSpace(configuredPath))
            {
                return FromPath(configuredPath, roamingAppData, localAppData);
            }

            if (string.IsNullOrWhiteSpace(localAppData))
            {
                return null;
            }

            return FromPath(Path.Combine(localAppData, V4DefaultFolderName), roamingAppData, localAppData)
                   ?? FromPath(Path.Combine(localAppData, "QuiverLauncher"), roamingAppData, localAppData);
        }
    }
}
