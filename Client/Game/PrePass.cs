using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Diz.LanguageExtensions;
using EFT;
using EFT.InventoryLogic;
using SPTushonka.Reflection.Il2Cpp;
using StashSort.Core;

namespace StashSort.Game
{
    /// <summary>
    /// Runs before the layout when Sort is pressed: nests empty bags, fills tagged containers,
    /// routes loose items into matching cases, then merges partial stacks. Works only on top-level items of the sorted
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
            public int Tagged;
            public int Evicted;
            public int Duplicates;
            public int Routed;
            public int Merged;
        }

        public static async Task<Error> Run(CompoundItem container, InventoryController controller)
        {
            var counts = new Counts();
            Error error = null;
            Tags.ResetWarning();

            if (Settings.NestBags.Value)
                error = await NestBags(container, controller, counts);

            if (error == null && Settings.RouteToTags.Value)
                error = await RouteToTags(container, controller, counts);

            if (error == null && Settings.RouteToCases.Value)
                error = await RouteToCases(container, controller, counts);

            string mergeNote = null;
            if (!Settings.MergeStacks.Value)
                mergeNote = "merge off";
            else if (!Compat.Read().ShouldWeMerge)
                mergeNote = "merge skipped: UI Fixes stacking on";
            else if (error == null)
                error = await MergeStacks(container, controller, counts);

            Plugin.LogSource.LogInfo(
                $"StashSort pre-pass: nested {counts.Nested} bags, tagged {counts.Tagged} items (evicted {counts.Evicted}, duplicates {counts.Duplicates}), routed {counts.Routed} items, merged {counts.Merged} stacks"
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
                if (Tags.RuleOf(bag).IsActive)
                    continue; // a tagged bag stays on the grid so it can collect its items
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
                bool tagged = Tags.RuleOf(item).IsActive;
                int? specificity = null; // measured below for listed cases
                int otherSpecificity;
                if (caseType == null && IsOtherContainer(item, out otherSpecificity))
                {
                    caseType = OtherContainers.CaseType;
                    specificity = otherSpecificity;
                }
                if (caseType == null)
                {
                    if (CanMove(item) && !tagged)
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
                if (tagged)
                    continue; // a tagged case only takes what its tag matches (RouteToTags)
                string id = item.Id.ToString();
                caseById[id] = caseItem;
                targets.Add(new CaseTarget
                {
                    Id = id,
                    CaseType = caseType,
                    Specificity = specificity ?? Specificity(caseItem),
                    OrderInGrid = order++,
                    Preferred = CaseTypes.Preferred.Contains(caseType),
                });
            }
            if (targets.Count == 0 || sources.Count == 0)
                return null;

            // The case takes this kind of item (filters, lock, ancestry, category limit), room or not.
            Func<SortItem, CaseTarget, bool> takesKind = (s, t) =>
            {
                var item = itemsById[s.Id];
                var target = caseById[t.Id];
                var only = CaseTypes.OnlyCategory(t.CaseType);
                return (!only.HasValue || only.Value == s.Category)
                    && CanReceive(item, target)
                    && target.Grids.Any(g => g.CanAccept(item));
            };

            foreach (var source in sources)
            {
                var candidates = RoutingPlanner.CandidatesFor(source, targets, enabled, takesKind);
                if (candidates.Count == 0)
                    continue;
                var item = itemsById[source.Id];

                // Stackables top up partial stacks already in the cases first, in routing order.
                if (item.StackMaxSize > 1)
                {
                    var stackSource = ToStackInfo(item);
                    var stacksById = new Dictionary<string, Item>();
                    var perTarget = new List<IReadOnlyList<StackInfo>>();
                    foreach (var c in candidates)
                    {
                        var list = new List<StackInfo>();
                        foreach (var inner in TopLevel(caseById[c.Id]))
                        {
                            if (inner.StackMaxSize <= 1)
                                continue;
                            var info = ToStackInfo(inner);
                            stacksById[info.Id] = inner;
                            list.Add(info);
                        }
                        perTarget.Add(list);
                    }

                    var plan = StackFirstPlanner.Plan(stackSource, perTarget, Settings.MergeFirWithNonFir.Value);
                    foreach (var (toId, _) in plan.Merges)
                    {
                        var to = stacksById[toId];
                        if (item.StackObjectsCount <= 0 || to.StackObjectsCount >= to.StackMaxSize)
                            continue;
                        // Merges the whole stack when it fits, else moves as much as fits.
                        var mergeError = await Execute(ItemManipulator.TransferOrMerge(item, to, controller, simulate: true), controller);
                        if (mergeError != null)
                            return mergeError;
                        counts.Merged++;
                    }
                    if (plan.Remaining <= 0)
                    {
                        counts.Routed++;
                        continue;
                    }
                }

                foreach (var c in candidates)
                {
                    var address = FindAddress(item, caseById[c.Id], controller);
                    if (address == null)
                        continue;
                    var error = await Execute(ItemManipulator.Move(item, address, controller, simulate: true), controller);
                    if (error != null)
                        return error;
                    counts.Routed++;
                    break;
                }
            }
            return null;
        }

        /// <summary>
        /// A container not on the fixed case list that "Route into other containers" may fill
        /// (see <see cref="OtherContainers.Qualifies"/>). Fails closed when its filters can't be measured.
        /// </summary>
        private static bool IsOtherContainer(Item item, out int specificity)
        {
            specificity = int.MaxValue;
            var compound = item as CompoundItem;
            if (compound == null || !ItemClassifier.HasContainerBase(item))
                return false;
            bool excluded = CaseTypes.Excluded.Contains(item.TemplateId.ToString());
            bool measured;
            specificity = Specificity(compound, out measured);
            return measured && OtherContainers.Qualifies(true, item.QuestItem, excluded, specificity);
        }

        private static StackInfo ToStackInfo(Item item)
        {
            return new StackInfo
            {
                Id = item.Id.ToString(),
                TemplateId = StackKey(item),
                Count = item.StackObjectsCount,
                Max = item.StackMaxSize,
                Fir = item.SpawnedInSession,
                Fixed = !GridAdapter.IsMovable(item),
            };
        }

        // Used and unused ammo never stack together (TransferMaxStackCount rejects it).
        private static string StackKey(Item item)
        {
            return item.TemplateId.ToString() + (item is Ammo ammo && ammo.IsUsed ? ":used" : "");
        }

        // ---- tags ---------------------------------------------------------------------------

        /// <summary>
        /// Moves items into top-level containers whose tag is a map name, a category word or a ?query
        /// (a Sell tag only receives duplicate keys): loose items,
        /// and items inside other top-level containers the "pull from" setting allows. An item stays
        /// in a container whose tag already matches it; tagged containers themselves never move.
        /// Items a tagged container's tag doesn't match (it was retagged) go to a matching tagged
        /// container, else loose onto the sorted grid for case routing.
        /// </summary>
        private static async Task<Error> RouteToTags(CompoundItem container, InventoryController controller, Counts counts)
        {
            var topLevel = TopLevel(container);
            var targets = new List<TagTarget>();
            var targetById = new Dictionary<string, CompoundItem>();
            var rules = new Dictionary<Item, TagRule>();
            foreach (var item in topLevel)
            {
                var rule = Tags.RuleOf(item);
                rules[item] = rule;
                var compound = item as CompoundItem;
                if (!rule.IsActive || compound == null || compound.PinLockState == EItemPinLockState.Locked)
                    continue;
                string id = item.Id.ToString();
                targetById[id] = compound;
                targets.Add(new TagTarget { Id = id, Rule = rule, OrderInGrid = ReadingOrder(container, item) });
            }
            if (targets.Count == 0)
                return null;

            var sources = new List<(Item Item, TagSource Source)>();
            foreach (var item in topLevel)
            {
                if (CanMove(item))
                    sources.Add((item, new TagSource { Item = ToTagItem(item), OwnRule = rules[item] }));
            }
            var pullFrom = Settings.TagPullFromSetting.Value;
            foreach (var item in topLevel)
            {
                var source = item as CompoundItem;
                // Pinned containers may be emptied: pinning fixes position, not contents (spec, our call).
                if (source == null || source.PinLockState == EItemPinLockState.Locked)
                    continue;
                var containerRule = rules[item];
                // A tagged container is always read, whatever the pull setting: items its tag no
                // longer matches (it was retagged) must leave it.
                if (!containerRule.IsActive
                    && !TagRoutingPlanner.MayPullFrom(ItemClassifier.Classify(source), source.TemplateId.ToString(), containerRule, pullFrom))
                    continue;
                string containerId = source.Id.ToString();
                foreach (var child in source.Grids.SelectMany(g => g.Items).ToList())
                {
                    bool movable = CanMove(child);
                    // Pinned/locked items in a tagged container still count as copies (duplicate keys).
                    if (!movable && !containerRule.IsActive)
                        continue;
                    sources.Add((child, new TagSource
                    {
                        Item = ToTagItem(child),
                        OwnRule = Tags.RuleOf(child),
                        ContainerId = containerId,
                        ContainerRule = containerRule,
                        Fixed = !movable,
                    }));
                }
            }

            var duplicates = TagRoutingPlanner.Duplicates(sources.Select(x => x.Source), targets);
            var moved = new HashSet<string>(StringComparer.Ordinal);
            // Duplicates leave first, each followed straight away by the copy kept in its place, so
            // nothing else takes the freed slot. Then everything else.
            var byItemId = sources.ToDictionary(x => x.Source.Item.Id, StringComparer.Ordinal);
            var ordered = new List<(Item Item, TagSource Source)>();
            var queued = new HashSet<string>(StringComparer.Ordinal);
            foreach (var x in sources)
            {
                TagDuplicate d;
                if (!duplicates.TryGetValue(x.Source.Item.Id, out d) || !queued.Add(x.Source.Item.Id))
                    continue;
                ordered.Add(x);
                if (d.KeeperId != null && byItemId.ContainsKey(d.KeeperId) && queued.Add(d.KeeperId))
                    ordered.Add(byItemId[d.KeeperId]);
            }
            ordered.AddRange(sources.Where(x => queued.Add(x.Source.Item.Id)));
            foreach (var (item, source) in ordered)
            {
                if (source.Fixed)
                    continue;
                if (source.ContainerId != null && moved.Contains(source.ContainerId))
                    continue; // its container moved this pass: don't reach two levels deep

                TagDuplicate dup;
                bool isDuplicate = duplicates.TryGetValue(source.Item.Id, out dup);
                if (isDuplicate && dup.Stay)
                    continue;
                var choices = isDuplicate ? dup.Destinations : TagRoutingPlanner.CandidatesFor(source, targets, moved);

                bool placed = false;
                foreach (var candidate in choices)
                {
                    var target = targetById[candidate.Id];
                    if (!CanReceive(item, target))
                        continue;
                    var address = FindAddress(item, target, controller);
                    if (address == null)
                        continue; // full or filtered: try the next one
                    var error = await Execute(ItemManipulator.Move(item, address, controller, simulate: true), controller);
                    if (error != null)
                        return error;
                    if (isDuplicate)
                        counts.Duplicates++;
                    else
                        counts.Tagged++;
                    moved.Add(source.Item.Id);
                    placed = true;
                    break;
                }

                bool evict = isDuplicate ? dup.EvictIfNone : TagRoutingPlanner.ShouldEvict(source, moved);
                if (placed || !evict || !CanReceive(item, container))
                    continue;
                // Nothing tagged takes it: put it loose on the sorted grid, where case routing
                // (next step) or the layout takes care of it.
                var loose = FindAddress(item, container, controller);
                if (loose == null)
                    continue; // no room: it stays where it is
                var evictError = await Execute(ItemManipulator.Move(item, loose, controller, simulate: true), controller);
                if (evictError != null)
                    return evictError;
                counts.Evicted++;
                moved.Add(source.Item.Id);
            }
            return null;
        }

        /// <summary>Top-left first: grid index, then row, then column. Unknown positions sort last.</summary>
        private static int ReadingOrder(CompoundItem container, Item item)
        {
            for (int g = 0; g < container.Grids.Length; g++)
            {
                var grid = container.Grids[g];
                if (!grid.Items.Contains(item))
                    continue;
                var loc = grid.GetItemLocation(item);
                if (loc == null)
                    break;
                return g * 1000000 + loc.y * 1000 + loc.x;
            }
            return int.MaxValue;
        }

        private static TagItem ToTagItem(Item item)
        {
            return new TagItem
            {
                Id = item.Id.ToString(),
                TemplateId = item.TemplateId.ToString(),
                Name = item.Name.Localized(),
                ShortName = item.ShortName.Localized(),
                Category = ItemClassifier.Classify(item),
                IsGrenade = ItemClassifier.IsThrowable(item),
                UsesLeft = UsesLeft(item),
            };
        }

        /// <summary>Uses left on a key; int.MaxValue for unlimited keys, non-keys or when unreadable.</summary>
        private static int UsesLeft(Item item)
        {
            try
            {
                var key = item.GetItemComponent<KeyComponent>();
                if (key == null)
                    return int.MaxValue;
                int max = key.Template.MaximumNumberOfUsage;
                return max > 0 ? Math.Max(0, max - key.NumberOfUsages) : int.MaxValue;
            }
            catch (Exception)
            {
                return int.MaxValue;
            }
        }

        /// <summary>
        /// Items the case's whitelist covers, counting through base classes (a junk box that lists
        /// "Barter item" is broad; a dog tag case listing 10 tags is narrow). No whitelist = least specific.
        /// </summary>
        private static int Specificity(CompoundItem caseItem)
        {
            bool _;
            return Specificity(caseItem, out _);
        }

        /// <param name="measured">False when the item templates were unavailable and the result is
        /// only the filter entry count (too small to tell a catch-all case apart).</param>
        private static int Specificity(CompoundItem caseItem, out bool measured)
        {
            measured = false;
            var ids = new List<string>();
            foreach (var grid in caseItem.Grids)
            {
                if (grid.Filters == null)
                    continue;
                foreach (var filter in grid.Filters)
                {
                    if (filter?.Filter == null)
                        continue;
                    foreach (var id in filter.Filter)
                        ids.Add(id.ToString());
                }
            }
            if (ids.Count == 0)
                return int.MaxValue;
            try
            {
                var templates = Templates();
                measured = templates != null;
                return CaseSpecificity.Breadth(ids, id =>
                {
                    ItemTemplate t;
                    if (templates == null || !templates.TryGetValue(id, out t) || t.Children == null)
                        return null;
                    return t.Children.Select(c => c._id.ToString()).ToList();
                });
            }
            catch (Exception e)
            {
                Plugin.LogSource.LogWarning($"Could not measure case filters, using entry count: {e.Message}");
                measured = false;
                return ids.Count;
            }
        }

        private static Dictionary<string, ItemTemplate> _templates;

        private static Dictionary<string, ItemTemplate> Templates()
        {
            if (_templates != null)
                return _templates;
            var factory = Comfort.Common.Singleton<EFT.ItemFactory>.Instance;
            if (factory == null || factory.ItemTemplates == null)
                return null;
            var map = new Dictionary<string, ItemTemplate>(factory.ItemTemplates.Count, StringComparer.Ordinal);
            foreach (var kv in factory.ItemTemplates)
                map[kv.Key.ToString()] = kv.Value;
            _templates = map;
            return map;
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
                var info = ToStackInfo(item);
                byId[info.Id] = item;
                stacks.Add(info);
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
                && !item.GetAllItems().Any(i => i != item && i.PinLockState != EItemPinLockState.Free);
        }

        /// <summary>Target is not locked, not the item, and not inside the item.</summary>
        private static bool CanReceive(Item item, CompoundItem target)
        {
            return target.PinLockState != EItemPinLockState.Locked
                && item != target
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
            // Game tasks are IL2CPP tasks; AsManaged makes them awaitable on the main thread.
            var result = await controller.TryRunNetworkTransaction(operation).AsManaged();
            if (result.Failed)
                return new StringError(result.Error?.ToString() ?? "operation failed");
            return null;
        }
    }
}
