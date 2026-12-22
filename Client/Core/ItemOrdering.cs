using System;
using System.Collections.Generic;
using System.Linq;

namespace StashSort.Core
{
    public static class ItemOrdering
    {
        public static List<SortItem> Order(IEnumerable<SortItem> items, SortOptions o)
        {
            var rank = new Dictionary<Category, int>();
            var order = o.Order ?? CategoryOrder.Default;
            for (int i = 0; i < order.Count; i++)
                if (!rank.ContainsKey(order[i]))
                    rank[order[i]] = i;

            Func<Category, int> rankOf = c =>
            {
                int r;
                return rank.TryGetValue(c, out r) ? r : int.MaxValue;
            };

            return items
                .Where(i => !i.Fixed)
                .OrderBy(i => o.ContainersOnTop && i.IsContainer ? 0 : 1)
                .ThenBy(i => rankOf(i.Category))
                .ThenBy(i => o.FirFirst && i.Fir ? 0 : 1)
                .ThenBy(i => o.QuestFirst && i.QuestNeeded ? 0 : 1)
                .ThenByDescending(i => i.Width * i.Height)
                .ThenBy(i => i.Name, StringComparer.Ordinal)
                .ThenBy(i => i.TemplateId, StringComparer.Ordinal)
                .ThenBy(i => i.Id, StringComparer.Ordinal)
                .ToList();
        }
    }
}
