using System;
using System.Collections.Generic;
using System.Linq;

namespace StashSort.Core
{
    public enum Category
    {
        Containers, Keys, Money, Info, Meds, Stims, Provisions, Ammo, AmmoBoxes, Magazines,
        Weapons, WeaponParts, Armor, Plates, Rigs, Backpacks, Headwear, Gear, Crates, Barter, Special, Other
    }

    public static class CategoryOrder
    {
        private static readonly IReadOnlyList<Category> _default =
            Array.AsReadOnly((Category[])Enum.GetValues(typeof(Category)));

        public static IReadOnlyList<Category> Default { get { return _default; } }

        public static IReadOnlyList<Category> Parse(string csv, out List<string> unknown)
        {
            unknown = new List<string>();
            if (string.IsNullOrWhiteSpace(csv))
                return Default;

            var result = new List<Category>();
            foreach (var raw in csv.Split(','))
            {
                var name = new string(raw.Where(ch => !char.IsWhiteSpace(ch)).ToArray());
                if (name.Length == 0)
                    continue;
                Category c;
                if (Enum.TryParse(name, true, out c) && Enum.IsDefined(typeof(Category), c))
                {
                    if (!result.Contains(c))
                        result.Add(c);
                }
                else
                {
                    unknown.Add(name);
                }
            }
            foreach (var c in Default)
                if (!result.Contains(c))
                    result.Add(c);
            return result;
        }

        public static string Format(IEnumerable<Category> order)
        {
            return string.Join(",", order.Select(c => c.ToString()).ToArray());
        }

        /// <summary>Copy of <paramref name="order"/> with the entry at <paramref name="index"/> swapped
        /// with its neighbour <paramref name="delta"/> places away; unchanged if that is out of range.</summary>
        public static Category[] Move(IReadOnlyList<Category> order, int index, int delta)
        {
            var result = order.ToArray();
            int target = index + delta;
            if (index < 0 || index >= result.Length || target < 0 || target >= result.Length)
                return result;
            var tmp = result[index];
            result[index] = result[target];
            result[target] = tmp;
            return result;
        }
    }
}
