using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using QuiverLibrary.Core.Executables;

namespace QuiverLibrary.Core.Achievements
{
    /// <summary>
    /// The ReXGlue runtime's achievements (Xbox 360 recompilations). It keeps the unlocked ones in
    /// <c>&lt;user data&gt;\achievements\&lt;title id&gt;.toml</c>: a <c>[unlocked.&lt;id&gt;]</c> table with
    /// <c>filetime = &lt;Windows FILETIME&gt;</c> for each (seen in SF3 3rd Strike Online Edition and Spider-Man: Edge
    /// of Time, 2026-11-05). The names are only inside the game's <c>.xex</c>; Xbox Live Arcade games also bring an
    /// <c>ArcadeInfo.xml</c> listing every achievement's id and icon.
    /// </summary>
    public static class ReXGlueAchievements
    {
        private static readonly Regex Table = new Regex(@"^\s*\[\s*unlocked\.(\d+)\s*\]\s*$", RegexOptions.Compiled);
        private static readonly Regex FileTime = new Regex(@"^\s*filetime\s*=\s*(\d+)\s*$", RegexOptions.Compiled);

        /// <summary>The last of the Xbox 360 languages (Xenia's <c>XLanguage</c>).</summary>
        private const int LastLanguage = 17;

        /// <summary>Unlocked achievement ids and their local unlock time (null when the file has none).</summary>
        public static Dictionary<int, DateTime?> ReadUnlocks(string tomlPath)
        {
            var unlocks = new Dictionary<int, DateTime?>();
            int? current = null;
            foreach (var line in File.ReadAllLines(tomlPath))
            {
                var table = Table.Match(line);
                if (table.Success)
                {
                    current = int.Parse(table.Groups[1].Value, CultureInfo.InvariantCulture);
                    unlocks[current.Value] = null;
                    continue;
                }

                if (line.TrimStart().StartsWith("[", StringComparison.Ordinal))
                {
                    current = null;
                    continue;
                }

                var time = FileTime.Match(line);
                if (current.HasValue && time.Success && long.TryParse(time.Groups[1].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var fileTime) && fileTime > 0)
                {
                    try
                    {
                        unlocks[current.Value] = DateTime.FromFileTimeUtc(fileTime).ToLocalTime();
                    }
                    catch (ArgumentOutOfRangeException)
                    {
                    }
                }
            }

            return unlocks;
        }

        /// <summary>
        /// Gives the game back the unlocks its file lacks, and the first time to those it has with a later one. The rest of
        /// the file stays as it is; the old one is copied to <paramref name="backupPath"/> first. Returns how many changed:
        /// 0 also for a file in another format, which isn't touched. Only with the game closed: it writes its own list over.
        /// </summary>
        public static int RestoreUnlocks(string tomlPath, IEnumerable<RecompAchievement> achievements, string backupPath)
        {
            var exists = File.Exists(tomlPath);
            var lines = exists ? File.ReadAllLines(tomlPath).ToList() : new List<string> { "# Achievement unlock state - managed by ReXGlue runtime" };
            if (lines.Any(l => l.Trim().Length > 0 && !l.TrimStart().StartsWith("#", StringComparison.Ordinal) && !Table.IsMatch(l) && !FileTime.IsMatch(l)))
            {
                return 0;
            }

            var inGame = exists ? ReadUnlocks(tomlPath) : new Dictionary<int, DateTime?>();
            var changed = 0;
            foreach (var achievement in achievements.Where(a => a.Unlocked))
            {
                if (!int.TryParse(achievement.Id, NumberStyles.None, CultureInfo.InvariantCulture, out var id) || id == 0)
                {
                    continue;
                }

                var known = inGame.TryGetValue(id, out var gameTime);
                if (known && !AchievementUnlocks.IsEarlier(achievement.UnlockTime, gameTime))
                {
                    continue;
                }

                // Without a time the game would put the current one each time it starts.
                var value = "filetime = " + (achievement.UnlockTime ?? DateTime.Now).ToUniversalTime().ToFileTimeUtc().ToString(CultureInfo.InvariantCulture);
                if (known)
                {
                    var table = lines.FindIndex(l => Table.Match(l).Groups[1].Value == id.ToString(CultureInfo.InvariantCulture));
                    var next = lines.FindIndex(table + 1, l => l.TrimStart().StartsWith("[", StringComparison.Ordinal));
                    var time = lines.FindIndex(table + 1, (next < 0 ? lines.Count : next) - table - 1, l => FileTime.IsMatch(l));
                    if (time >= 0)
                    {
                        lines[time] = value;
                    }
                    else
                    {
                        lines.Insert(table + 1, value);
                    }
                }
                else
                {
                    if (lines[lines.Count - 1].Trim().Length > 0)
                    {
                        lines.Add("");
                    }

                    lines.Add("[unlocked." + id.ToString(CultureInfo.InvariantCulture) + "]");
                    lines.Add(value);
                }

                changed++;
            }

            if (changed == 0)
            {
                return 0;
            }

            Directory.CreateDirectory(Path.GetDirectoryName(tomlPath));
            var temp = tomlPath + ".tmp";
            File.WriteAllText(temp, string.Join("\n", lines) + "\n");
            if (exists)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(backupPath));
                File.Copy(tomlPath, backupPath, true);
                File.Replace(temp, tomlPath, null);
            }
            else
            {
                File.Move(temp, tomlPath);
            }

            return changed;
        }

        /// <summary>
        /// The names of each achievement the game defines, in all its languages; empty when its program can't be read.
        /// </summary>
        public static Dictionary<string, List<string>> Names(string appDir, string titleId, AchievementReadOptions options)
        {
            var names = new Dictionary<string, List<string>>();
            // Also puts the achievements' data in the cache.
            if (FromGame(appDir, titleId, options) == null)
            {
                return names;
            }

            var xdbf = new Xdbf(ReadXdbf(appDir, titleId, options));
            foreach (var language in Enumerable.Range(1, LastLanguage).Where(l => xdbf.Strings(l).Count > 0))
            {
                foreach (var achievement in xdbf.Achievements(language).Where(a => !string.IsNullOrWhiteSpace(a.Name)))
                {
                    var id = achievement.Id.ToString(CultureInfo.InvariantCulture);
                    if (!names.TryGetValue(id, out var list))
                    {
                        names[id] = list = new List<string>();
                    }

                    list.Add(achievement.Name);
                }
            }

            return names;
        }

        /// <summary>Every achievement id an <c>ArcadeInfo.xml</c> lists, with its icon's full path when that file exists.</summary>
        public static Dictionary<int, string> ReadArcadeInfo(string arcadeInfoPath)
        {
            var icons = new Dictionary<int, string>();
            var dir = Path.GetDirectoryName(arcadeInfoPath);
            var xml = XDocument.Load(arcadeInfoPath);
            // The default TitleInfo (no locale) lists the achievements.
            foreach (var element in xml.Descendants().Where(e => e.Name.LocalName == "AchievementInfo"))
            {
                if (!int.TryParse((string)element.Attribute("ID"), NumberStyles.None, CultureInfo.InvariantCulture, out var id) || icons.ContainsKey(id))
                {
                    continue;
                }

                var image = (string)element.Attribute("ImagePath");
                var path = string.IsNullOrWhiteSpace(image) ? null : Path.Combine(dir, image);
                icons[id] = path != null && File.Exists(path) ? path : null;
            }

            return icons;
        }

        /// <summary>
        /// The achievements of an app. From the game's XDBF when its <c>.xex</c> can be read (names, descriptions,
        /// gamerscore and icons); otherwise those its <c>ArcadeInfo.xml</c> lists, with placeholder names
        /// (<see cref="AchievementReadOptions.PlaceholderName"/>). Plus, either way, any other unlocked one.
        /// </summary>
        public static List<RecompAchievement> Read(string tomlPath, string appDir, AchievementReadOptions options)
        {
            return Read(tomlPath, Path.GetFileNameWithoutExtension(tomlPath), appDir, options);
        }

        /// <param name="tomlPath">Null before the first unlock: every achievement is locked.</param>
        public static List<RecompAchievement> Read(string tomlPath, string titleId, string appDir, AchievementReadOptions options)
        {
            options = options ?? new AchievementReadOptions();
            var unlocks = tomlPath == null ? new Dictionary<int, DateTime?>() : ReadUnlocks(tomlPath);
            var fromGame = FromGame(appDir, titleId, options);
            if (fromGame != null)
            {
                foreach (var a in fromGame)
                {
                    var id = int.Parse(a.Id, CultureInfo.InvariantCulture);
                    a.Unlocked = unlocks.ContainsKey(id);
                    a.UnlockTime = unlocks.TryGetValue(id, out var time) ? time : null;
                }

                var format = string.IsNullOrWhiteSpace(options.PlaceholderName) ? "Achievement {0}" : options.PlaceholderName;
                var known = new HashSet<string>(fromGame.Select(a => a.Id));
                fromGame.AddRange(unlocks.Keys
                    .Where(id => !known.Contains(id.ToString(CultureInfo.InvariantCulture)))
                    .OrderBy(id => id)
                    .Select(id => new RecompAchievement
                    {
                        Id = id.ToString(CultureInfo.InvariantCulture),
                        Name = string.Format(CultureInfo.CurrentCulture, format, id),
                        Unlocked = true,
                        UnlockTime = unlocks[id],
                    }));
                return fromGame;
            }

            return FromArcadeInfo(unlocks, appDir, options.PlaceholderName);
        }

        /// <summary>
        /// The achievements the game defines (its XDBF, the <c>.xex</c> resource named after the title id), or null when
        /// it can't be read (no <c>default.xex</c>, LZX compression, ...). The XDBF and the icons are kept in
        /// <see cref="AchievementReadOptions.CacheDir"/>, so the program is decrypted once.
        /// </summary>
        public static List<RecompAchievement> FromGame(string appDir, string titleId, AchievementReadOptions options)
        {
            try
            {
                var xdbfBytes = ReadXdbf(appDir, titleId, options);
                if (xdbfBytes == null)
                {
                    return null;
                }

                var xdbf = new Xdbf(xdbfBytes);
                var spa = xdbf.Achievements(options.Language);
                if (spa.Count == 0)
                {
                    return null;
                }

                var iconDir = string.IsNullOrWhiteSpace(options.CacheDir) ? null : Path.Combine(options.CacheDir, titleId);
                return spa.Select(a => new RecompAchievement
                {
                    Id = a.Id.ToString(CultureInfo.InvariantCulture),
                    Name = a.Name,
                    Description = string.IsNullOrEmpty(a.Description) ? a.LockedDescription : a.Description,
                    Points = a.Gamerscore,
                    IconPath = SaveIcon(xdbf, a.ImageId, iconDir),
                }).ToList();
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is InvalidDataException ||
                                      e is NotSupportedException || e is ArgumentException ||
                                      e is System.Security.Cryptography.CryptographicException)
            {
                return null;
            }
        }

        /// <summary>The game's achievements data, from the cache or its <c>default.xex</c>; null when it has none.</summary>
        private static byte[] ReadXdbf(string appDir, string titleId, AchievementReadOptions options)
        {
            var cached = string.IsNullOrWhiteSpace(options.CacheDir) ? null : Path.Combine(options.CacheDir, titleId + ".xdbf");
            if (cached != null && File.Exists(cached))
            {
                return File.ReadAllBytes(cached);
            }

            var xex = string.IsNullOrWhiteSpace(appDir) ? null : ExecutablePlanner.FindInSubfolders(appDir, "default.xex");
            var bytes = xex == null ? null : Xex.ReadResource(File.ReadAllBytes(xex), titleId);
            if (bytes != null && cached != null)
            {
                Directory.CreateDirectory(options.CacheDir);
                File.WriteAllBytes(cached, bytes);
            }

            return bytes;
        }

        /// <summary>Writes an XDBF image as <c>&lt;id&gt;.png</c> once; its path, or null.</summary>
        private static string SaveIcon(Xdbf xdbf, uint imageId, string iconDir)
        {
            if (iconDir == null)
            {
                return null;
            }

            var path = Path.Combine(iconDir, imageId.ToString(CultureInfo.InvariantCulture) + ".png");
            if (!File.Exists(path))
            {
                var png = xdbf.Image(imageId);
                if (png == null)
                {
                    return null;
                }

                Directory.CreateDirectory(iconDir);
                File.WriteAllBytes(path, png);
            }

            return path;
        }

        /// <summary>The achievements an <c>ArcadeInfo.xml</c> lists plus the other unlocked ones, with placeholder names.</summary>
        private static List<RecompAchievement> FromArcadeInfo(Dictionary<int, DateTime?> unlocks, string appDir, string placeholderName)
        {
            var icons = new Dictionary<int, string>();
            var arcadeInfo = string.IsNullOrWhiteSpace(appDir) ? null : ExecutablePlanner.FindInSubfolders(appDir, "ArcadeInfo.xml");
            if (arcadeInfo != null)
            {
                try
                {
                    icons = ReadArcadeInfo(arcadeInfo);
                }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is System.Xml.XmlException)
                {
                }
            }

            var format = string.IsNullOrWhiteSpace(placeholderName) ? "Achievement {0}" : placeholderName;
            return icons.Keys.Union(unlocks.Keys)
                .OrderBy(id => id)
                .Select(id => new RecompAchievement
                {
                    Id = id.ToString(CultureInfo.InvariantCulture),
                    Name = string.Format(CultureInfo.CurrentCulture, format, id),
                    Unlocked = unlocks.ContainsKey(id),
                    UnlockTime = unlocks.TryGetValue(id, out var time) ? time : null,
                    IconPath = icons.TryGetValue(id, out var icon) ? icon : null,
                })
                .ToList();
        }
    }
}
