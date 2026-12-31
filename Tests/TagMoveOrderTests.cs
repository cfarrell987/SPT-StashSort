using System.Collections.Generic;
using System.Linq;
using StashSort.Core;
using Xunit;

namespace StashSort.Tests
{
    public class TagMoveOrderTests
    {
        private const string Rub = "5449016a4bdc2d6f028b456f";
        private const string Usd = "5696686a4bdc2da3298b456a";

        private static TagSource Money(string id, string tpl, string containerId = null, string containerTag = null)
        {
            return new TagSource
            {
                Item = new TagItem { Id = id, TemplateId = tpl, Name = id, ShortName = id, Category = Category.Money },
                ContainerId = containerId,
                ContainerRule = TagRule.Parse(containerTag),
            };
        }

        private static string[] Ids(IEnumerable<TagSource> s) { return s.Select(x => x.Item.Id).ToArray(); }

        [Fact]
        public void ItemsLeavingATaggedContainer_MoveBeforeItemsFillingIt()
        {
            // Roubles in an untagged Money case wait for room in a full RUB case that holds dollars:
            // the dollars must leave first so their cell can take a rouble stack.
            var sources = new[]
            {
                Money("rub1", Rub, "M"),
                Money("rub2", Rub, "M"),
                Money("usd", Usd, "R", "RUB"),
            };
            var order = TagRoutingPlanner.MoveOrder(sources, new Dictionary<string, TagDuplicate>());
            Assert.Equal(new[] { "usd", "rub1", "rub2" }, Ids(order));
        }

        [Fact]
        public void DuplicatesStillFirst_ThenLeavers_ThenRest_KeepingSourceOrder()
        {
            var sources = new[]
            {
                Money("a", Rub),
                Money("leave1", Usd, "R", "RUB"),
                Money("dup", Rub, "X", "Keys"),
                Money("b", Rub),
                Money("leave2", Usd, "R", "RUB"),
            };
            var duplicates = new Dictionary<string, TagDuplicate> { { "dup", new TagDuplicate() } };
            var order = TagRoutingPlanner.MoveOrder(sources, duplicates);
            Assert.Equal(new[] { "dup", "leave1", "leave2", "a", "b" }, Ids(order));
        }

        [Fact]
        public void DuplicateKeeper_FollowsItsDuplicate()
        {
            var sources = new[]
            {
                Money("keeper", Rub),
                Money("dup", Rub),
            };
            var duplicates = new Dictionary<string, TagDuplicate> { { "dup", new TagDuplicate { KeeperId = "keeper" } } };
            Assert.Equal(new[] { "dup", "keeper" }, Ids(TagRoutingPlanner.MoveOrder(sources, duplicates)));
        }

        [Fact]
        public void MatchingItemInTaggedContainer_IsNotALeaver()
        {
            var sources = new[] { Money("loose", Rub), Money("home", Rub, "R", "RUB") };
            Assert.Equal(new[] { "loose", "home" }, Ids(TagRoutingPlanner.MoveOrder(sources, new Dictionary<string, TagDuplicate>())));
        }
    }
}
