using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace QuiverLibrary.Core.Achievements
{
    /// <summary>A PS3 game's trophies as RPCS3 keeps them.</summary>
    public class Rpcs3TrophySet
    {
        /// <summary>Its folder's name: "NPWR01541_00".</summary>
        public string Id { get; set; }

        public string Title { get; set; }

        /// <summary>The names of each trophy, one per language file.</summary>
        public Dictionary<int, HashSet<string>> Names { get; } = new Dictionary<int, HashSet<string>>();

        /// <summary>Unlocked trophies and their local time.</summary>
        public Dictionary<int, DateTime?> Unlocks { get; set; } = new Dictionary<int, DateTime?>();
    }

    /// <summary>
    /// Reads the trophies of the RPCS3 emulator (never writes them), for a save moved from the PS3 game to its Xbox 360
    /// recomp: both versions share the achievements' names. Layout: <c>dev_hdd0\home\&lt;user&gt;\trophy\&lt;id&gt;</c>, with
    /// <c>TROPCONF.SFM</c>/<c>TROP_*.SFM</c> (XML) and <c>TROPUSR.DAT</c> (RPCS3's <c>Loader/TROPUSR.h</c>, big-endian).
    /// </summary>
    public static class Rpcs3Trophies
    {
        private const uint UserFileMagic = 0x818F54AD;
        private const uint StateTable = 6;
        private const int EntryHeader = 16;

        /// <summary>An earlier time is a clock that wasn't set.</summary>
        private static readonly DateTime Ps3Era = new DateTime(2006, 1, 1);

        /// <summary>A trophy set is the game's when it has this part of its achievements by name, and at least a few.</summary>
        private const double MatchingPart = 0.8;
        private const int MatchingMinimum = 5;

        private static readonly Regex SetFolder = new Regex(@"^NPWR\d+_\d+$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex Trophy = new Regex(@"<trophy\s[^>]*?\bid=""(\d+)""[^>]*>(.*?)</trophy>", RegexOptions.Singleline | RegexOptions.Compiled);
        private static readonly Regex Name = new Regex(@"<name>(.*?)</name>", RegexOptions.Singleline | RegexOptions.Compiled);
        private static readonly Regex TitleName = new Regex(@"<title-name>(.*?)</title-name>", RegexOptions.Singleline | RegexOptions.Compiled);

        /// <summary>The active user's trophy folder of the RPCS3 in <paramref name="emulatorDir"/>, or null.</summary>
        public static string FindTrophyFolder(string emulatorDir)
        {
            if (string.IsNullOrWhiteSpace(emulatorDir) || !Directory.Exists(emulatorDir))
            {
                return null;
            }

            var portable = Path.Combine(emulatorDir, "portable");
            var root = Directory.Exists(portable) ? portable : emulatorDir;
            var folder = Path.Combine(DevHdd0(root), "home", ActiveUser(root), "trophy");
            return Directory.Exists(folder) ? folder : null;
        }

        private static string DevHdd0(string root)
        {
            var file = new[] { Path.Combine(root, "config", "vfs.yml"), Path.Combine(root, "vfs.yml") }.FirstOrDefault(File.Exists);
            string emulatorDir = null, value = null;
            foreach (var line in file == null ? new string[0] : File.ReadAllLines(file))
            {
                emulatorDir = YamlValue(line, "$(EmulatorDir)") ?? emulatorDir;
                value = YamlValue(line, "/dev_hdd0/") ?? value;
            }

            if (string.IsNullOrEmpty(value))
            {
                return Path.Combine(root, "dev_hdd0");
            }

            const string variable = "$(EmulatorDir)";
            emulatorDir = string.IsNullOrEmpty(emulatorDir) ? root : emulatorDir;
            value = value.StartsWith(variable, StringComparison.OrdinalIgnoreCase) ? value.Substring(variable.Length).TrimStart('/', '\\') : value;
            return Path.GetFullPath(Path.Combine(emulatorDir, value));
        }

        private static string YamlValue(string line, string key)
        {
            foreach (var start in new[] { key + ":", "\"" + key + "\":" })
            {
                if (line.StartsWith(start, StringComparison.OrdinalIgnoreCase))
                {
                    return line.Substring(start.Length).Trim().Trim('"', '\'');
                }
            }

            return null;
        }

        private static string ActiveUser(string root)
        {
            const string usual = "00000001";
            var file = Path.Combine(root, "GuiConfigs", "persistent_settings.dat");
            if (!File.Exists(file))
            {
                return usual;
            }

            var user = File.ReadAllLines(file)
                .Select(l => l.Split(new[] { '=' }, 2))
                .Where(p => p.Length == 2 && p[0].Trim() == "active_user")
                .Select(p => p[1].Trim())
                .FirstOrDefault();
            return user != null && Regex.IsMatch(user, @"^\d{8}$") ? user : usual;
        }

        /// <summary>The trophy sets with something unlocked; one that can't be read is left out.</summary>
        public static List<Rpcs3TrophySet> ReadUnlockedSets(string trophyFolder)
        {
            var sets = new List<Rpcs3TrophySet>();
            foreach (var dir in Directory.GetDirectories(trophyFolder).Where(d => SetFolder.IsMatch(Path.GetFileName(d))))
            {
                try
                {
                    var userFile = Path.Combine(dir, "TROPUSR.DAT");
                    var unlocks = File.Exists(userFile) ? ReadUnlocks(File.ReadAllBytes(userFile)) : null;
                    if (unlocks == null || unlocks.Count == 0)
                    {
                        continue;
                    }

                    var set = new Rpcs3TrophySet { Id = Path.GetFileName(dir), Unlocks = unlocks };
                    foreach (var file in Directory.GetFiles(dir, "TROP*.SFM"))
                    {
                        AddNames(set, File.ReadAllText(file, Encoding.UTF8));
                    }

                    sets.Add(set);
                }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is InvalidDataException)
                {
                }
            }

            return sets;
        }

        private static void AddNames(Rpcs3TrophySet set, string xml)
        {
            var title = TitleName.Match(xml);
            if (set.Title == null && title.Success)
            {
                set.Title = WebUtility.HtmlDecode(title.Groups[1].Value).Trim();
            }

            foreach (Match trophy in Trophy.Matches(xml))
            {
                var name = Name.Match(trophy.Groups[2].Value);
                if (!name.Success || !int.TryParse(trophy.Groups[1].Value, out var id))
                {
                    continue;
                }

                if (!set.Names.TryGetValue(id, out var names))
                {
                    set.Names[id] = names = new HashSet<string>();
                }

                names.Add(WebUtility.HtmlDecode(name.Groups[1].Value).Trim());
            }
        }

        /// <summary>Unlocked trophies in a TROPUSR.DAT, with their local time (microseconds since year 1, UTC, in the file).</summary>
        public static Dictionary<int, DateTime?> ReadUnlocks(byte[] file)
        {
            if (file.Length < 0x30 || Xex.U32(file, 0) != UserFileMagic)
            {
                throw new InvalidDataException("Not a TROPUSR.DAT.");
            }

            var unlocks = new Dictionary<int, DateTime?>();
            var tables = Xex.U32(file, 8);
            for (var t = 0; t < tables && 0x30 + (t + 1) * 0x20 <= file.Length; t++)
            {
                var header = 0x30 + t * 0x20;
                if (Xex.U32(file, header) != StateTable)
                {
                    continue;
                }

                var size = Xex.U32(file, header + 4) + (long)EntryHeader;
                var count = Xex.U32(file, header + 12);
                var offset = (long)U64(file, header + 16);
                for (var i = 0L; i < count; i++)
                {
                    var at = offset + i * size;
                    if (at < 0 || size < EntryHeader + 32 || at + size > file.Length)
                    {
                        throw new InvalidDataException("Damaged TROPUSR.DAT.");
                    }

                    if (Xex.U32(file, (int)at + EntryHeader + 4) == 0)
                    {
                        continue;
                    }

                    var time = U64(file, (int)at + EntryHeader + 24);
                    unlocks[(int)Xex.U32(file, (int)at + EntryHeader)] = time > (ulong)Ps3Era.Ticks / 10 && time < (ulong)DateTime.MaxValue.Ticks / 10
                        ? new DateTime((long)time * 10, DateTimeKind.Utc).ToLocalTime()
                        : (DateTime?)null;
                }
            }

            return unlocks;
        }

        private static ulong U64(byte[] b, int at) => (ulong)Xex.U32(b, at) << 32 | Xex.U32(b, at + 4);

        /// <summary>
        /// The set of the same game (the one sharing most names) and its unlocked trophies as the game's achievements;
        /// null when no set is the game's. A name that isn't one achievement and one trophy is left out, not guessed.
        /// </summary>
        /// <param name="names">Each achievement's names, in every language the game has.</param>
        public static List<KnownUnlock> Match(IEnumerable<Rpcs3TrophySet> sets, IDictionary<string, List<string>> names, out Rpcs3TrophySet found)
        {
            found = null;
            Dictionary<int, string> best = null;
            foreach (var set in sets)
            {
                var pairs = Pairs(set, names);
                if (pairs.Count >= MatchingMinimum && pairs.Count >= names.Count * MatchingPart && (best == null || pairs.Count > best.Count))
                {
                    best = pairs;
                    found = set;
                }
            }

            var unlocks = found?.Unlocks;
            return best?.Where(p => unlocks.ContainsKey(p.Key))
                .Select(p => new KnownUnlock { Id = p.Value, Time = unlocks[p.Key] })
                .ToList();
        }

        /// <summary>Trophy → achievement, for the names that say so without doubt.</summary>
        private static Dictionary<int, string> Pairs(Rpcs3TrophySet set, IDictionary<string, List<string>> names)
        {
            var byName = new Dictionary<string, HashSet<string>>();
            foreach (var achievement in names)
            {
                foreach (var name in achievement.Value.Select(Normalize).Where(n => n.Length > 0))
                {
                    if (!byName.TryGetValue(name, out var ids))
                    {
                        byName[name] = ids = new HashSet<string>();
                    }

                    ids.Add(achievement.Key);
                }
            }

            var pairs = new Dictionary<int, string>();
            foreach (var trophy in set.Names)
            {
                var ids = trophy.Value.Select(Normalize).Where(byName.ContainsKey).SelectMany(n => byName[n]).Distinct().ToList();
                if (ids.Count == 1)
                {
                    pairs[trophy.Key] = ids[0];
                }
            }

            foreach (var repeated in pairs.GroupBy(p => p.Value).Where(g => g.Count() > 1).ToList())
            {
                foreach (var pair in repeated)
                {
                    pairs.Remove(pair.Key);
                }
            }

            return pairs;
        }

        private static string Normalize(string name)
        {
            return new string((name ?? "").Normalize(NormalizationForm.FormKC).ToLowerInvariant().Where(char.IsLetterOrDigit).ToArray());
        }
    }
}
