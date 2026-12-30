using System.Linq;
using StashSort.Core;
using Xunit;

namespace StashSort.Tests
{
    public class StackIndexTests
    {
        private static StackInfo S(string id, string key, int count, int max = 50) =>
            new StackInfo { Id = id, TemplateId = key, Count = count, Max = max };

        [Fact]
        public void ReturnsOnlyMatchingKeyInTargetOrder()
        {
            var ix = new StackIndex();
            ix.Add("a", S("a1", "money", 10));
            ix.Add("a", S("a2", "ammo", 10));
            ix.Add("b", S("b1", "money", 20));
            var r = ix.For("money", new[] { "b", "a" });
            Assert.Equal(2, r.Count);
            Assert.Equal(new[] { "b1" }, r[0].Select(s => s.Id));
            Assert.Equal(new[] { "a1" }, r[1].Select(s => s.Id));
        }

        [Fact]
        public void FullStacksAreNotIndexed()
        {
            var ix = new StackIndex();
            ix.Add("a", S("a1", "money", 50));
            Assert.Empty(ix.For("money", new[] { "a" })[0]);
        }

        [Fact]
        public void SetCountToMaxRemoves()
        {
            var ix = new StackIndex();
            ix.Add("a", S("a1", "money", 10));
            ix.SetCount("a1", 50);
            Assert.Empty(ix.For("money", new[] { "a" })[0]);
        }

        [Fact]
        public void SetCountBelowMaxUpdates()
        {
            var ix = new StackIndex();
            ix.Add("a", S("a1", "money", 10));
            ix.SetCount("a1", 30);
            Assert.Equal(30, ix.For("money", new[] { "a" })[0].Single().Count);
        }

        [Fact]
        public void UsedAmmoKeyIsSeparate()
        {
            var ix = new StackIndex();
            ix.Add("a", S("a1", "x:used", 10));
            Assert.Empty(ix.For("x", new[] { "a" })[0]);
            Assert.Equal(new[] { "a1" }, ix.For("x:used", new[] { "a" })[0].Select(s => s.Id));
        }

        [Fact]
        public void UnknownTargetGivesEmptyList()
        {
            var r = new StackIndex().For("money", new[] { "zzz" });
            Assert.Single(r);
            Assert.Empty(r[0]);
        }
    }
}
