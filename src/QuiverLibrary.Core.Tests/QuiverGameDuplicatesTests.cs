using System.Collections.Generic;
using Xunit;

namespace QuiverLibrary.Core.Tests
{
    public class QuiverGameDuplicatesTests
    {
        private static Dictionary<string, List<KeyValuePair<string, bool>>> Group(params KeyValuePair<string, bool>[] games)
        {
            return QuiverGameDuplicates.Group(games, g => g.Key, g => g.Value);
        }

        private static KeyValuePair<string, bool> Game(string id, bool hidden) => new KeyValuePair<string, bool>(id, hidden);

        [Fact]
        public void SameIdWithOtherCase_VisibleGameFirst()
        {
            var groups = Group(Game("Buffy-BtVSRecomp", true), Game("Buffy-BtvsRecomp", false), Game("Other", true));

            Assert.Equal(2, groups.Count);
            Assert.Equal(new[] { "Buffy-BtvsRecomp", "Buffy-BtVSRecomp" }, groups["buffy-btvsrecomp"].ConvertAll(g => g.Key));
            Assert.Single(groups["Other"]);
        }

        [Fact]
        public void BothVisible_KeepsTheirOrder_AndGamesWithoutIdAreLeftOut()
        {
            var groups = Group(Game("A", false), Game("a", false), Game(null, false), Game("", false));

            Assert.Equal(new[] { "A", "a" }, Assert.Single(groups).Value.ConvertAll(g => g.Key));
        }
    }
}
