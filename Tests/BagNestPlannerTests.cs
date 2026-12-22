using System.Collections.Generic;
using System.Linq;
using StashSort.Core;
using Xunit;

namespace StashSort.Tests
{
    public class BagNestPlannerTests
    {
        private static BagInfo B(string id, int cells, bool empty = true, bool fixd = false) =>
            new BagInfo { Item = new SortItem { Id = id, Fixed = fixd }, IsEmpty = empty, InteriorCells = cells };

        private static bool Any(SortItem a, SortItem b) => true;

        [Fact]
        public void Plan_NestsSmallerIntoLargest()
        {
            var r = BagNestPlanner.Plan(new[] { B("s", 2), B("l", 10), B("m", 5) }, Any);
            Assert.Equal(new[] { ("m", "l"), ("s", "l") }, r.Select(p => (p.inner.Id, p.outer.Id)));
        }

        [Fact]
        public void Plan_IgnoresNonEmptyBags()
        {
            var r = BagNestPlanner.Plan(new[] { B("full", 10, empty: false), B("a", 4), B("b", 3) }, Any);
            Assert.Equal(new[] { ("b", "a") }, r.Select(p => (p.inner.Id, p.outer.Id)));
        }

        [Fact]
        public void Plan_NestedBagDoesNotReceive()
        {
            var r = BagNestPlanner.Plan(new[] { B("a", 10), B("b", 5), B("c", 2) }, Any);
            Assert.DoesNotContain(r, p => p.outer.Id == "b" || p.outer.Id == "c");
            Assert.Equal(2, r.Count);
        }

        [Fact]
        public void Plan_NoSelfNesting()
        {
            var r = BagNestPlanner.Plan(new[] { B("a", 4), B("b", 4) }, Any);
            Assert.All(r, p => Assert.NotSame(p.inner, p.outer));
            Assert.Single(r);
        }

        [Fact]
        public void Plan_RespectsCanNest()
        {
            var r = BagNestPlanner.Plan(new[] { B("a", 10), B("b", 5), B("c", 2) },
                (inner, outer) => inner.Id != "b");
            Assert.Equal(new[] { ("c", "a") }, r.Select(p => (p.inner.Id, p.outer.Id)));
        }

        [Fact]
        public void Plan_SkipsFixedBags()
        {
            var r = BagNestPlanner.Plan(new[] { B("a", 10, fixd: true), B("b", 5), B("c", 2) }, Any);
            Assert.Equal(new[] { ("c", "b") }, r.Select(p => (p.inner.Id, p.outer.Id)));
        }
    }
}
