using StashSort.Core;
using Xunit;

namespace StashSort.Tests
{
    public class OtherContainersTests
    {
        [Theory]
        [InlineData(479)]   // Lucky Scav Junk box
        [InlineData(675)]   // Pistol case
        [InlineData(1000)]
        public void Qualifies_ContainerWithNarrowFilters(int breadth)
        {
            Assert.True(OtherContainers.Qualifies(containerBase: true, questItem: false, excluded: false, breadth));
        }

        [Theory]
        [InlineData(1001)]
        [InlineData(2590)]  // Weapon case
        [InlineData(4330)]  // Item case
        [InlineData(int.MaxValue)] // filters cover nothing known
        public void Skips_CatchAllOrUnknownFilters(int breadth)
        {
            Assert.False(OtherContainers.Qualifies(true, false, false, breadth));
        }

        [Fact]
        public void Skips_QuestItemsExcludedAndNonContainers()
        {
            Assert.False(OtherContainers.Qualifies(true, questItem: true, excluded: false, 4));
            Assert.False(OtherContainers.Qualifies(true, false, excluded: true, 430));
            Assert.False(OtherContainers.Qualifies(containerBase: false, false, false, 40));
        }
    }
}
