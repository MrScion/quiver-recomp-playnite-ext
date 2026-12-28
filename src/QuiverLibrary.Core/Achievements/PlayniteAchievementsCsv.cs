using System;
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

        private const string TimeFormat = "yyyy-MM-dd HH:mm:ss";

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
                    a.Unlocked && a.UnlockTime.HasValue ? a.UnlockTime.Value.ToString(TimeFormat, CultureInfo.InvariantCulture) : null,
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

        /// <summary>The unlocked achievements in a CSV of <see cref="Build"/>; empty without the file.</summary>
        public static List<KnownUnlock> ReadUnlocked(string path)
        {
            var unlocks = new List<KnownUnlock>();
            if (!File.Exists(path))
            {
                return unlocks;
            }

            var rows = Parse(File.ReadAllText(path));
            var header = rows.FirstOrDefault() ?? new List<string>();
            int id = header.IndexOf("ID"), title = header.IndexOf("Title"), unlocked = header.IndexOf("Unlocked"), time = header.IndexOf("Unlock Time");
            if (id < 0 || title < 0 || unlocked < 0 || time < 0)
            {
                return unlocks;
            }

            foreach (var row in rows.Skip(1).Where(r => r.Count == header.Count && r[unlocked] == "true"))
            {
                unlocks.Add(new KnownUnlock
                {
                    Id = row[id],
                    Name = row[title],
                    Time = DateTime.TryParseExact(row[time], TimeFormat, CultureInfo.InvariantCulture, DateTimeStyles.AssumeLocal, out var local) ? local : (DateTime?)null,
                });
            }

            return unlocks;
        }

        private static List<List<string>> Parse(string text)
        {
            var rows = new List<List<string>>();
            var row = new List<string>();
            var field = new StringBuilder();
            var quoted = false;
            for (var i = 0; i < text.Length; i++)
            {
                var c = text[i];
                if (quoted)
                {
                    if (c != '"')
                    {
                        field.Append(c);
                    }
                    else if (i + 1 < text.Length && text[i + 1] == '"')
                    {
                        field.Append('"');
                        i++;
                    }
                    else
                    {
                        quoted = false;
                    }
                }
                else if (c == '"')
                {
                    quoted = true;
                }
                else if (c == ',' || c == '\n')
                {
                    row.Add(field.ToString());
                    field.Clear();
                    if (c == '\n')
                    {
                        rows.Add(row);
                        row = new List<string>();
                    }
                }
                else if (c != '\r')
                {
                    field.Append(c);
                }
            }

            if (field.Length > 0 || row.Count > 0)
            {
                row.Add(field.ToString());
                rows.Add(row);
            }

            return rows;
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
