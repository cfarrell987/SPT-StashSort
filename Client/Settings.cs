using System.Collections.Generic;
using System.Linq;
using BepInEx.Configuration;
using StashSort.Core;
using StashSort.Game;

namespace StashSort
{
    internal static class Settings
    {
        private const string General = "1. General";
        private const string Sorting = "2. Sorting";
        private const string PreSort = "3. Pre-sort";
        private const string Search = "4. Search";
        private const string QuickMove = "5. Quick Move";
        private const string Reserved = "6. Reserved area";
        private const string Debug = "9. Debug";

        private sealed class ConfigurationManagerAttributes
        {
            public int? Order;
            public System.Action<ConfigEntryBase> CustomDrawer;
        }

        public static ConfigEntry<bool> Enabled;
        public static ConfigEntry<bool> ContainersOnTop;
        public static ConfigEntry<string> CategoryOrderSetting;
        public static ConfigEntry<FillPattern> FillPatternSetting;
        public static ConfigEntry<bool> FirFirst;
        public static ConfigEntry<bool> RouteToTags;
        public static ConfigEntry<TagPullFrom> TagPullFromSetting;
        public static ConfigEntry<bool> RouteToCases;
        public static ConfigEntry<bool> RouteIntoLocked;
        public static ConfigEntry<bool> NestBags;
        public static ConfigEntry<bool> MergeStacks;
        public static ConfigEntry<bool> MergeFirWithNonFir;
        public static ConfigEntry<bool> SearchEnabled;
        public static ConfigEntry<bool> QuickMoveEnabled;
        public static ConfigEntry<bool> QuickMoveAllOpenContainers;
        public static ConfigEntry<int> ReservedRows;
        public static ConfigEntry<ReservedPosition> ReservedPositionSetting;
        public static ConfigEntry<bool> SortReservedItems;
        public static ConfigEntry<bool> DebugLogClassification;

        private static readonly Dictionary<string, ConfigEntry<bool>> _caseToggles =
            new Dictionary<string, ConfigEntry<bool>>();

        private static string _lastLoggedCategories;

        public static void Init(ConfigFile config)
        {
            // Descending Order so entries show top-to-bottom in declaration order.
            int order = 1000;
            ConfigEntry<T> Bind<T>(string section, string key, T def, string desc)
            {
                return config.Bind(section, key, def,
                    new ConfigDescription(desc, null, new ConfigurationManagerAttributes { Order = order-- }));
            }

            Enabled = Bind(General, "Enabled", true, "Use StashSort's layout when pressing Sort. When off, vanilla sort runs.");

            ContainersOnTop = Bind(Sorting, "Containers on top", true, "Place cases and other containers before everything else.");
            CategoryOrderSetting = config.Bind(Sorting, "Category order", CategoryOrder.Format(CategoryOrder.Default),
                new ConfigDescription("Order categories are sorted in. Click Edit, then move categories Up or Down. "
                    + "(In the .cfg file: comma-separated names; unknown names are ignored, missing ones appended.)",
                    null, new ConfigurationManagerAttributes { Order = order--, CustomDrawer = Ui.CategoryOrderDrawer.Draw }));
            FillPatternSetting = Bind(Sorting, "Fill pattern", FillPattern.TopDownLeftRight, "How sorted items fill the grid.");
            FirFirst = Bind(Sorting, "Found-in-raid first", false, "Within a category, list found-in-raid items first.");

            RouteToTags = Bind(PreSort, "Route into tagged containers", true,
                "Before sorting, move items into containers you've tagged with a map name (that map's keys), a currency (RUB, USD, EUR, GP, BTC), a category word (e.g. Meds, Ammo, Grenades) or a ?search (e.g. ?cat:Keys factory). Combine several with commas (e.g. RUB, USD). A Sell tag collects duplicate keys. Other tags are ignored.");
            TagPullFromSetting = Bind(PreSort, "Tagged containers pull from", TagPullFrom.CasesOnly,
                "Where tagged containers may take items from besides the loose grid. CasesOnly leaves backpacks, rigs and untagged Documents cases alone.");
            RouteToCases = Bind(PreSort, "Route into cases", true, "Before sorting, move loose items into matching cases.");
            foreach (var c in CaseTypes.All)
                _caseToggles[c.Name] = Bind(PreSort, "Route into " + c.Name, c.DefaultOn, "Allow routing loose items into: " + c.Name);
            _caseToggles[OtherContainers.CaseType] = Bind(PreSort, "Route into other containers", true,
                "Also route into containers not listed above (e.g. added by other mods), by what they accept. "
                + "Skips quest items, the Documents case and catch-all cases that take nearly anything.");
            RouteIntoLocked = Bind(PreSort, "Route into locked containers", false,
                "Let locked cases and locked tagged containers receive items. Nothing is taken out of them and they never move.");
            NestBags = Bind(PreSort, "Nest empty bags", false, "Put empty backpacks inside larger empty ones.");
            MergeStacks = Bind(PreSort, "Merge stacks", true, "Merge partial stacks before sorting (skipped if UI Fixes already does this).");
            MergeFirWithNonFir = Bind(PreSort, "Merge found-in-raid with non-FIR", false, "Allow merging stacks that differ in found-in-raid status.");

            SearchEnabled = Bind(Search, "Enable grid search", true, "Add a search filter field to the stash panel.");

            QuickMoveEnabled = Bind(QuickMove, "Enable quick move", true, "Ctrl-click moves into open containers (ignored if QuickMoveToContainer is installed).");
            QuickMoveAllOpenContainers = Bind(QuickMove, "Use all open containers", true, "Consider every open container window as a quick-move target.");

            ReservedRows = config.Bind(Reserved, "Reserved rows", 0,
                new ConfigDescription("Rows of the stash that Sort keeps free, as a dump area for new loot (0 = off). "
                    + "Applies to the stash only, not to opened containers.",
                    new AcceptableValueRange<int>(0, 50), new ConfigurationManagerAttributes { Order = order-- }));
            ReservedPositionSetting = Bind(Reserved, "Reserved area position", ReservedPosition.Top,
                "Where the reserved rows are. Top is where new items usually land (the first free cells).");
            SortReservedItems = Bind(Reserved, "Sort items in reserved area", false,
                "When on, Sort moves items in the reserved rows into the sorted stash, leaving them empty. "
                + "When off, those items stay where they are and the pre-sort steps skip them.");

            DebugLogClassification = Bind(Debug, "Log classification", false, "Log name | template id | category for each item during a sort.");
        }

        public static SortOptions BuildSortOptions()
        {
            List<string> unknown;
            var order = CategoryOrder.Parse(CategoryOrderSetting.Value, out unknown);
            var current = CategoryOrderSetting.Value ?? "";
            if (unknown.Count > 0 && current != _lastLoggedCategories)
                Plugin.LogSource.LogWarning("Ignoring unknown categories in 'Category order': " + string.Join(", ", unknown.ToArray()));
            _lastLoggedCategories = unknown.Count > 0 ? current : null;

            return new SortOptions
            {
                ContainersOnTop = ContainersOnTop.Value,
                Order = order,
                FirFirst = FirFirst.Value,
                Pattern = FillPatternSetting.Value,
            };
        }

        public static ISet<string> EnabledCaseTypes()
        {
            if (!RouteToCases.Value)
                return new HashSet<string>();
            return new HashSet<string>(_caseToggles.Where(kv => kv.Value.Value).Select(kv => kv.Key));
        }
    }
}
