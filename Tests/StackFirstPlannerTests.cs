using System.Collections.Generic;
using System.Linq;
using StashSort.Core;
using Xunit;

namespace StashSort.Tests
{
    public class StackFirstPlannerTests
    {
        private static StackInfo S(string id, string tpl, int count, int max, bool fir = false) =>
            new StackInfo { Id = id, TemplateId = tpl, Count = count, Max = max, Fir = fir };

        [Fact]
        public void TopsUpExistingStacksInTargetOrder()
        {
            var source = S("loose", "rub", 300_000, 1_000_000);
            var targets = new List<IReadOnlyList<StackInfo>>
            {
                new[] { S("caseRub", "rub", 900_000, 1_000_000), S("caseUsd", "usd", 10, 50_000) },
                new[] { S("walletRub", "rub", 50_000, 1_000_000) },
            };

            var r = StackFirstPlanner.Plan(source, targets, mergeFirWithNonFir: false);

            Assert.Equal(new[] { ("caseRub", 100_000), ("walletRub", 200_000) },
                r.Merges.Select(m => (m.toId, m.amount)).ToArray());
            Assert.Equal(0, r.Remaining);
        }

        [Fact]
        public void FullestStackInATargetFillsFirst_RemainderReported()
        {
            var source = S("loose", "gp", 80, 100);
            var targets = new List<IReadOnlyList<StackInfo>>
            {
                new[] { S("small", "gp", 10, 100), S("big", "gp", 90, 100), S("full", "gp", 100, 100) },
            };

            var r = StackFirstPlanner.Plan(source, targets, false);

            Assert.Equal(new[] { ("big", 10), ("small", 70) }, r.Merges.Select(m => (m.toId, m.amount)).ToArray());
            Assert.Equal(0, r.Remaining);

            var r2 = StackFirstPlanner.Plan(S("loose", "gp", 100, 100), new List<IReadOnlyList<StackInfo>>
            {
                new[] { S("big", "gp", 95, 100) },
            }, false);
            Assert.Equal(95, r2.Remaining);
        }

        [Fact]
        public void RespectsFoundInRaidUnlessAllowed()
        {
            var source = S("loose", "rub", 100, 1000, fir: true);
            var targets = new List<IReadOnlyList<StackInfo>> { new[] { S("nonFir", "rub", 10, 1000) } };

            Assert.Empty(StackFirstPlanner.Plan(source, targets, false).Merges);
            Assert.Single(StackFirstPlanner.Plan(source, targets, true).Merges);
        }

        [Fact]
        public void IgnoresFixedAndSelf()
        {
            var source = S("loose", "rub", 100, 1000);
            var pinned = S("pinned", "rub", 10, 1000);
            pinned.Fixed = true;
            var targets = new List<IReadOnlyList<StackInfo>> { new[] { pinned, source } };

            var r = StackFirstPlanner.Plan(source, targets, false);
            Assert.Empty(r.Merges);
            Assert.Equal(100, r.Remaining);
        }
    }
}
