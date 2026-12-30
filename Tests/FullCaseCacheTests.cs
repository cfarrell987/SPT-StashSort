using StashSort.Core;
using Xunit;

namespace StashSort.Tests
{
    public class FullCaseCacheTests
    {
        [Fact]
        public void UnknownIsNotFull() => Assert.False(new FullCaseCache().KnownFull("a", 1, 1));

        [Fact]
        public void SameSizeIsFull()
        {
            var c = new FullCaseCache();
            c.MarkFull("a", 1, 2);
            Assert.True(c.KnownFull("a", 1, 2));
        }

        [Fact]
        public void LargerSizeIsFull()
        {
            var c = new FullCaseCache();
            c.MarkFull("a", 1, 2);
            Assert.True(c.KnownFull("a", 2, 2));
        }

        [Fact]
        public void SmallerSizeIsNotFull()
        {
            var c = new FullCaseCache();
            c.MarkFull("a", 2, 2);
            Assert.False(c.KnownFull("a", 1, 1));
        }

        [Fact]
        public void NarrowerButTallerIsNotFull()
        {
            var c = new FullCaseCache();
            c.MarkFull("a", 2, 1);
            Assert.False(c.KnownFull("a", 1, 2));
        }

        [Fact]
        public void OtherTargetUnaffected()
        {
            var c = new FullCaseCache();
            c.MarkFull("a", 1, 1);
            Assert.False(c.KnownFull("b", 1, 1));
        }

        [Fact]
        public void ForgetClearsTarget()
        {
            var c = new FullCaseCache();
            c.MarkFull("a", 1, 1);
            c.Forget("a");
            Assert.False(c.KnownFull("a", 3, 3));
        }
    }
}
