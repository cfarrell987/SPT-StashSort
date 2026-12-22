using System;
using System.Collections.Generic;
using System.Linq;

namespace StashSort.Core
{
    public enum Category
    {
        Containers, Keys, Money, Info, Meds, Stims, Provisions, Ammo, AmmoBoxes, Magazines,
        Weapons, WeaponParts, Armor, Plates, Rigs, Backpacks, Headwear, Gear, Barter, Special, Other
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
    }
}
