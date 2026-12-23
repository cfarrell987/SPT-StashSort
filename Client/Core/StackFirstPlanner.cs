using System;
using System.Collections.Generic;
using System.Linq;

namespace StashSort.Core
{
    public sealed class StackFirstPlan
    {
        public List<(string toId, int amount)> Merges { get; } = new List<(string toId, int amount)>();
        /// <summary>What is left of the source after the merges; it then needs a free cell.</summary>
        public int Remaining { get; set; }
    }

    /// <summary>
    /// Before a stackable item takes a free cell in a case, top up partial stacks of the same kind
    /// already in the candidate cases: targets in the order given, and within a target the fullest
    /// partial stack first, so stacks are completed rather than spread thin.
    /// </summary>
    public static class StackFirstPlanner
    {
        /// <param name="targetStacks">For each candidate container, in routing order, the stacks in its grids.</param>
        public static StackFirstPlan Plan(StackInfo source, IReadOnlyList<IReadOnlyList<StackInfo>> targetStacks, bool mergeFirWithNonFir)
        {
            var plan = new StackFirstPlan { Remaining = source != null ? source.Count : 0 };
            if (source == null || source.Fixed || targetStacks == null)
                return plan;

            foreach (var stacks in targetStacks)
            {
                if (stacks == null)
                    continue;
                var receivers = stacks
                    .Where(s => s != null && !s.Fixed && s.Id != source.Id
                        && s.TemplateId == source.TemplateId
                        && (mergeFirWithNonFir || s.Fir == source.Fir)
                        && s.Count < s.Max)
                    .OrderByDescending(s => s.Count)
                    .ThenBy(s => s.Id, StringComparer.Ordinal);
                foreach (var s in receivers)
                {
                    if (plan.Remaining <= 0)
                        return plan;
                    int amount = Math.Min(plan.Remaining, s.Max - s.Count);
                    if (amount <= 0)
                        continue;
                    plan.Merges.Add((s.Id, amount));
                    plan.Remaining -= amount;
                }
            }
            return plan;
        }
    }
}
