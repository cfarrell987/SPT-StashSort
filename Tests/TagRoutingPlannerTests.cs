using System.Collections.Generic;
using System.Linq;
using StashSort.Core;
using Xunit;

namespace StashSort.Tests
{
    public class TagRoutingPlannerTests
    {
        private const string CustomsKey = "5780cf7f2459777de4559322";
        private const string ExitKey = "5448ba0b4bdc2d02308b456c"; // Factory
        private const string Documents = "590c60fc86f77412b13fddcf";
        private const string KeyTool = "59fafd4b86f7745ca07e1232";

        private static TagSource Key(string templateId, string containerId = null, string containerTag = null, string id = "key")
        {
            return new TagSource
            {
                Item = new TagItem { Id = id, TemplateId = templateId, Name = "Some key", ShortName = "Key", Category = Category.Keys },
                ContainerId = containerId,
                ContainerRule = TagRule.Parse(containerTag),
            };
        }

        private static TagTarget T(string id, string tag, int order)
        {
            return new TagTarget { Id = id, Rule = TagRule.Parse(tag), OrderInGrid = order };
        }

        private static string[] Ids(List<TagTarget> r) { return r.Select(t => t.Id).ToArray(); }

        [Fact]
        public void Loose_GoesToMatchingTarget()
        {
            var r = TagRoutingPlanner.CandidatesFor(Key(CustomsKey), new[] { T("A", "Interchange", 0), T("B", "Customs", 1) });
            Assert.Equal(new[] { "B" }, Ids(r));
        }

        [Fact]
        public void GridOrderWins()
        {
            var r = TagRoutingPlanner.CandidatesFor(Key(CustomsKey), new[] { T("late", "Customs", 2), T("early", "customs", 1) });
            Assert.Equal(new[] { "early", "late" }, Ids(r));
        }

        [Fact]
        public void StaysInMatchingTaggedContainer()
        {
            var r = TagRoutingPlanner.CandidatesFor(Key(CustomsKey, "C", "Customs"), new[] { T("T", "Customs", 0), T("C", "Customs", 5) });
            Assert.Empty(r);
        }

        [Fact]
        public void LeavesNonMatchingTaggedContainer()
        {
            var r = TagRoutingPlanner.CandidatesFor(Key(CustomsKey, "C", "Woods"), new[] { T("T", "Customs", 0) });
            Assert.Equal(new[] { "T" }, Ids(r));
        }

        [Fact]
        public void UntaggedContainer_IsSource()
        {
            var r = TagRoutingPlanner.CandidatesFor(Key(CustomsKey, "C"), new[] { T("T", "Customs", 0) });
            Assert.Equal(new[] { "T" }, Ids(r));
        }

        [Fact]
        public void TaggedContainerNeverMoves()
        {
            var source = new TagSource
            {
                Item = new TagItem { Id = "case", TemplateId = KeyTool, Name = "Key tool", ShortName = "Keys", Category = Category.Containers },
                OwnRule = TagRule.Parse("Customs"),
            };
            Assert.Empty(TagRoutingPlanner.CandidatesFor(source, new[] { T("T", "?cat:Containers", 0) }));
        }

        [Fact]
        public void NotIntoSelfOrOwnContainer()
        {
            var source = new TagSource
            {
                Item = new TagItem { Id = "self", Name = "Key tool", ShortName = "Keys", Category = Category.Containers },
                ContainerId = "parent",
            };
            var r = TagRoutingPlanner.CandidatesFor(source,
                new[] { T("self", "?key", 0), T("parent", "?key", 1), T("other", "?key", 2) });
            Assert.Equal(new[] { "other" }, Ids(r));
        }

        [Fact]
        public void TwoMatchingTags_MapFirstThenStays()
        {
            var targets = new[] { T("F", "Factory", 1), T("Q", "?key", 0) };
            Assert.Equal(new[] { "F", "Q" }, Ids(TagRoutingPlanner.CandidatesFor(Key(ExitKey), targets)));
            Assert.Empty(TagRoutingPlanner.CandidatesFor(Key(ExitKey, "F", "Factory"), targets));
        }

        [Fact]
        public void SkipsChildrenOfContainerMovedThisPass()
        {
            var moved = new HashSet<string> { "X" };
            var targets = new[] { T("T", "Customs", 0) };
            Assert.Empty(TagRoutingPlanner.CandidatesFor(Key(CustomsKey, "X"), targets, moved));
            Assert.Equal(new[] { "T" }, Ids(TagRoutingPlanner.CandidatesFor(Key(CustomsKey, "Y"), targets, moved)));
            Assert.Equal(new[] { "T" }, Ids(TagRoutingPlanner.CandidatesFor(Key(CustomsKey), targets, moved)));
        }

        [Fact]
        public void Evicts_NonMatchingItemFromTaggedContainer()
        {
            // Case retagged Customs -> Interchange: its Customs keys must leave.
            Assert.True(TagRoutingPlanner.ShouldEvict(Key(CustomsKey, "C", "Interchange"), null));
        }

        [Fact]
        public void KeepsMatchingItem_AndItemsOfUntaggedOrIgnoredContainers()
        {
            Assert.False(TagRoutingPlanner.ShouldEvict(Key(CustomsKey, "C", "Customs"), null));
            Assert.False(TagRoutingPlanner.ShouldEvict(Key(CustomsKey, "C"), null));
            Assert.False(TagRoutingPlanner.ShouldEvict(Key(CustomsKey, "C", "Junk"), null));
            Assert.False(TagRoutingPlanner.ShouldEvict(Key(CustomsKey), null));
        }

        [Fact]
        public void NeverEvicts_TaggedContainer_OrFromMovedContainer()
        {
            var taggedChild = Key(CustomsKey, "C", "Interchange");
            taggedChild.OwnRule = TagRule.Parse("Woods");
            Assert.False(TagRoutingPlanner.ShouldEvict(taggedChild, null));
            Assert.False(TagRoutingPlanner.ShouldEvict(Key(CustomsKey, "C", "Interchange"), new HashSet<string> { "C" }));
            Assert.False(TagRoutingPlanner.ShouldEvict(null, null));
        }

        [Fact]
        public void MapTagBeatsCategoryTag()
        {
            var r = TagRoutingPlanner.CandidatesFor(Key(CustomsKey), new[] { T("K", "Keys", 0), T("C", "Customs", 9) });
            Assert.Equal(new[] { "C", "K" }, Ids(r));
        }

        [Fact]
        public void MovesFromKeysCaseToMapCase()
        {
            var r = TagRoutingPlanner.CandidatesFor(Key(CustomsKey, "K", "Keys"), new[] { T("K", "Keys", 0), T("C", "Customs", 9) });
            Assert.Equal(new[] { "C" }, Ids(r));
        }

        [Fact]
        public void StaysBetweenEqualRanks()
        {
            Assert.Empty(TagRoutingPlanner.CandidatesFor(Key(CustomsKey, "K2", "Keys"), new[] { T("K1", "Keys", 0), T("K2", "Keys", 1) }));
            Assert.Empty(TagRoutingPlanner.CandidatesFor(Key(CustomsKey, "Q", "?cat:Keys"), new[] { T("K1", "Keys", 0) }));
        }

        [Fact]
        public void IgnoredTagTargetsSkipped()
        {
            Assert.Empty(TagRoutingPlanner.CandidatesFor(Key(CustomsKey), new[] { T("T", "Sell", 0) }));
        }

        [Fact]
        public void NullSafe()
        {
            Assert.Empty(TagRoutingPlanner.CandidatesFor(null, new[] { T("T", "Customs", 0) }));
            Assert.Empty(TagRoutingPlanner.CandidatesFor(Key(CustomsKey), null));
        }

        [Fact]
        public void MayPullFrom_CasesOnly()
        {
            var none = TagRule.None;
            Assert.False(TagRoutingPlanner.MayPullFrom(Category.Backpacks, "bag", none, TagPullFrom.CasesOnly));
            Assert.False(TagRoutingPlanner.MayPullFrom(Category.Rigs, "rig", none, TagPullFrom.CasesOnly));
            Assert.False(TagRoutingPlanner.MayPullFrom(Category.Containers, Documents, none, TagPullFrom.CasesOnly));
            Assert.False(TagRoutingPlanner.MayPullFrom(Category.Containers, Documents, TagRule.Parse("Junk"), TagPullFrom.CasesOnly));
            Assert.True(TagRoutingPlanner.MayPullFrom(Category.Containers, Documents, TagRule.Parse("Customs"), TagPullFrom.CasesOnly));
            Assert.True(TagRoutingPlanner.MayPullFrom(Category.Containers, KeyTool, none, TagPullFrom.CasesOnly));
        }

        [Fact]
        public void MayPullFrom_All()
        {
            var none = TagRule.None;
            Assert.True(TagRoutingPlanner.MayPullFrom(Category.Backpacks, "bag", none, TagPullFrom.AllContainers));
            Assert.True(TagRoutingPlanner.MayPullFrom(Category.Rigs, "rig", none, TagPullFrom.AllContainers));
            Assert.True(TagRoutingPlanner.MayPullFrom(Category.Containers, Documents, none, TagPullFrom.AllContainers));
            Assert.True(TagRoutingPlanner.MayPullFrom(Category.Containers, KeyTool, none, TagPullFrom.AllContainers));
        }
            [Fact]
        public void FromOrdered_MatchesCandidatesFor()
        {
            var targets = new[] { T("late", "Customs", 2), T("Q", "?key", 0), T("early", "customs", 1), T("W", "Woods", 3) };
            var moved = new HashSet<string>();
            foreach (var source in new[] { Key(CustomsKey), Key(CustomsKey, "Q", "?key"), Key(ExitKey) })
            {
                var expected = Ids(TagRoutingPlanner.CandidatesFor(source, targets, moved));
                Assert.Equal(expected, Ids(TagRoutingPlanner.CandidatesFromOrdered(source, TagRoutingPlanner.Order(targets), moved)));
            }
        }

        [Fact]
        public void Order_DropsNulls()
        {
            Assert.Equal(new[] { "A" }, TagRoutingPlanner.Order(new[] { null, T("A", "Customs", 0) }).Select(t => t.Id));
        }

        [Theory]
        [InlineData(1, false, true, false)]  // a case on the grid: 0.3.0 behaviour, may be routed
        [InlineData(2, false, false, false)] // a plain item inside a container
        [InlineData(2, true, false, true)]   // a tagged case inside a container
        [InlineData(2, false, true, true)]   // an untagged case inside a container, whatever the case toggles
        [InlineData(3, false, true, true)]
        public void NestedCasesStayPut(int depth, bool tagged, bool isCase, bool stays)
        {
            Assert.Equal(stays, TagRoutingPlanner.StaysInPlace(depth, tagged, isCase));
        }
    }
}
