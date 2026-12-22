using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Diz.LanguageExtensions;
using EFT.InventoryLogic;
using StashSort.Core;

namespace StashSort.Game
{
    /// <summary>
    /// Runs before the layout when Sort is pressed: nests empty bags, routes loose items into
    /// matching cases, then merges partial stacks. Works only on top-level items of the sorted
    /// container's grids. Pinned/locked items never move; locked containers never receive.
    /// Every operation is built as the game's UI does (<c>simulate: true</c>) and executed by
    /// <see cref="ItemController.TryRunNetworkTransaction"/>, which applies it and syncs the server.
    /// Stops at the first failed operation and returns its error.
    /// </summary>
    internal static class PrePass
    {
        private sealed class Counts
        {
            public int Nested;
            public int Routed;
            public int Merged;
        }

        public static async Task<Error> Run(CompoundItem container, InventoryController controller)
        {
            var counts = new Counts();
            Error error = null;

            if (Settings.NestBags.Value)
                error = await NestBags(container, controller, counts);

            if (error == null && Settings.RouteToCases.Value)
                error = await RouteToCases(container, controller, counts);

            string mergeNote = null;
            if (!Settings.MergeStacks.Value)
                mergeNote = "merge off";
            else if (!Compat.Read().ShouldWeMerge)
                mergeNote = "merge skipped: UI Fixes stacking on";
            else if (error == null)
                error = await MergeStacks(container, controller, counts);

            Plugin.Log.LogInfo(
                $"StashSort pre-pass: nested {counts.Nested} bags, routed {counts.Routed} items, merged {counts.Merged} stacks"
                + (mergeNote != null ? " (" + mergeNote + ")" : "")
                + (error != null ? "; stopped: " + error : ""));
            return error;
        }

        // ---- bags ---------------------------------------------------------------------------

        private static async Task<Error> NestBags(CompoundItem container, InventoryController controller, Counts counts)
        {
            var byId = new Dictionary<string, CompoundItem>();
            var bags = new List<BagInfo>();
            foreach (var item in TopLevel(container))
            {
                var bag = item as CompoundItem;
                if (bag == null || ItemClassifier.Classify(item) != Category.Backpacks)
                    continue;
                var sortItem = ItemClassifier.ToSortItem(item, !CanMove(item));
                byId[sortItem.Id] = bag;
                bags.Add(new BagInfo
                {
                    Item = sortItem,
                    IsEmpty = bag.IsEmpty,
                    InteriorCells = bag.Grids.Sum(g => g.GridWidth * g.GridHeight),
                });
            }
            if (bags.Count < 2)
                return null;

            var plan = BagNestPlanner.Plan(bags, (inner, outer) =>
                CanReceive(byId[inner.Id], byId[outer.Id])
                && FindAddress(byId[inner.Id], byId[outer.Id], controller) != null);

            foreach (var (inner, outer) in plan)
            {
                var innerItem = byId[inner.Id];
                var outerItem = byId[outer.Id];
                if (!CanMove(innerItem) || !CanReceive(innerItem, outerItem))
                    continue;
                var address = FindAddress(innerItem, outerItem, controller);
                if (address == null)
                    continue; // earlier nests used the room
                var error = await Execute(ItemManipulator.Move(innerItem, address, controller, simulate: true), controller);
                if (error != null)
                    return error;
                counts.Nested++;
            }
            return null;
        }

        // ---- cases --------------------------------------------------------------------------

        private static async Task<Error> RouteToCases(CompoundItem container, InventoryController controller, Counts counts)
        {
            var enabled = Settings.EnabledCaseTypes();
            if (enabled.Count == 0)
                return null;

            var items = TopLevel(container);
            var itemsById = new Dictionary<string, Item>();
            var caseById = new Dictionary<string, CompoundItem>();
            var targets = new List<CaseTarget>();
            var sources = new List<SortItem>();

            int order = 0;
            foreach (var item in items)
            {
                string caseType = CaseTypes.TypeOf(item.TemplateId.ToString());
                if (caseType == null)
                {
                    if (CanMove(item))
                    {
                        var sortItem = ItemClassifier.ToSortItem(item, false);
                        itemsById[sortItem.Id] = item;
                        sources.Add(sortItem);
                    }
                    continue;
                }

                var caseItem = item as CompoundItem;
                if (caseItem == null || caseItem.PinLockState == EItemPinLockState.Locked)
                    continue;
                string id = item.Id.ToString();
                caseById[id] = caseItem;
                targets.Add(new CaseTarget
                {
                    Id = id,
                    CaseType = caseType,
                    Specificity = Specificity(caseItem),
                    OrderInGrid = order++,
                });
            }
            if (targets.Count == 0 || sources.Count == 0)
                return null;

            Func<SortItem, CaseTarget, bool> accepts = (s, t) =>
                CanReceive(itemsById[s.Id], caseById[t.Id])
                && FindAddress(itemsById[s.Id], caseById[t.Id], controller) != null;

            foreach (var source in sources)
            {
                var candidates = RoutingPlanner.CandidatesFor(source, targets, enabled, accepts);
                if (candidates.Count == 0)
                    continue;

                var item = itemsById[source.Id];
                var target = caseById[candidates[0].Id];
                var address = FindAddress(item, target, controller);
                if (address == null)
                    continue;
                var error = await Execute(ItemManipulator.Move(item, address, controller, simulate: true), controller);
                if (error != null)
                    return error;
                counts.Routed++;
            }
            return null;
        }

        /// <summary>Total whitelisted ids across the case's grids; no whitelist = least specific.</summary>
        private static int Specificity(CompoundItem caseItem)
        {
            int total = 0;
            foreach (var grid in caseItem.Grids)
            {
                if (grid.Filters == null)
                    continue;
                foreach (var filter in grid.Filters)
                {
                    if (filter?.Filter != null)
                        total += filter.Filter.Length;
                }
            }
            return total == 0 ? int.MaxValue : total;
        }

        // ---- stacks -------------------------------------------------------------------------

        private static async Task<Error> MergeStacks(CompoundItem container, InventoryController controller, Counts counts)
        {
            var byId = new Dictionary<string, Item>();
            var stacks = new List<StackInfo>();
            foreach (var item in TopLevel(container))
            {
                if (item.StackMaxSize <= 1)
                    continue;
                string id = item.Id.ToString();
                byId[id] = item;
                // Used and unused ammo never stack together (TransferMaxStackCount rejects it).
                string key = item.TemplateId.ToString() + (item is Ammo ammo && ammo.IsUsed ? ":used" : "");
                stacks.Add(new StackInfo
                {
                    Id = id,
                    TemplateId = key,
                    Count = item.StackObjectsCount,
                    Max = item.StackMaxSize,
                    Fir = item.SpawnedInSession,
                    Fixed = !GridAdapter.IsMovable(item),
                });
            }

            var plan = StackMergePlanner.Plan(stacks, Settings.MergeFirWithNonFir.Value);
            foreach (var (fromId, toId, _) in plan)
            {
                var from = byId[fromId];
                var to = byId[toId];
                if (from.StackObjectsCount <= 0 || to.StackObjectsCount >= to.StackMaxSize)
                    continue;
                // Merges the whole stack when it fits, else transfers as much as fits (never empties
                // the source) — the same amount the planner computed.
                var error = await Execute(ItemManipulator.TransferOrMerge(from, to, controller, simulate: true), controller);
                if (error != null)
                    return error;
                counts.Merged++;
            }
            return null;
        }

        // ---- helpers ------------------------------------------------------------------------

        private static List<Item> TopLevel(CompoundItem container)
        {
            return container.Grids.SelectMany(g => g.Items).ToList();
        }

        /// <summary>
        /// The item is Free and nothing inside it is pinned or locked. Moving an item carries its
        /// contents and Move resets pinned descendants to Free, so either would break the
        /// "pinned/locked never move, PinLockState never changes" rule.
        /// </summary>
        private static bool CanMove(Item item)
        {
            return GridAdapter.IsMovable(item)
                && !item.GetAllItems().Any(i => !ReferenceEquals(i, item) && i.PinLockState != EItemPinLockState.Free);
        }

        /// <summary>Target is not locked, not the item, and not inside the item.</summary>
        private static bool CanReceive(Item item, CompoundItem target)
        {
            return target.PinLockState != EItemPinLockState.Locked
                && !ReferenceEquals(item, target)
                && !target.IsChildOf(item);
        }

        /// <summary>First spot in the target's grids where a simulated move of the item succeeds.</summary>
        private static GridItemAddress FindAddress(Item item, CompoundItem target, InventoryController controller)
        {
            foreach (var grid in target.Grids)
            {
                if (!grid.CanAccept(item))
                    continue;
                var address = grid.FindLocationForItem(item);
                if (address == null)
                    continue;
                if (ItemManipulator.Move(item, address, controller, simulate: true).Succeeded)
                    return address;
            }
            return null;
        }

        private static async Task<Error> Execute<T>(OperationResult<T> operation, InventoryController controller)
            where T : class, IOperationResult
        {
            if (operation.Failed)
                return operation.Error;
            var result = await controller.TryRunNetworkTransaction(operation);
            if (result.Failed)
                return new StringError(result.Error?.ToString() ?? "operation failed");
            return null;
        }
    }
}
