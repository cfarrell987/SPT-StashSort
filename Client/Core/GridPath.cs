using System.Collections.Generic;
using System.Linq;

namespace StashSort.Core
{
    /// <summary>
    /// Position of a container reached through other containers: the reading order at each level,
    /// from the stash grid down. Orders cases nested in a THICC among those on the grid.
    /// </summary>
    public static class GridPath
    {
        /// <summary>Element by element; when one path is a prefix of the other, the outer one comes first.</summary>
        public static int Compare(IReadOnlyList<int> a, IReadOnlyList<int> b)
        {
            int n = System.Math.Min(a.Count, b.Count);
            for (int i = 0; i < n; i++)
            {
                if (a[i] != b[i])
                    return a[i].CompareTo(b[i]);
            }
            return a.Count.CompareTo(b.Count);
        }

        /// <summary>Dense 0-based rank of each path under <see cref="Compare"/>; equal paths share a rank.</summary>
        public static int[] Ranks(IReadOnlyList<IReadOnlyList<int>> paths)
        {
            var ranks = new int[paths.Count];
            var order = Enumerable.Range(0, paths.Count).ToList();
            order.Sort((x, y) => Compare(paths[x], paths[y]));
            int rank = -1;
            for (int i = 0; i < order.Count; i++)
            {
                if (i == 0 || Compare(paths[order[i - 1]], paths[order[i]]) != 0)
                    rank++;
                ranks[order[i]] = rank;
            }
            return ranks;
        }
    }
}
