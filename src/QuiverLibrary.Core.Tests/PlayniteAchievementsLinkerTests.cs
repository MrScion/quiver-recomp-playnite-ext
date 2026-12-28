using System;
using System.Collections.Generic;
using System.Linq;
using QuiverLibrary.Core.Achievements;
using Xunit;

namespace QuiverLibrary.Core.Tests
{
    /// <summary>Against stand-ins with the names and types of Playnite Achievements 4.3.4.</summary>
    public class PlayniteAchievementsLinkerTests
    {
        private const string Csv = @"C:\Playnite\ExtensionsData\a48d03b5-791b-4b3c-ad89-1c8c88e81dd2\achievements\Game.csv";
        private static readonly Guid Game = Guid.NewGuid();
        private static readonly string[] Ids = { "46", "47" };

        public enum Format { Json, Delimited }

        public enum Field { Ignore, ApiName, DisplayName, Description, Unlocked, UnlockTime, Hidden, UnlockedIconPath, Points, TrophyType }

        public enum MatchBy { Name, ApiName }

        public enum TimeFormat { UnixSeconds, Auto }

        public enum Reason { UserRequest, Refresh }

        public class Mapping
        {
            public string Column { get; set; }

            public Field Field { get; set; }
        }

        public class Schema
        {
            public Format Format { get; set; }

            public string Delimiter { get; set; }

            public bool HasHeader { get; set; }

            public List<Mapping> Columns { get; set; }

            public string MatchColumn { get; set; }

            public MatchBy MatchBy { get; set; }

            public bool CreateUnmatchedRows { get; set; }

            public TimeFormat TimeFormat { get; set; }

            public bool AssumeLocalTime { get; set; }
        }

        public class LinkedFileLink
        {
            public string FilePath { get; set; }

            public Schema Schema { get; set; }
        }

        public class Custom
        {
            public string Id { get; set; }

            public string DisplayName { get; set; }

            public bool Unlocked { get; set; }

            public DateTime? UnlockTimeUtc { get; set; }
        }

        public class Record
        {
            public object ManualLink { get; set; }

            public object ProviderOverride { get; set; }

            public int? RetroAchievementsGameIdOverride { get; set; }

            public List<Custom> CustomAchievements { get; set; }

            public LinkedFileLink LinkedFile { get; set; }
        }

        public class Store
        {
            public Dictionary<Guid, Record> Records { get; } = new Dictionary<Guid, Record>();

            public int Writes { get; private set; }

            public bool TryLoad(Guid id, out Record data) => Records.TryGetValue(id, out data);

            public void Update(Guid id, Action<Record> mutate, bool affectsSummaryData = true)
            {
                Writes++;
                if (!Records.ContainsKey(id))
                {
                    Records[id] = new Record();
                }

                mutate(Records[id]);
            }
        }

        public class Detail
        {
            public bool IsCustom { get; set; }
        }

        public class Data
        {
            public string ProviderKey { get; set; }

            public List<Detail> Achievements { get; set; } = new List<Detail>();
        }

        public class DataService
        {
            public Data Data { get; set; }

            public Data GetGameAchievementData(string id) => throw new InvalidOperationException();

            public Data GetGameAchievementData(Guid id) => Data;
        }

        public class Report
        {
            public string Status => "Ok";
        }

        public class SyncService
        {
            public List<Guid> Synced { get; } = new List<Guid>();

            public Report SyncGame(Guid id, Reason reason)
            {
                Assert.Equal(Reason.Refresh, reason);
                Synced.Add(id);
                return new Report();
            }
        }

        public class Cache
        {
            private readonly DataService _data;

            public Cache(DataService data)
            {
                _data = data;
            }

            public int Removed { get; private set; }

            public void RemoveGameData(Guid id)
            {
                Removed++;
                _data.Data = null;
            }
        }

        public class Plugin
        {
            public Plugin()
            {
                CacheManager = new Cache(AchievementDataService);
            }

            public Cache CacheManager { get; }

            public Store GameCustomDataStore { get; } = new Store();

            public DataService AchievementDataService { get; } = new DataService();

            public SyncService LinkedFileSyncService { get; } = new SyncService();
        }

        public class OldPlugin
        {
            public Store GameCustomDataStore { get; } = new Store();

            public DataService AchievementDataService { get; } = new DataService();
        }

        [Fact]
        public void Link_NewGame_StoresTheMappingOfTheCsv_AndSyncs()
        {
            var plugin = new Plugin();
            var linker = PlayniteAchievementsLinker.Create(plugin);

            Assert.Equal(AchievementsLinkResult.Linked, linker.Link(Game, Csv, Ids, false));

            var link = plugin.GameCustomDataStore.Records[Game].LinkedFile;
            Assert.Equal(Csv, link.FilePath);
            Assert.Equal(Format.Delimited, link.Schema.Format);
            Assert.Equal("ID", link.Schema.MatchColumn);
            Assert.Equal(MatchBy.ApiName, link.Schema.MatchBy);
            Assert.True(link.Schema.HasHeader && link.Schema.CreateUnmatchedRows && link.Schema.AssumeLocalTime);
            Assert.All(link.Schema.Columns, c => Assert.Contains(c.Column, PlayniteAchievementsCsv.Header.Split(',')));
            Assert.Equal(Field.UnlockTime, link.Schema.Columns.Single(c => c.Column == "Unlock Time").Field);
            Assert.True(linker.IsLinked(Game, Csv));
            Assert.Equal("Ok", linker.Sync(Game));
            Assert.Equal(new[] { Game }, plugin.LinkedFileSyncService.Synced);
            Assert.Equal(AchievementsLinkResult.AlreadyLinked, linker.Link(Game, Csv, Ids, true));
            Assert.Equal(1, plugin.GameCustomDataStore.Writes);
        }

        [Fact]
        public void Link_AchievementsImportedByHandFromTheCsv_AreLinked()
        {
            var plugin = new Plugin();
            plugin.GameCustomDataStore.Records[Game] = new Record { CustomAchievements = new List<Custom> { new Custom { Id = "46" }, new Custom { Id = "custom:47" } } };
            plugin.AchievementDataService.Data = new Data { Achievements = { new Detail { IsCustom = true }, new Detail { IsCustom = true } } };

            Assert.Equal(AchievementsLinkResult.Linked, PlayniteAchievementsLinker.Create(plugin).Link(Game, Csv, Ids, false));
        }

        [Fact]
        public void Link_LeavesWhatThePlayerHas()
        {
            AchievementsLinkResult Try(Record record, Data data = null, bool linkedBefore = false)
            {
                var plugin = new Plugin();
                plugin.AchievementDataService.Data = data;
                if (record != null)
                {
                    plugin.GameCustomDataStore.Records[Game] = record;
                }

                var result = PlayniteAchievementsLinker.Create(plugin).Link(Game, Csv, Ids, linkedBefore);
                Assert.Equal(0, plugin.GameCustomDataStore.Writes);
                return result;
            }

            Assert.Equal(AchievementsLinkResult.OtherFile, Try(new Record { LinkedFile = new LinkedFileLink { FilePath = @"C:\mine.csv" } }));
            Assert.Equal(AchievementsLinkResult.OtherAchievements, Try(new Record { ManualLink = new object() }));
            Assert.Equal(AchievementsLinkResult.OtherAchievements, Try(new Record { ProviderOverride = new object() }));
            Assert.Equal(AchievementsLinkResult.OtherAchievements, Try(new Record { RetroAchievementsGameIdOverride = 11252 }));
            Assert.Equal(AchievementsLinkResult.OtherAchievements, Try(new Record { CustomAchievements = new List<Custom> { new Custom { Id = "mine" } } }));
            Assert.Equal(AchievementsLinkResult.OtherAchievements, Try(null, new Data { Achievements = { new Detail() } }));
            Assert.Equal(AchievementsLinkResult.RemovedByPlayer, Try(new Record(), linkedBefore: true));
        }

        [Theory]
        [InlineData("RetroAchievements", true, false, AchievementsLinkResult.Linked, 1)]
        [InlineData("RetroAchievements", false, false, AchievementsLinkResult.OtherAchievements, 0)] // it would be found again
        [InlineData("RetroAchievements", true, true, AchievementsLinkResult.OtherAchievements, 0)]   // the player's choice
        [InlineData("Steam", true, false, AchievementsLinkResult.OtherAchievements, 0)]
        public void Link_ReplacesOnlyTheSetRetroAchievementsFoundByName(string provider, bool replace, bool chosen, AchievementsLinkResult expected, int removed)
        {
            var plugin = new Plugin();
            plugin.AchievementDataService.Data = new Data { ProviderKey = provider, Achievements = { new Detail() } };
            if (chosen)
            {
                plugin.GameCustomDataStore.Records[Game] = new Record { RetroAchievementsGameIdOverride = 10073 };
            }

            Assert.Equal(expected, PlayniteAchievementsLinker.Create(plugin).Link(Game, Csv, Ids, false, replace));
            Assert.Equal(removed, plugin.CacheManager.Removed);
        }

        [Fact]
        public void Link_AlreadyLinked_RemovesTheSetFoundLater_ButNotWithThePlayersOwnFile()
        {
            var plugin = new Plugin();
            var linker = PlayniteAchievementsLinker.Create(plugin);
            linker.Link(Game, Csv, Ids, false);
            var both = new Data { ProviderKey = "RetroAchievements", Achievements = { new Detail(), new Detail { IsCustom = true } } };
            plugin.AchievementDataService.Data = both;

            Assert.Equal(AchievementsLinkResult.AlreadyLinked, linker.Link(Game, Csv, Ids, true, true));
            Assert.Equal(1, plugin.CacheManager.Removed);

            plugin.AchievementDataService.Data = both;
            plugin.GameCustomDataStore.Records[Game].LinkedFile.FilePath = @"C:\mine.csv";
            Assert.Equal(AchievementsLinkResult.OtherFile, linker.Link(Game, Csv, Ids, true, true));
            Assert.Equal(1, plugin.CacheManager.Removed);
        }

        [Fact]
        public void Link_CsvThatMoved_KeepsTheMapping()
        {
            var plugin = new Plugin();
            var schema = new Schema();
            var link = new LinkedFileLink { FilePath = @"D:\Old\ExtensionsData\a48d03b5-791b-4b3c-ad89-1c8c88e81dd2\achievements\Old name.csv", Schema = schema };
            plugin.GameCustomDataStore.Records[Game] = new Record { LinkedFile = link };

            Assert.Equal(AchievementsLinkResult.AlreadyLinked, PlayniteAchievementsLinker.Create(plugin).Link(Game, Csv, Ids, true));
            Assert.Equal(Csv, link.FilePath);
            Assert.Same(schema, link.Schema);
        }

        [Fact]
        public void Unlocked_OnlyOfAGameWithACsvOfThisExtension_InLocalTime()
        {
            var plugin = new Plugin();
            var linker = PlayniteAchievementsLinker.Create(plugin);
            Assert.Empty(linker.Unlocked(Game));

            var utc = new DateTime(2023, 7, 9, 19, 52, 49);
            var record = new Record
            {
                CustomAchievements = new List<Custom>
                {
                    new Custom { Id = "custom:46", DisplayName = "Name", Unlocked = true, UnlockTimeUtc = utc },
                    new Custom { Id = "47" },
                },
                LinkedFile = new LinkedFileLink { FilePath = Csv.Replace("Game.csv", "Old name.csv") },
            };
            plugin.GameCustomDataStore.Records[Game] = record;
            var unlock = Assert.Single(linker.Unlocked(Game));
            Assert.Equal("46", unlock.Id);
            Assert.Equal("Name", unlock.Name);
            Assert.Equal(DateTime.SpecifyKind(utc, DateTimeKind.Utc).ToLocalTime(), unlock.Time);

            record.LinkedFile.FilePath = @"C:\mine.csv";
            Assert.Empty(linker.Unlocked(Game));
        }

        [Fact]
        public void Create_VersionWithoutLinkedFiles_SaysWhatIsMissing()
        {
            var e = Assert.Throws<NotSupportedException>(() => PlayniteAchievementsLinker.Create(new OldPlugin()));
            Assert.Contains("LinkedFileSyncService", e.Message);
        }
    }
}
