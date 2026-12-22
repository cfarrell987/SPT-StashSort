using System.Collections.Generic;
using System.Linq;
using StashSort.Core;
using Xunit;

namespace StashSort.Tests
{
    public class TagDuplicatesTests
    {
        private const string Dorm314 = "5780cf7f2459777de4559322"; // Customs
        private const string Dorm118 = "5672c92d4bdc2d180f8b4567"; // Customs

        private static TagSource K(string id, int uses, string containerId = null, string containerTag = null,
            string tpl = Dorm314, bool fixedItem = false)
        {
            return new TagSource
            {
                Item = new TagItem { Id = id, TemplateId = tpl, Name = "Dorm key", ShortName = "Key", Category = Category.Keys, UsesLeft = uses },
                ContainerId = containerId,
                ContainerRule = TagRule.Parse(containerTag),
                Fixed = fixedItem,
            };
        }

        private static TagTarget T(string id, string tag, int order)
        {
            return new TagTarget { Id = id, Rule = TagRule.Parse(tag), OrderInGrid = order };
        }

        private static readonly TagTarget Cus = T("C", "Customs", 0);
        private static readonly TagTarget Sell = T("S", "Sell", 5);
        private static readonly TagTarget Keys = T("K", "Keys", 3);

        private static Dictionary<string, TagDuplicate> Run(TagTarget[] targets, params TagSource[] sources)
        {
            return TagRoutingPlanner.Duplicates(sources, targets);
        }

        private static string[] Ids(TagDuplicate d) { return d.Destinations.Select(t => t.Id).ToArray(); }

        [Fact]
        public void TwoCopiesInMapCase_WorseGoesToSell()
        {
            var r = Run(new[] { Cus, Sell }, K("a", 5, "C", "Customs"), K("b", 2, "C", "Customs"));
            Assert.False(r.ContainsKey("a"));
            Assert.Equal(new[] { "S" }, Ids(r["b"]));
            Assert.True(r["b"].EvictIfNone);
            Assert.False(r["b"].Stay);
        }

        [Fact]
        public void ArrivingEqualCopy_GoesToSell_TieKeepsResident()
        {
            var r = Run(new[] { Cus, Sell }, K("loose", 3), K("in", 3, "C", "Customs"));
            Assert.False(r.ContainsKey("in"));
            Assert.Equal(new[] { "S" }, Ids(r["loose"]));
            Assert.False(r["loose"].EvictIfNone);
        }

        [Fact]
        public void ArrivingBetterCopy_ReplacesResident()
        {
            var r = Run(new[] { Cus, Sell }, K("loose", 9), K("in", 1, "C", "Customs"));
            Assert.False(r.ContainsKey("loose"));
            Assert.Equal(new[] { "S" }, Ids(r["in"]));
            Assert.True(r["in"].EvictIfNone);
        }

        [Fact]
        public void NoSell_FallsBackToKeysCase()
        {
            var r = Run(new[] { Cus, Keys }, K("a", 5, "C", "Customs"), K("b", 2, "C", "Customs"));
            Assert.Equal(new[] { "K" }, Ids(r["b"]));
        }

        [Fact]
        public void SellBeforeKeys()
        {
            var r = Run(new[] { Cus, Keys, Sell }, K("a", 5, "C", "Customs"), K("b", 2, "C", "Customs"));
            Assert.Equal(new[] { "S", "K" }, Ids(r["b"]));
        }

        [Fact]
        public void NoSellNoKeys_LeavesMapCaseLoose_ArrivingCopyStays()
        {
            var inside = Run(new[] { Cus }, K("a", 5, "C", "Customs"), K("b", 2, "C", "Customs"));
            Assert.Empty(inside["b"].Destinations);
            Assert.True(inside["b"].EvictIfNone);

            var arriving = Run(new[] { Cus }, K("in", 5, "C", "Customs"), K("loose", 2));
            Assert.True(arriving["loose"].Stay);
        }

        [Fact]
        public void KeysCaseCopies_GoToSell_OrStayWithoutSell()
        {
            var noSell = Run(new[] { Keys }, K("a", 5, "K", "Keys"), K("b", 2, "K", "Keys"), K("c", 1));
            Assert.Empty(noSell);

            var withSell = Run(new[] { Keys, Sell }, K("a", 5, "K", "Keys"), K("b", 2, "K", "Keys"));
            Assert.Equal(new[] { "S" }, Ids(withSell["b"]));
            Assert.False(withSell["b"].EvictIfNone);
        }

        [Fact]
        public void DuplicateAlreadyInSell_Stays()
        {
            var r = Run(new[] { Cus, Sell }, K("a", 5, "C", "Customs"), K("b", 2, "S", "Sell"));
            Assert.True(r["b"].Stay);
        }

        [Fact]
        public void DuplicateInKeysCase_MovesOnlyToSell()
        {
            var r = Run(new[] { Cus, Keys, Sell }, K("a", 5, "C", "Customs"), K("b", 2, "K", "Keys"));
            Assert.Equal(new[] { "S" }, Ids(r["b"]));
        }

        [Fact]
        public void BetterCopyInSell_SwapsBack()
        {
            var r = Run(new[] { Cus, Sell }, K("in", 1, "C", "Customs"), K("sold", 9, "S", "Sell"));
            Assert.False(r.ContainsKey("sold"));
            Assert.Equal(new[] { "S" }, Ids(r["in"]));
        }

        [Fact]
        public void FixedCopy_AlwaysKept()
        {
            var r = Run(new[] { Cus, Sell }, K("pinned", 1, "C", "Customs", fixedItem: true), K("loose", 9));
            Assert.False(r.ContainsKey("pinned"));
            Assert.Equal(new[] { "S" }, Ids(r["loose"]));
        }

        [Fact]
        public void DuplicateInMismatchedTaggedCase_StillLeaves()
        {
            // Customs keeper at home; a second copy sits in the Interchange case with nowhere to go.
            var r = Run(new[] { Cus, T("I", "Interchange", 1) }, K("home", 5, "C", "Customs"), K("stray", 5, "I", "Interchange"));
            Assert.False(r["stray"].Stay);
            Assert.True(r["stray"].EvictIfNone);
        }

        [Fact]
        public void KeeperIdPointsAtTheKeptCopy()
        {
            var r = Run(new[] { Cus, Sell }, K("loose", 9), K("in", 1, "C", "Customs"));
            Assert.Equal("loose", r["in"].KeeperId);
        }

        [Fact]
        public void DifferentKeysAreNotDuplicates()
        {
            Assert.Empty(Run(new[] { Cus, Sell }, K("a", 5, "C", "Customs"), K("b", 5, "C", "Customs", tpl: Dorm118)));
        }

        [Fact]
        public void NonKeysIgnored()
        {
            var ledx = new TagItem { Id = "l1", Name = "LEDX", ShortName = "LEDX", Category = Category.Special };
            var ledx2 = new TagItem { Id = "l2", Name = "LEDX", ShortName = "LEDX", Category = Category.Special };
            var q = T("Q", "?ledx", 0);
            var r = TagRoutingPlanner.Duplicates(new[]
            {
                new TagSource { Item = ledx, ContainerId = "Q", ContainerRule = q.Rule },
                new TagSource { Item = ledx2 },
            }, new[] { q, Sell });
            Assert.Empty(r);
        }

        [Fact]
        public void KeysWithoutHomeIgnored()
        {
            Assert.Empty(Run(new[] { Sell }, K("a", 5, "X"), K("b", 2, "X")));
        }

        [Fact]
        public void FixedSource_NeverCandidateOrEvicted()
        {
            var pinned = K("p", 1, "C", "Interchange", fixedItem: true);
            Assert.Empty(TagRoutingPlanner.CandidatesFor(pinned, new[] { Cus }));
            Assert.False(TagRoutingPlanner.ShouldEvict(pinned, null));
        }
    }
}
