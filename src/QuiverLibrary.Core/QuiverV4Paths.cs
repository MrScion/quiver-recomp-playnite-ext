using System;
using System.IO;
using System.Linq;

namespace QuiverLibrary.Core
{
    /// <summary>
    /// Paths in Quiver Launcher 4's files as Quiver reads them (version 4.3.0, apps/launcher/src-tauri/src/portable_paths.rs).
    /// A portable copy (<c>portable.txt</c> beside the program, its state in <c>&lt;root&gt;\data</c>) writes the paths
    /// inside its folder as relative ones (<c>"./Apps/Game"</c>, <c>/</c> separators) in <c>apps-folder.json</c>,
    /// <c>installs.json</c> (<c>dir</c>, <c>program</c>), <c>library.json</c> and <c>settings.json</c>; the rest stay
    /// absolute. Relative paths are read against the portable folder (or, when Quiver isn't portable, the data folder for
    /// <c>apps-folder.json</c> and the apps folder for <c>installs.json</c>); a Windows path from the drive's root
    /// (<c>"/Apps"</c>) is read against the base's drive.
    /// </summary>
    public static class QuiverV4Paths
    {
        public const string PortableMarkerFileName = "portable.txt";

        /// <summary>The portable copy's folder (the one holding <c>portable.txt</c> and <c>data</c>), or null.</summary>
        public static string PortableRoot(string dataRoot)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(dataRoot))
                {
                    return null;
                }

                var data = dataRoot.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                if (!string.Equals(Path.GetFileName(data), "data", StringComparison.OrdinalIgnoreCase))
                {
                    return null;
                }

                var parent = Path.GetDirectoryName(data);
                return parent != null && File.Exists(Path.Combine(parent, PortableMarkerFileName)) ? parent : null;
            }
            catch
            {
                return null;
            }
        }

        /// <summary>What relative paths of <c>apps-folder.json</c> and <c>settings.json</c> are read against.</summary>
        public static string BaseFor(string dataRoot) => PortableRoot(dataRoot) ?? dataRoot;

        /// <summary>A drive letter path (<c>C:\…</c>) or a network one (<c>\\server\…</c>).</summary>
        public static bool IsFullAbsolute(string raw)
        {
            if (string.IsNullOrEmpty(raw))
            {
                return false;
            }

            var drive = raw.Length >= 3 && char.IsLetter(raw[0]) && raw[1] == ':' && (raw[2] == '\\' || raw[2] == '/');
            return drive || raw.StartsWith(@"\\", StringComparison.Ordinal) || raw.StartsWith("//", StringComparison.Ordinal);
        }

        /// <summary><c>"."</c>, <c>".."</c>, <c>"./…"</c>, <c>"../…"</c> or a path from the drive's root (<c>"/Apps"</c>).</summary>
        public static bool IsExplicitRelative(string raw)
        {
            if (string.IsNullOrEmpty(raw))
            {
                return false;
            }

            return raw == "." || raw == ".." ||
                   raw.StartsWith("./", StringComparison.Ordinal) || raw.StartsWith(@".\", StringComparison.Ordinal) ||
                   raw.StartsWith("../", StringComparison.Ordinal) || raw.StartsWith(@"..\", StringComparison.Ordinal) ||
                   IsDriveRootRelative(raw);
        }

        private static bool IsDriveRootRelative(string raw) =>
            (raw.StartsWith("/", StringComparison.Ordinal) && !raw.StartsWith("//", StringComparison.Ordinal)) ||
            (raw.StartsWith(@"\", StringComparison.Ordinal) && !raw.StartsWith(@"\\", StringComparison.Ordinal));

        /// <summary>
        /// <paramref name="raw"/> as a full path: absolute paths as they are, relative ones against <paramref name="basePath"/>
        /// (<c>.</c> and <c>..</c> removed). Null when it is blank or can't be made absolute.
        /// </summary>
        public static string Resolve(string raw, string basePath)
        {
            var trimmed = raw?.Trim();
            if (string.IsNullOrEmpty(trimmed))
            {
                return null;
            }

            if (IsFullAbsolute(trimmed))
            {
                return trimmed;
            }

            if (string.IsNullOrWhiteSpace(basePath))
            {
                return null;
            }

            try
            {
                var start = basePath;
                var rest = trimmed;
                if (IsDriveRootRelative(trimmed))
                {
                    start = Path.GetPathRoot(basePath);
                    rest = trimmed.TrimStart('/', '\\');
                    if (string.IsNullOrEmpty(start))
                    {
                        return null;
                    }
                }

                var parts = rest.Split(new[] { '/', '\\' }, StringSplitOptions.RemoveEmptyEntries).Where(p => p != ".");
                var path = Path.GetFullPath(Path.Combine(new[] { start }.Concat(parts).ToArray()));
                return path.Length > 3 ? path.TrimEnd(Path.DirectorySeparatorChar) : path;
            }
            catch
            {
                return null;
            }
        }
    }
}
