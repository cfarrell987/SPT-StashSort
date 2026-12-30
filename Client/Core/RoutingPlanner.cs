using System;
using System.Collections.Generic;
using System.Linq;

namespace StashSort.Core
{
    public sealed class CaseTarget
    {
        public string Id { get; set; }
        public string CaseType { get; set; }
        /// <summary>Lower is more specific (preferred).</summary>
        public int Specificity { get; set; }
        public int OrderInGrid { get; set; }
        /// <summary>Preferred cases are tried before any other, whatever their specificity.</summary>
        public bool Preferred { get; set; }
    }

    public static class RoutingPlanner
    {
        /// <summary>
        /// Ordered case targets a loose item may be moved into. Ancestry, locked and room checks
        /// belong in <paramref name="accepts"/> (game side). Returns an empty list when nothing qualifies.
        /// </summary>
        public static List<CaseTarget> CandidatesFor(
            SortItem item,
            IEnumerable<CaseTarget> targets,
            ISet<string> enabledCaseTypes,
            Func<SortItem, CaseTarget, bool> accepts)
        {
            if (targets == null)
                return new List<CaseTarget>();
            return CandidatesFromOrdered(item, Order(targets), enabledCaseTypes, accepts);
        }

        /// <summary>Routing order: preferred, then most specific, then grid order. Nulls dropped.
        /// Doesn't depend on the item, so a step sorts once and filters per item.</summary>
        public static List<CaseTarget> Order(IEnumerable<CaseTarget> targets)
        {
            return targets
                .Where(t => t != null)
                .OrderBy(t => t.Preferred ? 0 : 1)
                .ThenBy(t => t.Specificity)
                .ThenBy(t => t.OrderInGrid)
                .ThenBy(t => t.Id, StringComparer.Ordinal)
                .ToList();
        }

        /// <summary>As <see cref="CandidatesFor"/>, from targets already in <see cref="Order"/>; keeps their order.</summary>
        public static List<CaseTarget> CandidatesFromOrdered(
            SortItem item,
            IReadOnlyList<CaseTarget> ordered,
            ISet<string> enabledCaseTypes,
            Func<SortItem, CaseTarget, bool> accepts)
        {
            var result = new List<CaseTarget>();
            if (item == null || item.Fixed || ordered == null || enabledCaseTypes == null)
                return result;
            foreach (var t in ordered)
            {
                if (t != null
                    && t.Id != item.Id
                    && t.CaseType != null
                    && enabledCaseTypes.Contains(t.CaseType)
                    && accepts(item, t))
                    result.Add(t);
            }
            return result;
        }
    }
}
