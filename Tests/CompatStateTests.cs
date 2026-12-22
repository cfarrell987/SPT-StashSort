using StashSort.Core;
using Xunit;

namespace StashSort.Tests
{
    public class CompatStateTests
    {
        [Fact]
        public void WeMerge_WhenUiFixesAbsent()
        {
            var s = new CompatState { OurMergeEnabled = true, UiFixesPresent = false, UiFixesStackBeforeSort = true };
            Assert.True(s.ShouldWeMerge);
        }

        [Fact]
        public void WeDontMerge_WhenUiFixesStacks()
        {
            var s = new CompatState { OurMergeEnabled = true, UiFixesPresent = true, UiFixesStackBeforeSort = true };
            Assert.False(s.ShouldWeMerge);
        }

        [Fact]
        public void WeMerge_WhenUiFixesStackOff()
        {
            var s = new CompatState { OurMergeEnabled = true, UiFixesPresent = true, UiFixesStackBeforeSort = false };
            Assert.True(s.ShouldWeMerge);
        }

        [Fact]
        public void WeDontMerge_WhenOurMergeDisabled()
        {
            Assert.False(new CompatState { OurMergeEnabled = false }.ShouldWeMerge);
        }

        [Fact]
        public void QuickMove_YieldsToDrakiaMod()
        {
            Assert.True(new CompatState { OurQuickMoveEnabled = true }.ShouldWeQuickMove);
            Assert.False(new CompatState { OurQuickMoveEnabled = true, QuickMoveModPresent = true }.ShouldWeQuickMove);
            Assert.False(new CompatState { OurQuickMoveEnabled = false }.ShouldWeQuickMove);
        }
    }
}
