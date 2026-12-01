using System;
using System.Linq;

namespace QuiverLibrary.Core
{
    /// <summary>
    /// Ways into Quiver Launcher 4 from outside (version 4.0.0): its links (<c>quiverlauncher://app/&lt;slug&gt;</c>,
    /// src-tauri/src/links.rs), which open an app's page (passed as the program's argument, a Quiver already open
    /// takes it over), and <c>--launch &lt;app id&gt;</c> (src-tauri/src/shortcut_play.rs), which plays an app through
    /// Quiver, as its desktop and Steam shortcuts do: Quiver syncs its saves first, starts the game, waits for it, and
    /// backs the saves up afterwards.
    /// </summary>
    public static class QuiverLinks
    {
        public const string Scheme = "quiverlauncher";

        public const string LaunchArgument = "--launch";

        /// <summary>An app's page in Quiver; Quiver's home for an app with no catalog slug (custom apps).</summary>
        public static string AppPage(string slug)
        {
            return IsSlug(slug) ? $"{Scheme}://app/{slug.Trim()}" : $"{Scheme}://";
        }

        /// <summary>An app's page on quiverlauncher.com; null for an app with no catalog slug.</summary>
        public static string WebsitePage(string slug)
        {
            return IsSlug(slug) ? $"https://quiverlauncher.com/apps/{slug.Trim()}" : null;
        }

        /// <summary>The arguments that play an app through Quiver.</summary>
        public static string LaunchArguments(string appId)
        {
            return $"{LaunchArgument} \"{appId.Replace("\"", string.Empty)}\"";
        }

        /// <summary>What Quiver takes as a slug (links.rs <c>slug_like</c>): nothing that reads as a path or an address.</summary>
        public static bool IsSlug(string slug)
        {
            if (string.IsNullOrWhiteSpace(slug))
            {
                return false;
            }

            var s = slug.Trim();
            return s.Length <= 200 && !s.StartsWith(".", StringComparison.Ordinal) &&
                   s.All(c => (c < 128 && char.IsLetterOrDigit(c)) || c == '-' || c == '_' || c == '.');
        }
    }
}
