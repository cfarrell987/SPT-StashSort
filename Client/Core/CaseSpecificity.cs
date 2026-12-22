using System;
using System.Collections.Generic;

namespace StashSort.Core
{
    /// <summary>
    /// How broad a case's whitelist is: the number of concrete item templates its filter entries
    /// cover. A filter entry may be a base class (e.g. "Barter item") covering thousands of items,
    /// so counting entries alone ranks a junk box as narrower than a dog tag case.
    /// </summary>
    public static class CaseSpecificity
    {
        /// <param name="filterIds">Template ids in the case's grid filters.</param>
        /// <param name="childrenOf">Child template ids of a template, or null/empty for a concrete item.</param>
        /// <returns>Items covered; <see cref="int.MaxValue"/> when the case has no whitelist.</returns>
        public static int Breadth(IEnumerable<string> filterIds, Func<string, IReadOnlyList<string>> childrenOf)
        {
            if (filterIds == null)
                return int.MaxValue;

            var seen = new HashSet<string>(StringComparer.Ordinal);
            var stack = new Stack<string>();
            foreach (var id in filterIds)
            {
                if (id != null)
                    stack.Push(id);
            }

            long leaves = 0;
            while (stack.Count > 0)
            {
                var id = stack.Pop();
                if (!seen.Add(id))
                    continue;
                var children = childrenOf != null ? childrenOf(id) : null;
                if (children == null || children.Count == 0)
                {
                    leaves++;
                    continue;
                }
                foreach (var child in children)
                {
                    if (child != null)
                        stack.Push(child);
                }
            }
            return leaves == 0 ? int.MaxValue : (int)Math.Min(leaves, int.MaxValue - 1);
        }
    }
}
