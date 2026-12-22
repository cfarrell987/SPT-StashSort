using System.Collections.Generic;
using StashSort.Core;
using Xunit;

namespace StashSort.Tests
{
    public class StackMergePlannerTests
    {
        private static StackInfo S(string id, int count, int max = 60, bool fir = false, bool fixd = false, string tpl = "t") =>
            new StackInfo { Id = id, TemplateId = tpl, Count = count, Max = max, Fir = fir, Fixed = fixd };

        [Fact]
        public void Plan_MergesPartialsOfSameTemplate()
        {
            var stacks = new[] { S("a", 30), S("b", 10), S("c", 60) };
            var r = StackMergePlanner.Plan(stacks, false);
            Assert.Equal(new List<(string, string, int)> { ("b", "a", 10) }, r);
            Assert.Equal(30, stacks[0].Count);
        }

        [Fact]
        public void Plan_KeepsFirSeparate_ByDefault()
        {
            Assert.Empty(StackMergePlanner.Plan(new[] { S("a", 30, fir: true), S("b", 10) }, false));
        }

        [Fact]
        public void Plan_MergesFirWhenAllowed()
        {
            var r = StackMergePlanner.Plan(new[] { S("a", 30, fir: true), S("b", 10) }, true);
            Assert.Equal(new List<(string, string, int)> { ("b", "a", 10) }, r);
        }

        [Fact]
        public void Plan_SkipsFixedStacks()
        {
            Assert.Empty(StackMergePlanner.Plan(new[] { S("a", 30, fixd: true), S("b", 10) }, false));
        }

        [Fact]
        public void Plan_FullStacksUntouched()
        {
            Assert.Empty(StackMergePlanner.Plan(new[] { S("a", 60), S("b", 60) }, false));
        }

        [Fact]
        public void Plan_PartialDonorSplitsAcrossReceiverAndNext()
        {
            // a=50 receives 10 from c(20 -> 10 left), then b=40 takes the last 10... receiver becomes b.
            var r = StackMergePlanner.Plan(new[] { S("a", 50), S("b", 40), S("c", 20) }, false);
            Assert.Equal(new List<(string, string, int)> { ("c", "a", 10), ("c", "b", 10) }, r);
        }

        [Fact]
        public void Plan_DifferentTemplatesNotMerged()
        {
            Assert.Empty(StackMergePlanner.Plan(new[] { S("a", 30, tpl: "x"), S("b", 10, tpl: "y") }, false));
        }
    }
}
