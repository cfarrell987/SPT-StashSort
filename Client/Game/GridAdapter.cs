using System;
using System.Collections.Generic;
using System.Linq;
using Diz.LanguageExtensions;
using EFT.InventoryLogic;
using StashSort.Core;
using Il2CppList = Il2CppSystem.Collections.Generic;

namespace StashSort.Game
{
    /// <summary>
    /// Maps a container's grids to Core models and turns Core placements back into the
    /// game's sort transaction (see docs/notes/game-hooks.md §1–§3).
    /// </summary>
    internal static class GridAdapter
    {
        /// <summary>Vanilla sort moves only Free items; pinned and locked stay put.</summary>
        public static bool IsMovable(Item item)
        {
            return item.PinLockState == EItemPinLockState.Free;
        }

        /// <summary>
        /// Reads grid sizes and every grid item. Fixed items carry their current position: pinned and
        /// locked ones, and those in <paramref name="held"/> (items left in the reserved area). Every
        /// grid gets <paramref name="zone"/> as its reserved rows. Does not mutate anything.
        /// </summary>
        public static (List<GridSpace> grids, List<SortItem> items, Dictionary<string, Item> byId) Read(
            CompoundItem container, ReservedZone zone, ISet<string> held)
        {
            var grids = new List<GridSpace>();
            var items = new List<SortItem>();
            var byId = new Dictionary<string, Item>();
            bool log = Settings.DebugLogClassification.Value;

            var gameGrids = container.Grids;
            for (int g = 0; g < gameGrids.Length; g++)
            {
                var grid = gameGrids[g];
                grids.Add(new GridSpace(grid.GridWidth, grid.GridHeight, zone));
                foreach (var item in grid.Items)
                {
                    bool fixedItem = !IsMovable(item) || held.Contains(item.Id.ToString());
                    var sortItem = ItemClassifier.ToSortItem(item, fixedItem);
                    if (fixedItem)
                    {
                        var location = grid.GetItemLocation(item);
                        if (location == null)
                            throw new InvalidOperationException("No grid location for fixed item " + sortItem.Id);
                        sortItem.GridIndex = g;
                        sortItem.X = location.x;
                        sortItem.Y = location.y;
                        sortItem.Rotated = location.r == ItemRotation.Vertical;
                    }
                    else if (log)
                    {
                        Plugin.LogSource.LogInfo(sortItem.Name + " | " + sortItem.TemplateId + " | " + sortItem.Category);
                    }
                    items.Add(sortItem);
                    byId[sortItem.Id] = item;
                }
            }
            return (grids, items, byId);
        }

        /// <summary>
        /// Mirrors vanilla Sort's transaction: removes every movable item for real, adds each at its
        /// placement, and wraps both in an <see cref="ApplySortItemsPositionResult"/>. All-or-nothing:
        /// on any failure (error or exception) everything is rolled back before returning/throwing.
        /// When <paramref name="simulate"/> is set the changes are rolled back on success too.
        /// Items in <paramref name="held"/> stay put, as pinned ones do.
        /// </summary>
        public static OperationResult<ApplySortItemsPositionResult> BuildResult(
            CompoundItem container, InventoryController controller, List<Placement> placements,
            Dictionary<string, Item> byId, ISet<string> held, bool simulate)
        {
            var grids = container.Grids;
            var movable = grids.SelectMany(g => g.Items)
                .Where(i => IsMovable(i) && !held.Contains(i.Id.ToString())).ToList();

            // Validate the plan before touching anything: exactly one placement per movable item.
            var planned = new List<KeyValuePair<Item, Placement>>(placements.Count);
            var seen = new HashSet<Item>();
            var movableSet = new HashSet<Item>(movable);
            foreach (var p in placements)
            {
                Item item;
                if (p.Item == null || !byId.TryGetValue(p.Item.Id, out item) || !movableSet.Contains(item)
                    || !seen.Add(item) || p.GridIndex < 0 || p.GridIndex >= grids.Length)
                {
                    Plugin.LogSource.LogWarning("Layout plan does not match the container contents; not applying it.");
                    return new AutomaticSortFailedError(container);
                }
                planned.Add(new KeyValuePair<Item, Placement>(item, p));
            }
            if (seen.Count != movable.Count)
            {
                Plugin.LogSource.LogWarning("Layout plan does not place every movable item; not applying it.");
                return new AutomaticSortFailedError(container);
            }

            // Game lists: RollBack and the result constructor take IL2CPP collections.
            var removes = new Il2CppList.List<ContainerRemoveResult>();
            var adds = new Il2CppList.List<GridAddResult>();
            bool rolledBack = false;
            void RollBackAll()
            {
                if (rolledBack)
                    return;
                rolledBack = true;
                InventoryOperationExtensions.RollBack<GridAddResult>(adds.Cast<Il2CppList.IReadOnlyList<GridAddResult>>());
                InventoryOperationExtensions.RollBack<ContainerRemoveResult>(removes.Cast<Il2CppList.IReadOnlyList<ContainerRemoveResult>>());
            }

            try
            {
                foreach (var item in movable)
                {
                    var removed = item.Parent.Remove(item, simulate: false);
                    if (removed.Failed)
                    {
                        RollBackAll();
                        return removed.Error;
                    }
                    removes.Add(removed.Value);
                }

                foreach (var kv in planned)
                {
                    var p = kv.Value;
                    var location = new LocationInGrid(p.X, p.Y, p.Rotated ? ItemRotation.Vertical : ItemRotation.Horizontal);
                    var added = grids[p.GridIndex].Add(kv.Key, location, simulate: false);
                    if (added.Failed)
                    {
                        RollBackAll();
                        return added.Error;
                    }
                    adds.Add(added.Value);
                }

                if (simulate)
                    RollBackAll();

                return new ApplySortItemsPositionResult(container,
                    removes.Cast<Il2CppList.IEnumerable<ContainerRemoveResult>>(),
                    adds.Cast<Il2CppList.IEnumerable<GridAddResult>>(), controller);
            }
            catch
            {
                RollBackAll();
                throw;
            }
        }
    }
}
