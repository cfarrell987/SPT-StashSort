using System;
using System.Collections.Generic;

namespace StashSort.Core
{
    /// <summary>
    /// Remembers that a case had no free spot for an item of a given size. While a routing step only
    /// adds items to cases, no larger item fits there either, so the grid search is skipped.
    /// Record only space failures, never filter rejections; <see cref="Forget"/> a case when space frees.
    /// </summary>
    public sealed class FullCaseCache
    {
        private readonly Dictionary<string, List<(int W, int H)>> _full =
            new Dictionary<string, List<(int W, int H)>>(StringComparer.Ordinal);

        /// <summary>True when a failure was recorded for a size this one dominates (unrotated width and height).</summary>
        public bool KnownFull(string targetId, int width, int height)
        {
            List<(int W, int H)> sizes;
            if (!_full.TryGetValue(targetId, out sizes))
                return false;
            foreach (var s in sizes)
            {
                if (width >= s.W && height >= s.H)
                    return true;
            }
            return false;
        }

        public void MarkFull(string targetId, int width, int height)
        {
            if (KnownFull(targetId, width, height))
                return;
            List<(int W, int H)> sizes;
            if (!_full.TryGetValue(targetId, out sizes))
                _full[targetId] = sizes = new List<(int W, int H)>();
            sizes.Add((width, height));
        }

        public void Forget(string targetId)
        {
            _full.Remove(targetId);
        }
    }
}
