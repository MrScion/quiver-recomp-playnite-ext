using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;

namespace QuiverLibrary.Core.Executables
{
    /// <summary>
    /// <c>recomplauncher.json</c>, the setup file some ports ship for launchers (format 1, schema at
    /// recomplauncher.com/schema/recomplauncher.json), read as Quiver Launcher 4.3 reads it (apps/launcher/src-tauri/src/
    /// port_setup.rs, port_config.rs): <c>start</c> (the game's program, its arguments and environment), <c>prepare.done</c>
    /// (the files the port's setup step leaves) and <c>saves</c>. It stands in for an executables database entry for apps
    /// that have none (<see cref="ToEntry"/>).
    /// <para>
    /// Places in it: <c>{install}</c> = the app's folder, <c>{data}</c> = its <c>recompdata</c> folder, <c>{documents}</c>,
    /// <c>{home}</c>, <c>{local}</c> (LocalAppData) and <c>{config}</c> (AppData). An argument with the player's copy
    /// (<c>{input:…}</c>, the older <c>{game}</c>) is left out with the option before it, as Quiver does: the port keeps the
    /// copy its setup step was given. Every program gets <c>RECOMPLAUNCHER=1</c> (a port skips its own launcher window
    /// with it), <c>RECOMPLAUNCHER_DATA</c> and <c>RECOMPLAUNCHER_MODE=desktop</c>.
    /// </para>
    /// <para>
    /// All of that only when the app has a <c>recompdata</c> folder (<see cref="UsesDataFolder"/>), that is, when it was
    /// set up the launcher's way. A port set up with its own program (Pokémon Legends: Arceus, Arceuszada) keeps its data
    /// in its own folder and knows nothing of <c>recompdata</c>: there <c>{data}</c> is the app's folder and the launcher's
    /// variables are left out, so it finds its game files and saves where they are.
    /// </para>
    /// </summary>
    public class RecompLauncherFile
    {
        public const string FileName = "recomplauncher.json";
        public const string DataFolderName = "recompdata";
        public const string DataVariable = "RECOMPLAUNCHER_DATA";
        private const long MaxLength = 1 << 20;

        private static readonly string[] ReservedVariables =
        {
            "PATH", "HOME", "USER", "SHELL", "TEMP", "TMP", "TMPDIR", "PWD", "LANG", "DISPLAY", "SYSTEMROOT", "WINDIR",
            "COMSPEC", "APPDATA", "LOCALAPPDATA", "USERPROFILE",
        };

        private static readonly string[] ReservedPrefixes = { "XDG_", "LD_", "DYLD_", "WINE", "PROTON_", "STEAM_", "QUIVER_", "RECOMPLAUNCHER" };

        public List<string> StartPrograms { get; private set; } = new List<string>();
        public List<string> StartArguments { get; private set; } = new List<string>();
        public List<KeyValuePair<string, string>> StartEnvironment { get; private set; } = new List<KeyValuePair<string, string>>();
        public List<string> PreparePrograms { get; private set; } = new List<string>();
        public List<string> PrepareArguments { get; private set; } = new List<string>();
        public List<string> PrepareDone { get; private set; } = new List<string>();
        public List<string> Saves { get; private set; } = new List<string>();
        public string Name { get; private set; }
        public string Repository { get; private set; }

        /// <summary>The app folder's file, or null when there is none or it isn't format 1.</summary>
        public static RecompLauncherFile Read(string appDir)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(appDir))
                {
                    return null;
                }

                var path = Path.Combine(appDir, FileName);
                var info = new FileInfo(path);
                if (!info.Exists || info.Length > MaxLength)
                {
                    return null;
                }

                return Parse(File.ReadAllText(path, Encoding.UTF8));
            }
            catch
            {
                return null;
            }
        }

        public static RecompLauncherFile Parse(string text)
        {
            try
            {
                var serializer = new JavaScriptSerializer { MaxJsonLength = (int)MaxLength * 2 };
                if (!(serializer.DeserializeObject(text?.TrimStart('\uFEFF') ?? string.Empty) is Dictionary<string, object> root) ||
                    !(Get(root, "format") is int format) || format != 1)
                {
                    return null;
                }

                var start = Get(root, "start") as Dictionary<string, object>;
                var prepare = Get(root, "prepare") as Dictionary<string, object>;
                var file = new RecompLauncherFile
                {
                    Name = Get(root, "name") as string,
                    Repository = Get(root, "repo") as string,
                    StartPrograms = Strings(Get(start, "program")),
                    StartArguments = Strings(Get(start, "args")),
                    PreparePrograms = Strings(Get(prepare, "program")),
                    PrepareArguments = Strings(Get(prepare, "args")),
                    PrepareDone = Strings(Get(prepare, "done")),
                    Saves = Strings(Get(root, "saves")),
                };
                if (file.Saves.Count == 0 && Get(root, "folders") is Dictionary<string, object> folders)
                {
                    // Some ports give their saves only as a folder to open (Killer Instinct, UltraCombo).
                    file.Saves = (Get(folders, "saves") as IEnumerable)?.OfType<Dictionary<string, object>>()
                        .Select(f => Get(f, "path") as string)
                        .Where(p => !string.IsNullOrWhiteSpace(p))
                        .ToList() ?? new List<string>();
                }

                if (Get(start, "env") is Dictionary<string, object> env)
                {
                    file.StartEnvironment = env.Where(p => p.Value is string)
                        .Select(p => new KeyValuePair<string, string>(p.Key, (string)p.Value)).ToList();
                }

                return file;
            }
            catch
            {
                return null;
            }
        }

        private static object Get(Dictionary<string, object> map, string key) =>
            map != null && map.TryGetValue(key, out var value) ? value : null;

        /// <summary>A string, or a list of them (port_setup.rs <c>one_or_many</c>).</summary>
        private static List<string> Strings(object value)
        {
            if (value is string one)
            {
                return string.IsNullOrWhiteSpace(one) ? new List<string>() : new List<string> { one };
            }

            return value is IEnumerable many
                ? many.OfType<string>().Where(s => !string.IsNullOrWhiteSpace(s)).ToList()
                : new List<string>();
        }

        /// <summary>Windows programs named without places or wildcards (port_setup.rs <c>programs_for</c>).</summary>
        public static List<string> WindowsPrograms(IEnumerable<string> programs)
        {
            return (programs ?? Enumerable.Empty<string>())
                .Select(p => p.Trim().Replace('/', '\\'))
                .Select(p => p.StartsWith(@".\", StringComparison.Ordinal) ? p.Substring(2) : p)
                .Where(p => p.IndexOfAny(new[] { '{', '*', '?', '[' }) < 0)
                .Where(p => new[] { ".exe", ".bat", ".cmd" }.Any(e => p.EndsWith(e, StringComparison.OrdinalIgnoreCase)))
                .ToList();
        }

        /// <summary>An argument or value that carries the player's copy (port_setup.rs <c>carries_copy</c>).</summary>
        public static bool CarriesCopy(string text) =>
            text != null && (text.IndexOf("{input:", StringComparison.Ordinal) >= 0 || text.IndexOf("{game}", StringComparison.Ordinal) >= 0);

        /// <summary>The folder a place names on this computer, or null for one it can't name.</summary>
        public static string Place(string name, string appDir)
        {
            switch (name)
            {
                case "install":
                    return appDir;
                case "data":
                    return UsesDataFolder(appDir) ? Path.Combine(appDir, DataFolderName) : appDir;
                case "documents":
                    return Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
                case "home":
                    return Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
                case "local":
                    return Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                case "config":
                    return Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
                default:
                    return null;
            }
        }

        /// <summary>Whether the app keeps its data in <see cref="DataFolderName"/> (set up the launcher's way).</summary>
        public static bool UsesDataFolder(string appDir)
        {
            try
            {
                return !string.IsNullOrWhiteSpace(appDir) && Directory.Exists(Path.Combine(appDir, DataFolderName));
            }
            catch
            {
                return false;
            }
        }

        /// <summary><paramref name="text"/> with its places filled in (Windows separators in them); null when one is unknown.</summary>
        public static string Fill(string text, string appDir)
        {
            if (text == null)
            {
                return null;
            }

            var result = new StringBuilder();
            var rest = text;
            int open;
            var filled = false;
            while ((open = rest.IndexOf('{')) >= 0)
            {
                var close = rest.IndexOf('}', open);
                if (close < 0)
                {
                    return null;
                }

                var place = Place(rest.Substring(open + 1, close - open - 1), appDir);
                if (string.IsNullOrEmpty(place))
                {
                    return null;
                }

                result.Append(rest, 0, open).Append(place.TrimEnd(Path.DirectorySeparatorChar));
                rest = rest.Substring(close + 1);
                filled = true;
            }

            result.Append(rest);
            var value = result.ToString();
            // A path made from a place keeps Windows separators ("{install}/game" -> "<app>\game").
            return filled ? value.Replace('/', '\\') : value;
        }

        /// <summary>The start arguments without the player's copies, places filled in (port_setup.rs <c>start_words</c>).</summary>
        public List<string> PlayArguments(string appDir)
        {
            var args = new List<string>();
            for (var i = 0; i < StartArguments.Count; i++)
            {
                var arg = StartArguments[i];
                var next = i + 1 < StartArguments.Count ? StartArguments[i + 1] : null;
                var nextIsCopy = next != null && next.StartsWith("{", StringComparison.Ordinal) && next.EndsWith("}", StringComparison.Ordinal) && CarriesCopy(next);
                if (CarriesCopy(arg) || (arg.StartsWith("-", StringComparison.Ordinal) && nextIsCopy))
                {
                    continue;
                }

                var value = Fill(arg, appDir);
                if (value != null)
                {
                    args.Add(value);
                }
            }

            return args;
        }

        /// <summary>The start environment (allowed names, no copies, places filled in) plus the launcher's own variables.</summary>
        public List<EnvironmentVariable> PlayEnvironment(string appDir)
        {
            var env = StartEnvironment
                .Where(p => NameAllowed(p.Key) && !CarriesCopy(p.Value))
                .Select(p => new { p.Key, Value = Fill(p.Value, appDir) })
                .Where(p => p.Value != null)
                .Select(p => new EnvironmentVariable { Name = p.Key, Value = p.Value })
                .ToList();
            if (UsesDataFolder(appDir))
            {
                env.Add(new EnvironmentVariable { Name = "RECOMPLAUNCHER", Value = "1" });
                env.Add(new EnvironmentVariable { Name = DataVariable, Value = Path.Combine(appDir, DataFolderName) });
                env.Add(new EnvironmentVariable { Name = "RECOMPLAUNCHER_MODE", Value = "desktop" });
            }

            return env;
        }

        private static bool NameAllowed(string name) =>
            name != null && name.Length >= 2 && name.Length <= 64 && char.IsUpper(name[0]) &&
            name.All(c => (c >= 'A' && c <= 'Z') || char.IsDigit(c) || c == '_') &&
            !ReservedVariables.Contains(name) && !ReservedPrefixes.Any(p => name.StartsWith(p, StringComparison.Ordinal));

        /// <summary>
        /// The file as an executables database entry for the app in <paramref name="appDir"/>: Play = the first of its
        /// Windows start programs that is there (else the first one, so a port not set up yet shows as such), with its
        /// arguments and environment; "Setup" = its setup step's program, as it is (its own window), when that makes
        /// sense; the setup counts as
        /// done when <c>prepare.done</c>'s files are there; saves from <c>saves</c>. Null when it starts no Windows program.
        /// </summary>
        public ExecutableEntry ToEntry(string appDir, string folderName)
        {
            var programs = WindowsPrograms(StartPrograms);
            if (programs.Count == 0 || string.IsNullOrWhiteSpace(appDir))
            {
                return null;
            }

            var play = programs.FirstOrDefault(p => File.Exists(Path.Combine(appDir, p))) ?? programs[0];
            var entry = new ExecutableEntry
            {
                Name = Name,
                Repository = Repository,
                FolderName = folderName,
                Reviewed = true,
                Source = ExecutableDatabase.RecompLauncherSource,
                Play = new ExecutableTarget
                {
                    File = play,
                    Arguments = JoinArguments(PlayArguments(appDir)),
                    Environment = PlayEnvironment(appDir) is var env && env.Count > 0 ? env : null,
                },
            };

            // Its setup step's program as "Setup", when opening it as it is makes sense: it is the game's own program (its
            // window) or it takes no arguments; not an interpreter or a command line tool that needs them (Uncharted:
            // Golden Abyss's python.exe, OpenGP's opengp-cli.exe).
            var setup = WindowsPrograms(PreparePrograms);
            var setupProgram = setup.FirstOrDefault(p => File.Exists(Path.Combine(appDir, p))) ?? setup.FirstOrDefault();
            if (setupProgram != null && PrepareArguments.Count > 0 && !programs.Contains(setupProgram, StringComparer.OrdinalIgnoreCase))
            {
                setupProgram = null;
            }

            if (setupProgram != null)
            {
                entry.Others = new List<ExecutableTarget> { new ExecutableTarget { Name = "Setup", File = setupProgram } };
            }

            var done = PrepareDone.Select(d => Relative(Fill(d, appDir), appDir)).ToList();
            if (done.Count > 0 && done.All(d => d != null))
            {
                entry.Setup = new SetupInfo { Kind = SetupInfo.Builder, Built = string.Join(";", done) };
            }

            var saves = Saves.Select(s => Fill(s, appDir)).Where(s => s != null).Select(s => Relative(s, appDir) ?? s).ToList();
            if (saves.Count > 0)
            {
                entry.UserData = new UserDataInfo { Portable = UserDataInfo.Builtin, Local = string.Empty, Saves = string.Join(";", saves) };
            }

            return entry;
        }

        /// <summary><paramref name="path"/> relative to <paramref name="appDir"/> when inside it, else null.</summary>
        private static string Relative(string path, string appDir)
        {
            if (path == null)
            {
                return null;
            }

            var root = appDir.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            return path.StartsWith(root, StringComparison.OrdinalIgnoreCase) ? path.Substring(root.Length) : null;
        }

        /// <summary>Arguments as one command line, quoting the ones with spaces (or empty).</summary>
        public static string JoinArguments(IEnumerable<string> args)
        {
            var text = string.Join(" ", args.Select(a =>
                a.Length == 0 || a.IndexOfAny(new[] { ' ', '\t', '"' }) >= 0 ? "\"" + a.Replace("\"", "\\\"") + "\"" : a));
            return text.Length == 0 ? null : text;
        }
    }
}
