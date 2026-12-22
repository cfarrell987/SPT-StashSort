using System.Collections.Generic;
using StashSort.Core;
using Xunit;

namespace StashSort.Tests
{
    public class CaseSpecificityTests
    {
        // A tiny template tree: "barter" and "info" are base classes with many items under them.
        private static readonly Dictionary<string, string[]> Tree = new Dictionary<string, string[]>
        {
            { "barter", new[] { "b1", "b2", "b3", "b4", "b5", "b6", "b7", "b8", "b9", "b10", "b11", "b12" } },
            { "info", new[] { "infoGroup", "i1" } },
            { "infoGroup", new[] { "i2", "i3" } },
        };

        private static IReadOnlyList<string> ChildrenOf(string id) =>
            Tree.TryGetValue(id, out var c) ? c : null;

        [Fact]
        public void CountsItemsCoveredNotFilterEntries()
        {
            int dogtagCase = CaseSpecificity.Breadth(new[] { "t1", "t2", "t3", "t4", "t5" }, ChildrenOf);
            int junkBox = CaseSpecificity.Breadth(new[] { "barter", "info" }, ChildrenOf);

            Assert.Equal(5, dogtagCase);
            Assert.Equal(15, junkBox);
            Assert.True(dogtagCase < junkBox);
        }

        [Fact]
        public void NoFilterMeansLeastSpecific()
        {
            Assert.Equal(int.MaxValue, CaseSpecificity.Breadth(new string[0], ChildrenOf));
            Assert.Equal(int.MaxValue, CaseSpecificity.Breadth(null, ChildrenOf));
        }
    }
}
