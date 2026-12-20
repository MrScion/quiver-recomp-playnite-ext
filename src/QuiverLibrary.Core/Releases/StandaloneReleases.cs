using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Runtime.Serialization;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Threading;

namespace QuiverLibrary.Core.Releases
{
    /// <summary>The release of an app outside Quiver that this extension installed (<see cref="StandaloneReleases.MarkerFileName"/>).</summary>
    [DataContract]
    public class InstalledRelease
    {
        [DataMember(Name = "tag", Order = 1)]
        public string Tag { get; set; }

        [DataMember(Name = "asset", Order = 2, EmitDefaultValue = false)]
        public string Asset { get; set; }

        /// <summary>When it was installed, or recognised as already there (ISO 8601, UTC).</summary>
        [DataMember(Name = "installed", Order = 3, EmitDefaultValue = false)]
        public string Installed { get; set; }

        /// <summary>True when the copy was there before and was only recognised as this release (see <see cref="StandaloneReleases.LooksLike"/>).</summary>
        [DataMember(Name = "recognised", Order = 4, EmitDefaultValue = false)]
        public bool Recognised { get; set; }
    }

    /// <summary>
    /// Installs and updates the apps outside Quiver Launcher from their GitHub releases: the release file chosen by the
    /// entry's pattern (a zip) is downloaded, checked against the SHA-256 GitHub gives for it, unpacked into a temporary
    /// folder beside the app and copied over the app's folder. Nothing in the app's folder is ever deleted, so the
    /// player's settings, saves and game data stay; a single top folder in the zip is left out.
    /// </summary>
    public static class StandaloneReleases
    {
        /// <summary>In the app's folder: which release this extension installed there.</summary>
        public const string MarkerFileName = ".playnite-release.json";

        /// <summary>
        /// A copy installed by hand, without <see cref="MarkerFileName"/>, is taken for a release when its program is no
        /// older than this before the release was published (its files are built shortly before).
        /// </summary>
        public static readonly TimeSpan BuildToPublishMargin = TimeSpan.FromDays(1);

        public static InstalledRelease ReadInstalled(string appDir)
        {
            if (string.IsNullOrWhiteSpace(appDir))
            {
                return null;
            }

            return QuiverJson.TryReadFile<InstalledRelease>(Path.Combine(appDir, MarkerFileName), out var release) &&
                   !string.IsNullOrWhiteSpace(release.Tag)
                ? release
                : null;
        }

        public static void WriteInstalled(string appDir, GitHubRelease release, GitHubAsset asset, bool recognised = false)
        {
            QuiverJson.WriteFile(Path.Combine(appDir, MarkerFileName), new InstalledRelease
            {
                Tag = release.Tag,
                Asset = asset?.Name,
                Installed = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ"),
                Recognised = recognised,
            });
        }

        /// <summary>The release's file matching <paramref name="pattern"/> (<c>*</c>, <c>?</c>, no case); null when none does.</summary>
        public static GitHubAsset PickAsset(GitHubRelease release, string pattern)
        {
            if (release?.Assets == null || string.IsNullOrWhiteSpace(pattern))
            {
                return null;
            }

            var regex = new Regex("^" + Regex.Escape(pattern.Trim()).Replace(@"\*", ".*").Replace(@"\?", ".") + "$", RegexOptions.IgnoreCase);
            return release.Assets.FirstOrDefault(a => a?.Name != null && regex.IsMatch(a.Name));
        }

        /// <summary>
        /// Whether a copy installed by hand (no <see cref="MarkerFileName"/>) is <paramref name="release"/>: its play program
        /// was written no earlier than <see cref="BuildToPublishMargin"/> before the release was published. False when either
        /// date is unknown.
        /// </summary>
        public static bool LooksLike(string playProgram, GitHubRelease release)
        {
            if (release?.PublishedUtc == null || string.IsNullOrWhiteSpace(playProgram) || !File.Exists(playProgram))
            {
                return false;
            }

            return File.GetLastWriteTimeUtc(playProgram) >= release.PublishedUtc.Value - BuildToPublishMargin;
        }

        /// <summary>Whether <paramref name="release"/> is newer than what is installed (any other tag counts as newer).</summary>
        public static bool IsUpdate(InstalledRelease installed, GitHubRelease release)
        {
            return release != null && !string.IsNullOrWhiteSpace(release.Tag) &&
                   (installed == null || !string.Equals(installed.Tag?.Trim(), release.Tag.Trim(), StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>
        /// Downloads <paramref name="asset"/> to <paramref name="file"/>, reporting the bytes done and the total (0 when
        /// unknown), and checks its SHA-256 when GitHub gave one. Throws when cancelled or when the file doesn't match.
        /// </summary>
        public static void Download(GitHubAsset asset, string file, Action<long, long> progress, CancellationToken token)
        {
            GitHubReleases.EnableTls12();
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            var request = GitHubReleases.Request(asset.Url);
            request.Timeout = (int)TimeSpan.FromMinutes(2).TotalMilliseconds;
            request.AutomaticDecompression = DecompressionMethods.None;
            using (token.Register(request.Abort))
            using (var response = (HttpWebResponse)request.GetResponse())
            using (var input = response.GetResponseStream())
            using (var output = new FileStream(file, FileMode.Create, FileAccess.Write))
            using (var sha = SHA256.Create())
            {
                var total = response.ContentLength > 0 ? response.ContentLength : asset.Size;
                var buffer = new byte[81920];
                long done = 0;
                int read;
                while ((read = input.Read(buffer, 0, buffer.Length)) > 0)
                {
                    token.ThrowIfCancellationRequested();
                    output.Write(buffer, 0, read);
                    sha.TransformBlock(buffer, 0, read, null, 0);
                    done += read;
                    progress?.Invoke(done, total);
                }

                sha.TransformFinalBlock(buffer, 0, 0);
                token.ThrowIfCancellationRequested();
                var hash = BitConverter.ToString(sha.Hash).Replace("-", string.Empty).ToLowerInvariant();
                if (asset.Sha256 != null && hash != asset.Sha256)
                {
                    throw new InvalidDataException($"{asset.Name} does not match the SHA-256 GitHub gives for it ({hash}, expected {asset.Sha256}).");
                }
            }
        }

        /// <summary>
        /// Unpacks <paramref name="zipFile"/> over <paramref name="appDir"/> (created when missing): first into a temporary
        /// folder beside it, then file by file over the app's files. Returns the number of files written. Nothing is deleted
        /// from the app's folder. Entries that would land outside it are refused.
        /// </summary>
        public static int ExtractOver(string zipFile, string appDir, CancellationToken token)
        {
            var target = Path.GetFullPath(appDir).TrimEnd(Path.DirectorySeparatorChar);
            var staging = target + ".update-" + DateTime.UtcNow.ToString("yyyyMMddHHmmss");
            try
            {
                using (var stream = new FileStream(zipFile, FileMode.Open, FileAccess.Read, FileShare.Read))
                using (var zip = new ZipArchive(stream, ZipArchiveMode.Read))
                {
                    var files = zip.Entries.Where(e => !string.IsNullOrEmpty(e.Name)).ToList();
                    if (files.Count == 0)
                    {
                        throw new InvalidDataException("The release file has no files in it.");
                    }

                    var root = CommonRoot(zip.Entries.Select(e => e.FullName));
                    foreach (var entry in files)
                    {
                        token.ThrowIfCancellationRequested();
                        var relative = Relative(entry.FullName, root);
                        var path = Path.GetFullPath(Path.Combine(staging, relative));
                        if (!path.StartsWith(staging + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                        {
                            throw new InvalidDataException($"The release file has an entry outside its folder: {entry.FullName}");
                        }

                        Directory.CreateDirectory(Path.GetDirectoryName(path));
                        using (var input = entry.Open())
                        using (var output = new FileStream(path, FileMode.Create, FileAccess.Write))
                        {
                            input.CopyTo(output);
                        }

                        File.SetLastWriteTime(path, entry.LastWriteTime.DateTime);
                    }
                }

                token.ThrowIfCancellationRequested();
                Directory.CreateDirectory(target);
                var written = 0;
                foreach (var file in Directory.EnumerateFiles(staging, "*", SearchOption.AllDirectories))
                {
                    var destination = target + file.Substring(staging.Length);
                    Directory.CreateDirectory(Path.GetDirectoryName(destination));
                    File.Copy(file, destination, true);
                    written++;
                }

                return written;
            }
            finally
            {
                TryDelete(staging);
            }
        }

        /// <summary>The one top folder every entry of a zip is in ("Game-1.0/…"); null when there isn't one.</summary>
        public static string CommonRoot(IEnumerable<string> entryNames)
        {
            string root = null;
            foreach (var name in entryNames.Select(n => n.Replace('\\', '/')).Where(n => n.Length > 0))
            {
                var slash = name.IndexOf('/');
                if (slash <= 0)
                {
                    return null; // a file at the top
                }

                var first = name.Substring(0, slash);
                if (root == null)
                {
                    root = first;
                }
                else if (!string.Equals(root, first, StringComparison.OrdinalIgnoreCase))
                {
                    return null;
                }
            }

            return root;
        }

        private static string Relative(string entryName, string root)
        {
            var name = entryName.Replace('\\', '/');
            if (root != null && name.StartsWith(root + "/", StringComparison.OrdinalIgnoreCase))
            {
                name = name.Substring(root.Length + 1);
            }

            return name.Replace('/', Path.DirectorySeparatorChar);
        }

        private static void TryDelete(string dir)
        {
            try
            {
                if (Directory.Exists(dir))
                {
                    Directory.Delete(dir, true);
                }
            }
            catch
            {
                // A leftover temporary folder is harmless; the next update uses a new name.
            }
        }
    }
}
