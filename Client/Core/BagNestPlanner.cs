using System;
using System.Collections.Generic;
using System.Linq;

namespace StashSort.Core
{
    public sealed class BagInfo
    {
        public SortItem Item { get; set; }
        public bool IsEmpty { get; set; }
        public int InteriorCells { get; set; }
    }

    public static class BagNestPlanner
    {
        /// <summary>
        /// Plans nesting of empty bags into other empty bags. Receivers are visited largest first; each
        /// takes every remaining candidate bag it can accept, largest first. A bag that has been nested
        /// never receives, and a bag that has received is never nested afterwards. Non-empty and fixed
        /// bags are ignored. Remaining capacity across several inner bags is not modeled: the game
        /// executes moves one at a time and skips those that fail.
        /// </summary>
        public static List<(SortItem inner, SortItem outer)> Plan(
            IReadOnlyList<BagInfo> bags,
            Func<SortItem, SortItem, bool> canNest)
        {
            var plan = new List<(SortItem inner, SortItem outer)>();
            if (bags == null) return plan;

            var eligible = bags
                .Where(b => b != null && b.Item != null && b.IsEmpty && !b.Item.Fixed)
                .OrderByDescending(b => b.InteriorCells)
                .ThenBy(b => b.Item.Id, StringComparer.Ordinal)
                .ToList();

            var nested = new HashSet<BagInfo>();
            var receivers = new HashSet<BagInfo>();

            foreach (var receiver in eligible)
            {
                if (nested.Contains(receiver)) continue;
                foreach (var candidate in eligible)
                {
                    if (ReferenceEquals(candidate, receiver)
                        || nested.Contains(candidate)
                        || receivers.Contains(candidate))
                        continue;
                    if (!canNest(candidate.Item, receiver.Item)) continue;

                    plan.Add((candidate.Item, receiver.Item));
                    nested.Add(candidate);
                    receivers.Add(receiver);
                }
            }
            return plan;
        }
    }
}
