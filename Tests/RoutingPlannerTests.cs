using System;
using System.Collections.Generic;
using System.Linq;
using StashSort.Core;
using Xunit;

namespace StashSort.Tests
{
    public class RoutingPlannerTests
    {
        private static CaseTarget T(string id, string type, int spec, int order) =>
            new CaseTarget { Id = id, CaseType = type, Specificity = spec, OrderInGrid = order };

        private static readonly SortItem Item = new SortItem { Id = "item" };
        private static bool Yes(SortItem i, CaseTarget t) => true;

        [Fact]
        public void Candidates_MostSpecificFirst()
        {
            var targets = new[] { T("wide", "a", 5, 0), T("narrow2", "a", 1, 2), T("narrow1", "a", 1, 1) };
            var r = RoutingPlanner.CandidatesFor(Item, targets, new HashSet<string> { "a" }, Yes);
            Assert.Equal(new[] { "narrow1", "narrow2", "wide" }, r.Select(x => x.Id));
        }

        [Fact]
        public void Candidates_PreferredCaseBeatsMoreSpecific()
        {
            var keyTool = T("keyTool", "Key tool", 228, 0);
            var keyCase = T("keyCase", "Key case", 245, 1);
            keyCase.Preferred = true;
            var r = RoutingPlanner.CandidatesFor(Item, new[] { keyTool, keyCase },
                new HashSet<string> { "Key tool", "Key case" }, Yes);
            Assert.Equal(new[] { "keyCase", "keyTool" }, r.Select(x => x.Id));
        }

        [Fact]
        public void Candidates_SkipsDisabledCaseTypes()
        {
            var targets = new[] { T("x", "a", 1, 0), T("y", "b", 1, 1) };
            var r = RoutingPlannerHelper(targets, new HashSet<string> { "b" });
            Assert.Equal(new[] { "y" }, r.Select(x => x.Id));
            Assert.Empty(RoutingPlanner.CandidatesFor(Item, targets, null, Yes));
        }

        private static List<CaseTarget> RoutingPlannerHelper(IEnumerable<CaseTarget> t, ISet<string> e) =>
            RoutingPlanner.CandidatesFor(Item, t, e, Yes);

        [Fact]
        public void Candidates_SkipsFixedItem()
        {
            var fixedItem = new SortItem { Id = "f", Fixed = true };
            var r = RoutingPlanner.CandidatesFor(fixedItem, new[] { T("x", "a", 1, 0) }, new HashSet<string> { "a" }, Yes);
            Assert.NotNull(r);
            Assert.Empty(r);
        }

        [Fact]
        public void Candidates_NeverTargetsSelf()
        {
            var r = RoutingPlanner.CandidatesFor(Item, new[] { T("item", "a", 1, 0), T("o", "a", 2, 1) },
                new HashSet<string> { "a" }, Yes);
            Assert.Equal(new[] { "o" }, r.Select(x => x.Id));
        }

        [Fact]
        public void Candidates_RespectsAcceptsPredicate()
        {
            var r = RoutingPlanner.CandidatesFor(Item, new[] { T("ok", "a", 1, 0), T("no", "a", 1, 1) },
                new HashSet<string> { "a" }, (i, t) => t.Id == "ok");
            Assert.Equal(new[] { "ok" }, r.Select(x => x.Id));
        }
            [Fact]
        public void FromOrdered_MatchesCandidatesFor()
        {
            var targets = new[] { T("wide", "a", 5, 0), T("narrow2", "a", 1, 2), T("off", "b", 1, 0), T("narrow1", "a", 1, 1) };
            var enabled = new HashSet<string> { "a" };
            Func<SortItem, CaseTarget, bool> notNarrow2 = (i, t) => t.Id != "narrow2";
            var expected = RoutingPlanner.CandidatesFor(Item, targets, enabled, notNarrow2).Select(x => x.Id);
            var r = RoutingPlanner.CandidatesFromOrdered(Item, RoutingPlanner.Order(targets), enabled, notNarrow2);
            Assert.Equal(expected, r.Select(x => x.Id));
        }

        [Fact]
        public void Order_DropsNulls()
        {
            var r = RoutingPlanner.Order(new[] { null, T("x", "a", 1, 0) });
            Assert.Equal(new[] { "x" }, r.Select(x => x.Id));
        }
    }
}
