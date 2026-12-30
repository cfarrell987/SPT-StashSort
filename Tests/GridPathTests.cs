using System.Collections.Generic;
using StashSort.Core;
using Xunit;

namespace StashSort.Tests
{
    public class GridPathTests
    {
        private static IReadOnlyList<int> P(params int[] xs) => xs;

        [Fact]
        public void TopLevelBetweenNestedByOuterPosition() =>
            Assert.Equal(new[] { 1, 0, 2 }, GridPath.Ranks(new[] { P(5), P(2, 0), P(9, 0) }));

        [Fact]
        public void OuterBeforeItsOwnNested() =>
            Assert.True(GridPath.Compare(P(3), P(3, 0)) < 0);

        [Fact]
        public void DeeperPathsCompareElementwise() =>
            Assert.True(GridPath.Compare(P(1, 4, 0), P(1, 7)) < 0);

        [Fact]
        public void EqualPathsShareRank() =>
            Assert.Equal(new[] { 0, 0 }, GridPath.Ranks(new[] { P(1, 2), P(1, 2) }));
    }
}
