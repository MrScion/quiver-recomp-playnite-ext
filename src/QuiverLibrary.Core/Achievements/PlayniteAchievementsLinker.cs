using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;

namespace QuiverLibrary.Core.Achievements
{
    public enum AchievementsLinkResult
    {
        /// <summary>The game had no linked file; now it has the CSV.</summary>
        Linked,

        /// <summary>The game was already linked to a CSV of this extension.</summary>
        AlreadyLinked,

        /// <summary>The player linked another file.</summary>
        OtherFile,

        /// <summary>The game has achievements from a provider, or custom ones that aren't in the CSV.</summary>
        OtherAchievements,

        /// <summary>It was linked before and the player removed the link.</summary>
        RemovedByPlayer,
    }

    /// <summary>
    /// Links a game's CSV in the Playnite Achievements extension, as its "Link File" window does. That extension has no
    /// API for others, so its public members are used by name (seen in its 4.3.4; linked files exist since 4.3.0): when a
    /// version changes them, <see cref="Create"/> throws <see cref="NotSupportedException"/> and nothing is written.
    /// </summary>
    public sealed class PlayniteAchievementsLinker
    {
        public const string PluginGuid = "e6aad2c9-6e06-4d8d-ac55-ac3b252b5f7b";

        private const string CustomPrefix = "custom:";
        private const string RetroAchievements = "RetroAchievements";

        /// <summary>The CSV's columns that this extension fills in; the others stay as the player leaves them.</summary>
        private static readonly string[][] Columns =
        {
            new[] { "ID", "ApiName" },
            new[] { "Title", "DisplayName" },
            new[] { "Description", "Description" },
            new[] { "Points", "Points" },
            new[] { "Trophy Type", "TrophyType" },
            new[] { "Hidden", "Hidden" },
            new[] { "Unlocked", "Unlocked" },
            new[] { "Unlock Time", "UnlockTime" },
            new[] { "Unlocked Icon", "UnlockedIconPath" },
        };

        private readonly object _store;
        private readonly object _data;
        private readonly object _sync;
        private readonly object _cache;
        private readonly MethodInfo _tryLoad;
        private readonly MethodInfo _update;
        private readonly MethodInfo _getAchievements;
        private readonly MethodInfo _syncGame;
        private readonly MethodInfo _removeGameData;
        private readonly object _syncReason;
        private readonly PropertyInfo _linkedFile;

        private PlayniteAchievementsLinker(object plugin)
        {
            _store = Get(plugin, "GameCustomDataStore");
            _data = Get(plugin, "AchievementDataService");
            _sync = Get(plugin, "LinkedFileSyncService");
            _cache = Get(plugin, "CacheManager");
            if (_store == null || _data == null || _sync == null || _cache == null)
            {
                throw new NotSupportedException("Playnite Achievements has not finished starting.");
            }

            _tryLoad = Method(_store, "TryLoad", p => p.Length == 2 && p[0] == typeof(Guid) && p[1].IsByRef);
            var record = _tryLoad.GetParameters()[1].ParameterType.GetElementType();
            var mutate = typeof(Action<>).MakeGenericType(record);
            _update = Method(_store, "Update", p => p.Length == 3 && p[0] == typeof(Guid) && p[1] == mutate && p[2] == typeof(bool));
            _getAchievements = Method(_data, "GetGameAchievementData", p => p.Length == 1 && p[0] == typeof(Guid));
            _syncGame = Method(_sync, "SyncGame", p => p.Length == 2 && p[0] == typeof(Guid) && p[1].IsEnum);
            _removeGameData = Method(_cache, "RemoveGameData", p => p.Length == 1 && p[0] == typeof(Guid));
            _syncReason = EnumValue(_syncGame.GetParameters()[1].ParameterType, "Refresh");
            _linkedFile = Property(record, "LinkedFile");
            foreach (var name in new[] { "ManualLink", "ProviderOverride", "RetroAchievementsGameIdOverride", "CustomAchievements" })
            {
                Property(record, name);
            }

            NewLink("check.csv");
        }

        /// <exception cref="NotSupportedException">The installed version doesn't have what is needed.</exception>
        public static PlayniteAchievementsLinker Create(object plugin)
        {
            if (plugin == null)
            {
                throw new ArgumentNullException(nameof(plugin));
            }

            return new PlayniteAchievementsLinker(plugin);
        }

        /// <summary>
        /// Links the CSV when the game has no achievements of its own; custom ones that are all in the CSV (imported by
        /// hand before) don't count. Writes nothing for a game linked already, but for a CSV of this extension that moved.
        /// </summary>
        /// <param name="ids">The ids in the CSV.</param>
        /// <param name="linkedBefore">This extension already linked the game once.</param>
        /// <param name="replaceNameMatch">
        /// Remove the RetroAchievements set found by the game's name: the original console game's, which a recomp doesn't
        /// unlock. Only for a game with a platform RetroAchievements doesn't know, or it would find the set again. A set
        /// the player chose stays.
        /// </param>
        public AchievementsLinkResult Link(Guid gameId, string csvPath, IEnumerable<string> ids, bool linkedBefore, bool replaceNameMatch = false)
        {
            var record = Load(gameId);
            var link = record == null ? null : _linkedFile.GetValue(record);
            if (link != null)
            {
                var path = Get(link, "FilePath") as string;
                if (replaceNameMatch && IsOwnCsv(path) && !ChosenByPlayer(record))
                {
                    RemoveNameMatch(gameId);
                }

                if (string.Equals(path, csvPath, StringComparison.OrdinalIgnoreCase))
                {
                    return AchievementsLinkResult.AlreadyLinked;
                }

                if (!IsOwnCsv(path))
                {
                    return AchievementsLinkResult.OtherFile;
                }

                // The game was renamed or Playnite moved: same CSV, new place.
                Update(gameId, r =>
                {
                    var current = _linkedFile.GetValue(r);
                    if (current != null)
                    {
                        Property(current.GetType(), "FilePath").SetValue(current, csvPath);
                    }
                });
                return AchievementsLinkResult.AlreadyLinked;
            }

            if (linkedBefore)
            {
                return AchievementsLinkResult.RemovedByPlayer;
            }

            if (ChosenByPlayer(record) || HasOtherCustom(record, new HashSet<string>(ids, StringComparer.OrdinalIgnoreCase)))
            {
                return AchievementsLinkResult.OtherAchievements;
            }

            if (replaceNameMatch)
            {
                RemoveNameMatch(gameId);
            }

            if (ProviderOf(gameId) != null)
            {
                return AchievementsLinkResult.OtherAchievements;
            }

            Update(gameId, r =>
            {
                if (_linkedFile.GetValue(r) == null)
                {
                    _linkedFile.SetValue(r, NewLink(csvPath));
                }
            });
            return AchievementsLinkResult.Linked;
        }

        /// <summary>True when the game's linked file is this CSV.</summary>
        public bool IsLinked(Guid gameId, string csvPath)
        {
            var record = Load(gameId);
            var link = record == null ? null : _linkedFile.GetValue(record);
            return link != null && string.Equals(Get(link, "FilePath") as string, csvPath, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// What Playnite Achievements has unlocked for a game linked to a CSV of this extension (an old one too, when the
        /// game was renamed); empty for any other.
        /// </summary>
        public List<KnownUnlock> Unlocked(Guid gameId)
        {
            var record = Load(gameId);
            var link = record == null ? null : _linkedFile.GetValue(record);
            if (link == null || !IsOwnCsv(Get(link, "FilePath") as string))
            {
                return new List<KnownUnlock>();
            }

            return Items(Get(record, "CustomAchievements"))
                .Where(a => (bool)Get(a, "Unlocked"))
                .Select(a => new KnownUnlock
                {
                    Id = WithoutPrefix(Get(a, "Id") as string),
                    Name = Get(a, "DisplayName") as string,
                    Time = ToLocal(Get(a, "UnlockTimeUtc") as DateTime?),
                })
                .ToList();
        }

        private static DateTime? ToLocal(DateTime? utc)
        {
            return utc.HasValue ? DateTime.SpecifyKind(utc.Value, DateTimeKind.Utc).ToLocalTime() : (DateTime?)null;
        }

        /// <summary>Has Playnite Achievements read the game's linked file now; its status ("Ok", "FileMissing", ...).</summary>
        public string Sync(Guid gameId)
        {
            var report = _syncGame.Invoke(_sync, new[] { gameId, _syncReason });
            return report == null ? null : Convert.ToString(Get(report, "Status"));
        }

        private static bool IsOwnCsv(string path)
        {
            return path != null &&
                   path.IndexOf(Path.Combine(PluginIdentity.LibraryPluginGuid, "achievements") + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static bool ChosenByPlayer(object record)
        {
            return record != null &&
                   (Get(record, "ManualLink") != null || Get(record, "ProviderOverride") != null || Get(record, "RetroAchievementsGameIdOverride") != null);
        }

        private static bool HasOtherCustom(object record, HashSet<string> ids)
        {
            return record != null && Items(Get(record, "CustomAchievements")).Any(a => !ids.Contains(WithoutPrefix(Get(a, "Id") as string)));
        }

        /// <summary>The provider that gave the game achievements ("" when it has no name); null when none did.</summary>
        private string ProviderOf(Guid gameId)
        {
            var data = _getAchievements.Invoke(_data, new object[] { gameId });
            return data != null && Items(Get(data, "Achievements")).Any(a => !(bool)Get(a, "IsCustom"))
                ? Get(data, "ProviderKey") as string ?? ""
                : null;
        }

        /// <summary>Only what Playnite Achievements keeps of the provider; the player's account isn't touched.</summary>
        private void RemoveNameMatch(Guid gameId)
        {
            if (string.Equals(ProviderOf(gameId), RetroAchievements, StringComparison.OrdinalIgnoreCase))
            {
                _removeGameData.Invoke(_cache, new object[] { gameId });
            }
        }

        private object NewLink(string csvPath)
        {
            var link = Activator.CreateInstance(_linkedFile.PropertyType);
            var schemaProperty = Property(link.GetType(), "Schema");
            var schema = Activator.CreateInstance(schemaProperty.PropertyType);
            var columnsProperty = Property(schema.GetType(), "Columns");
            var columns = (IList)Activator.CreateInstance(columnsProperty.PropertyType);
            var columnType = columnsProperty.PropertyType.GetGenericArguments().Single();
            foreach (var column in Columns)
            {
                var mapping = Activator.CreateInstance(columnType);
                Set(mapping, "Column", column[0]);
                SetEnum(mapping, "Field", column[1]);
                columns.Add(mapping);
            }

            SetEnum(schema, "Format", "Delimited");
            Set(schema, "Delimiter", ",");
            Set(schema, "HasHeader", true);
            Set(schema, "Columns", columns);
            Set(schema, "MatchColumn", "ID");
            SetEnum(schema, "MatchBy", "ApiName");
            Set(schema, "CreateUnmatchedRows", true);
            SetEnum(schema, "TimeFormat", "Auto");
            Set(schema, "AssumeLocalTime", true);
            Set(link, "FilePath", csvPath);
            Set(link, "Schema", schema);
            return link;
        }

        private object Load(Guid gameId)
        {
            var args = new object[] { gameId, null };
            return (bool)_tryLoad.Invoke(_store, args) ? args[1] : null;
        }

        private void Update(Guid gameId, Action<object> mutate)
        {
            // Action<in T>: an Action<object> is also an Action of their record's type.
            _update.Invoke(_store, new object[] { gameId, mutate, true });
        }

        private static string WithoutPrefix(string id)
        {
            return id != null && id.StartsWith(CustomPrefix, StringComparison.OrdinalIgnoreCase) ? id.Substring(CustomPrefix.Length) : id ?? "";
        }

        private static IEnumerable<object> Items(object list)
        {
            return (list as IEnumerable)?.Cast<object>().Where(i => i != null) ?? Enumerable.Empty<object>();
        }

        private static object Get(object target, string name)
        {
            return Property(target.GetType(), name).GetValue(target);
        }

        private static void Set(object target, string name, object value)
        {
            Property(target.GetType(), name).SetValue(target, value);
        }

        private static void SetEnum(object target, string name, string value)
        {
            var property = Property(target.GetType(), name);
            property.SetValue(target, EnumValue(property.PropertyType, value));
        }

        private static object EnumValue(Type type, string name)
        {
            if (!type.IsEnum || !Enum.IsDefined(type, name))
            {
                throw Missing(type.Name + "." + name);
            }

            return Enum.Parse(type, name);
        }

        private static PropertyInfo Property(Type type, string name)
        {
            return type.GetProperty(name, BindingFlags.Public | BindingFlags.Instance) ?? throw Missing(type.Name + "." + name);
        }

        private static MethodInfo Method(object target, string name, Func<Type[], bool> parameters)
        {
            var type = target.GetType();
            return type.GetMethods(BindingFlags.Public | BindingFlags.Instance)
                       .FirstOrDefault(m => m.Name == name && !m.IsGenericMethod && parameters(m.GetParameters().Select(p => p.ParameterType).ToArray()))
                   ?? throw Missing(type.Name + "." + name + "()");
        }

        private static NotSupportedException Missing(string member)
        {
            return new NotSupportedException("This version of Playnite Achievements has no " + member + ".");
        }
    }
}
