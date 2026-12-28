using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace QuiverLibrary.Core.Achievements
{
    /// <summary>
    /// The CSV that the Playnite Achievements extension reads as a game's linked file (since its 4.3.0), or imports as
    /// its custom achievements (header and formats from its <c>CustomAchievementCsvFormat</c>).
    /// Unlock times are local, as it reads them.
    /// </summary>
    public static class PlayniteAchievementsCsv
    {
        public const string Header =
            "ID,Title,Description,Points,Trophy Type,Hidden,Rarity,Category,Progress,Progress Total,Unlocked,Unlock Time,Unlocked Icon,Locked Icon";

        public static string Build(IEnumerable<RecompAchievement> achievements)
        {
            var text = new StringBuilder();
            text.Append(Header).Append("\r\n");
            foreach (var a in achievements.Where(a => a != null))
            {
                var fields = new[]
                {
                    a.Id,
                    a.Name,
                    a.Description,
                    a.Points?.ToString(CultureInfo.InvariantCulture),
                    a.TrophyType,
                    a.Hidden ? "true" : "false",
                    null,
                    null,
                    null,
                    null,
                    a.Unlocked ? "true" : "false",
                    a.Unlocked && a.UnlockTime.HasValue ? a.UnlockTime.Value.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) : null,
                    a.IconPath,
                    null,
                };
                text.Append(string.Join(",", fields.Select(Escape))).Append("\r\n");
            }

            return text.ToString();
        }

        /// <summary>
        /// Writes the CSV only when it differs, and in one step: Playnite Achievements reads it while the game runs and
        /// must not find it half-written. False when it already was the same.
        /// </summary>
        public static bool WriteIfChanged(string path, string csv)
        {
            if (File.Exists(path) && File.ReadAllText(path) == csv)
            {
                return false;
            }

            var temp = path + ".tmp";
            File.WriteAllText(temp, csv, new UTF8Encoding(true));
            if (File.Exists(path))
            {
                File.Replace(temp, path, null);
            }
            else
            {
                File.Move(temp, path);
            }

            return true;
        }

        private static string Escape(string value)
        {
            var safe = value ?? "";
            if (safe.IndexOfAny(new[] { ',', ';', '\t', '"', '\r', '\n' }) < 0)
            {
                return safe;
            }

            return "\"" + safe.Replace("\"", "\"\"") + "\"";
        }
    }
}
