using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Runtime.Serialization;
using System.Text;
using System.Text.RegularExpressions;

namespace QuiverLibrary.Core.Releases
{
    /// <summary>A GitHub release: its tag, when it was published and its files.</summary>
    public class GitHubRelease
    {
        public string Tag { get; set; }

        /// <summary>When it was published (UTC); null when unknown.</summary>
        public DateTime? PublishedUtc { get; set; }

        public List<GitHubAsset> Assets { get; set; } = new List<GitHubAsset>();
    }

    public class GitHubAsset
    {
        public string Name { get; set; }

        public string Url { get; set; }

        /// <summary>The SHA-256 GitHub gives for the file (lower-case hex); null when it gives none (web pages, older releases).</summary>
        public string Sha256 { get; set; }

        public long Size { get; set; }
    }

    /// <summary>
    /// The latest release of a GitHub repository. GitHub's API is asked first; without a token it allows 60 requests an
    /// hour per address, shared with everything else on the PC (Quiver Launcher among them), so when it refuses, the
    /// release's web pages are read instead: <c>/releases/latest</c> redirects to the latest tag, whose
    /// <c>expanded_assets</c> page lists the files.
    /// </summary>
    public static class GitHubReleases
    {
        private const string UserAgent = "QuiverLibrary-Playnite";
        private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

        /// <summary>The latest release (no drafts or pre-releases, as GitHub's "latest"); throws when neither way works.</summary>
        public static GitHubRelease GetLatest(string repository)
        {
            var repo = NormalizeRepository(repository) ?? throw new ArgumentException("No GitHub repository.", nameof(repository));
            EnableTls12();
            try
            {
                return FromApi(repo);
            }
            catch (Exception api)
            {
                try
                {
                    return FromWeb(repo);
                }
                catch (Exception web)
                {
                    throw new InvalidOperationException($"Cannot read the latest release of {repo}: {api.Message} / {web.Message}", web);
                }
            }
        }

        /// <summary>"owner/repo" from that or a github.com address; null when it isn't one.</summary>
        public static string NormalizeRepository(string repository)
        {
            if (string.IsNullOrWhiteSpace(repository))
            {
                return null;
            }

            var value = repository.Trim().TrimEnd('/');
            const string github = "github.com/";
            var at = value.IndexOf(github, StringComparison.OrdinalIgnoreCase);
            if (at >= 0)
            {
                value = value.Substring(at + github.Length);
            }

            if (value.EndsWith(".git", StringComparison.OrdinalIgnoreCase))
            {
                value = value.Substring(0, value.Length - 4);
            }

            var parts = value.Split('/');
            return parts.Length == 2 && parts.All(p => Regex.IsMatch(p, @"^[A-Za-z0-9._-]+$")) ? value : null;
        }

        internal static void EnableTls12()
        {
            if ((ServicePointManager.SecurityProtocol & SecurityProtocolType.Tls12) == 0)
            {
                ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            }
        }

        internal static HttpWebRequest Request(string url)
        {
            var request = (HttpWebRequest)WebRequest.Create(url);
            request.UserAgent = UserAgent;
            request.Timeout = (int)Timeout.TotalMilliseconds;
            request.ReadWriteTimeout = (int)Timeout.TotalMilliseconds;
            request.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
            return request;
        }

        private static string GetText(string url, string accept = null)
        {
            var request = Request(url);
            if (accept != null)
            {
                request.Accept = accept;
            }

            using (var response = (HttpWebResponse)request.GetResponse())
            using (var reader = new StreamReader(response.GetResponseStream(), Encoding.UTF8))
            {
                return reader.ReadToEnd();
            }
        }

        private static GitHubRelease FromApi(string repo)
        {
            var json = GetText($"https://api.github.com/repos/{repo}/releases/latest", "application/vnd.github+json");
            return ParseApi(json);
        }

        /// <summary>GitHub's API answer for a release (<c>GET /repos/{owner}/{repo}/releases/latest</c>).</summary>
        public static GitHubRelease ParseApi(string json)
        {
            var api = QuiverJson.ReadText<ApiRelease>(json) ?? throw new InvalidDataException("Empty release.");
            if (string.IsNullOrWhiteSpace(api.TagName))
            {
                throw new InvalidDataException("The release has no tag.");
            }

            return new GitHubRelease
            {
                Tag = api.TagName.Trim(),
                PublishedUtc = ParseDate(api.PublishedAt),
                Assets = (api.Assets ?? new List<ApiAsset>())
                    .Where(a => a != null && !string.IsNullOrWhiteSpace(a.Name) && !string.IsNullOrWhiteSpace(a.Url))
                    .Select(a => new GitHubAsset { Name = a.Name, Url = a.Url, Size = a.Size, Sha256 = Sha256Of(a.Digest) })
                    .ToList(),
            };
        }

        private static GitHubRelease FromWeb(string repo)
        {
            var tag = LatestTagFromRedirect(repo);
            var escapedTag = Uri.EscapeDataString(tag);
            var assets = ParseExpandedAssets(GetText($"https://github.com/{repo}/releases/expanded_assets/{escapedTag}"), repo);
            DateTime? published = null;
            try
            {
                published = ParseTagPageDate(GetText($"https://github.com/{repo}/releases/tag/{escapedTag}"));
            }
            catch
            {
                // The date only helps to recognise a copy installed by hand; the files are what matter.
            }

            return new GitHubRelease { Tag = tag, PublishedUtc = published, Assets = assets };
        }

        /// <summary><c>https://github.com/{repo}/releases/latest</c> answers with a redirect to <c>…/releases/tag/{tag}</c>.</summary>
        private static string LatestTagFromRedirect(string repo)
        {
            var request = Request($"https://github.com/{repo}/releases/latest");
            request.AllowAutoRedirect = false;
            request.Method = "HEAD";
            HttpWebResponse response;
            try
            {
                response = (HttpWebResponse)request.GetResponse();
            }
            catch (WebException e) when (e.Response is HttpWebResponse r)
            {
                response = r;
            }

            using (response)
            {
                var location = response.Headers[HttpResponseHeader.Location];
                return TagFromLocation(location) ?? throw new InvalidDataException($"No latest release ({(int)response.StatusCode}).");
            }
        }

        public static string TagFromLocation(string location)
        {
            if (string.IsNullOrWhiteSpace(location))
            {
                return null;
            }

            var match = Regex.Match(location, @"/releases/tag/([^/?#]+)");
            return match.Success ? Uri.UnescapeDataString(match.Groups[1].Value) : null;
        }

        /// <summary>The files of an <c>expanded_assets</c> page: its links to <c>/{repo}/releases/download/{tag}/{file}</c>.</summary>
        public static List<GitHubAsset> ParseExpandedAssets(string html, string repo)
        {
            var assets = new List<GitHubAsset>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var pattern = "href=\"(/" + Regex.Escape(repo) + "/releases/download/[^\"/]+/([^\"/]+))\"";
            foreach (Match match in Regex.Matches(html ?? string.Empty, pattern, RegexOptions.IgnoreCase))
            {
                var name = Uri.UnescapeDataString(WebUtility.HtmlDecode(match.Groups[2].Value));
                if (seen.Add(name))
                {
                    assets.Add(new GitHubAsset { Name = name, Url = "https://github.com" + WebUtility.HtmlDecode(match.Groups[1].Value) });
                }
            }

            return assets;
        }

        public static DateTime? ParseTagPageDate(string html)
        {
            var match = Regex.Match(html ?? string.Empty, "<relative-time[^>]*datetime=\"([^\"]+)\"");
            return match.Success ? ParseDate(match.Groups[1].Value) : null;
        }

        private static DateTime? ParseDate(string value)
        {
            return DateTime.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var date)
                ? DateTime.SpecifyKind(date, DateTimeKind.Utc)
                : (DateTime?)null;
        }

        /// <summary>GitHub's <c>digest</c> (<c>sha256:&lt;hex&gt;</c>) as the bare hex; null for anything else.</summary>
        public static string Sha256Of(string digest)
        {
            if (string.IsNullOrWhiteSpace(digest))
            {
                return null;
            }

            var value = digest.Trim();
            const string prefix = "sha256:";
            if (!value.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                return null;
            }

            var hex = value.Substring(prefix.Length).ToLowerInvariant();
            return Regex.IsMatch(hex, "^[0-9a-f]{64}$") ? hex : null;
        }

        [DataContract]
        internal class ApiRelease
        {
            [DataMember(Name = "tag_name")]
            public string TagName { get; set; }

            [DataMember(Name = "published_at")]
            public string PublishedAt { get; set; }

            [DataMember(Name = "assets")]
            public List<ApiAsset> Assets { get; set; }
        }

        [DataContract]
        internal class ApiAsset
        {
            [DataMember(Name = "name")]
            public string Name { get; set; }

            [DataMember(Name = "browser_download_url")]
            public string Url { get; set; }

            [DataMember(Name = "size")]
            public long Size { get; set; }

            [DataMember(Name = "digest")]
            public string Digest { get; set; }
        }
    }
}
