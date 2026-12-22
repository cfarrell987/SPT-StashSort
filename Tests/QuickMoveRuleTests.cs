using StashSort.Core;
using Xunit;

namespace StashSort.Tests
{
    public class QuickMoveRuleTests
    {
        [Fact]
        public void Equip_Wins_WhenSlotAccepts()
        {
            Assert.False(QuickMoveRule.ShouldPrependOpenContainers(true, true, true));
        }

        [Fact]
        public void Prepends_WhenNoEquipSlot()
        {
            Assert.True(QuickMoveRule.ShouldPrependOpenContainers(true, true, false));
        }

        [Fact]
        public void NoPrepend_WhenNotMoveToOtherSide()
        {
            Assert.False(QuickMoveRule.ShouldPrependOpenContainers(true, false, false));
        }

        [Fact]
        public void NoPrepend_WhenDisabled()
        {
            Assert.False(QuickMoveRule.ShouldPrependOpenContainers(false, true, false));
        }
    }
}
