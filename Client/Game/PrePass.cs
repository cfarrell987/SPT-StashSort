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
    /// routes loose items into matching cases, then merges partial stacks. Moves top-level items of the sorted
    /// container's grids (and, for tags, the contents of containers on it); cases at any depth receive. Pinned/locked items never move; locked containers receive only with RouteIntoLocked, and nothing leaves them.
    /// Every operation is built as the game's UI does (<c>simulate: true</c>) and executed by
    /// <see cref="ItemController.TryRunNetworkTransaction"/>, which applies it and syncs the server.
    /// Stops at the first failed operation and returns its error.
    /// Items held in the stash's reserved area (<see cref="ReservedArea"/>) neither move nor receive,
    /// and nothing inside them is touched.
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
            _specificityByTemplate.Clear();
            ReservedArea.Capture(container, controller);
            _held = ReservedArea.Held(container, controller);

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

        /// <summary>
        /// Moves loose items on the sorted grid into matching cases: cases on the grid and cases inside
        /// other containers, at any depth (a Medicine case in a THICC). Cases never move here.
        /// </summary>
        private static async Task<Error> RouteToCases(CompoundItem container, InventoryController controller, Counts counts)
        {
            var enabled = Settings.EnabledCaseTypes();
            if (enabled.Count == 0)
                return null;

            var itemsById = new Dictionary<string, Item>();
            var caseById = new Dictionary<string, CompoundItem>();
            var targets = new List<CaseTarget>();
            var paths = new List<IReadOnlyList<int>>();
            var sources = new List<SortItem>();

            foreach (var item in TopLevel(container))
            {
                int? _;
                if (CaseTypeOf(item, out _) != null || !CanMove(item) || Tags.RuleOf(item).IsActive)
                    continue;
                var sortItem = ItemClassifier.ToSortItem(item, false);
                itemsById[sortItem.Id] = item;
                sources.Add(sortItem);
            }

            foreach (var (caseItem, path) in WalkContainers(container))
            {
                int? specificity;
                string caseType = CaseTypeOf(caseItem, out specificity);
                if (caseType == null
                    || !Receives(caseItem)
                    || Tags.RuleOf(caseItem).IsActive)
                    continue; // a tagged case only takes what its tag matches (RouteToTags)
                string id = caseItem.Id.ToString();
                caseById[id] = caseItem;
                targets.Add(new CaseTarget
                {
                    Id = id,
                    CaseType = caseType,
                    Specificity = specificity ?? Specificity(caseItem),
                    Preferred = CaseTypes.Preferred.Contains(caseType),
                });
                paths.Add(path);
            }
            if (targets.Count == 0 || sources.Count == 0)
                return null;
            var ranks = GridPath.Ranks(paths);
            for (int i = 0; i < targets.Count; i++)
                targets[i].OrderInGrid = ranks[i];
            var ordered = RoutingPlanner.Order(targets);

            // The case takes this kind of item (filters, lock, ancestry, category limit), room or not.
            Func<SortItem, CaseTarget, bool> takesKind = (s, t) =>
            {
                var item = itemsById[s.Id];
                var target = caseById[t.Id];
                var only = CaseTypes.OnlyCategory(t.CaseType);
                return (!only.HasValue || only.Value == s.Category)
                    && CanReceive(item, target, RoutesIntoLocked)
                    && target.Grids.Any(g => g.CanAccept(item));
            };

            // Partial stacks already in the cases, so stackables top them up before taking a cell.
            var stacks = new StackIndex();
            var stacksById = new Dictionary<string, Item>();
            foreach (var t in ordered)
                IndexStacks(t.Id, caseById[t.Id], stacks, stacksById);

            var full = new FullCaseCache();
            foreach (var source in sources)
            {
                var candidates = RoutingPlanner.CandidatesFromOrdered(source, ordered, enabled, takesKind);
                if (candidates.Count == 0)
                    continue;
                var item = itemsById[source.Id];

                // Stackables top up partial stacks already in the cases first, in routing order.
                var (topUpError, toppedUp) = await TopUpStacks(item, candidates.Select(c => c.Id).ToList(), stacks, stacksById, controller, counts);
                if (topUpError != null)
                    return topUpError;
                if (toppedUp)
                {
                    counts.Routed++;
                    continue;
                }

                foreach (var c in candidates)
                {
                    var address = FindAddress(item, caseById[c.Id], controller, full, source.Width, source.Height);
                    if (address == null)
                        continue;
                    var error = await Execute(ItemManipulator.Move(item, address, controller, simulate: true), controller);
                    if (error != null)
                        return error;
                    if (item.StackMaxSize > 1)
                    {
                        var info = ToStackInfo(item);
                        stacksById[info.Id] = item;
                        stacks.Add(c.Id, info);
                    }
                    counts.Routed++;
                    break;
                }
            }
            return null;
        }

        /// <summary>
        /// The routing case type of an item: a listed case type, or <see cref="OtherContainers.CaseType"/>
        /// for a container "Route into other containers" may fill (its specificity measured on the way); else null.
        /// </summary>
        private static string CaseTypeOf(Item item, out int? specificity)
        {
            specificity = null;
            string caseType = CaseTypes.TypeOf(item.TemplateId.ToString());
            int other;
            if (caseType == null && IsOtherContainer(item, out other))
            {
                caseType = OtherContainers.CaseType;
                specificity = other;
            }
            return caseType;
        }

        /// <summary>
        /// Every container reachable through the grids of <paramref name="container"/> (not itself), depth
        /// first, with its path: the reading order at each level from the sorted grid down. Backpacks and
        /// rigs are walked too, so a case inside one is found.
        /// </summary>
        private static List<(CompoundItem Container, List<int> Path)> WalkContainers(CompoundItem container)
        {
            var result = new List<(CompoundItem Container, List<int> Path)>();
            Walk(container, new List<int>(), result);
            return result;
        }

        private static void Walk(CompoundItem parent, List<int> prefix, List<(CompoundItem Container, List<int> Path)> result)
        {
            var grids = parent.Grids;
            if (grids == null)
                return;
            for (int g = 0; g < grids.Length; g++)
            {
                var grid = grids[g];
                foreach (var item in grid.Items)
                {
                    var compound = item as CompoundItem;
                    if (compound == null || compound.Grids == null || compound.Grids.Length == 0 || IsHeld(compound))
                        continue; // a held container, and everything in it, is left alone
                    var path = new List<int>(prefix) { ReadingOrder(g, grid, item) };
                    result.Add((compound, path));
                    Walk(compound, path, result);
                }
            }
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

        /// <summary>Adds the partial stacks directly inside a routing target to the index.</summary>
        private static void IndexStacks(string targetId, CompoundItem target, StackIndex stacks, Dictionary<string, Item> stacksById)
        {
            foreach (var inner in TopLevel(target))
            {
                if (inner.StackMaxSize <= 1)
                    continue;
                var info = ToStackInfo(inner);
                stacksById[info.Id] = inner;
                stacks.Add(targetId, info);
            }
        }

        /// <summary>
        /// Tops up partial stacks of the item's kind in the targets, in the order given, before it takes a
        /// free cell. Returns true when nothing is left of it. Non-stackables are left alone.
        /// </summary>
        private static async Task<(Error Error, bool Done)> TopUpStacks(Item item, IReadOnlyList<string> targetIds,
            StackIndex stacks, Dictionary<string, Item> stacksById, InventoryController controller, Counts counts)
        {
            if (item.StackMaxSize <= 1 || targetIds.Count == 0)
                return (null, false);
            var perTarget = stacks.For(StackKey(item), targetIds);
            var plan = StackFirstPlanner.Plan(ToStackInfo(item), perTarget, Settings.MergeFirWithNonFir.Value);
            foreach (var (toId, _) in plan.Merges)
            {
                var to = stacksById[toId];
                if (item.StackObjectsCount <= 0 || to.StackObjectsCount >= to.StackMaxSize)
                    continue;
                // Merges the whole stack when it fits, else moves as much as fits.
                var error = await Execute(ItemManipulator.TransferOrMerge(item, to, controller, simulate: true), controller);
                if (error != null)
                    return (error, false);
                stacks.SetCount(toId, to.StackObjectsCount);
                counts.Merged++;
            }
            return (null, plan.Remaining <= 0);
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
            var walk = WalkContainers(container);
            var targets = new List<TagTarget>();
            var paths = new List<IReadOnlyList<int>>();
            var targetById = new Dictionary<string, CompoundItem>();
            var rules = new Dictionary<Item, TagRule>();
            foreach (var item in topLevel)
                rules[item] = Tags.RuleOf(item);
            // Cases inside other containers stay where they are: never sources here.
            var nestedTargets = new HashSet<string>(StringComparer.Ordinal);
            var nestedTagged = new List<CompoundItem>();
            foreach (var (compound, path) in walk)
            {
                var rule = path.Count == 1 ? rules[compound] : Tags.RuleOf(compound);
                string id = compound.Id.ToString();
                if (path.Count > 1)
                {
                    int? _;
                    if (TagRoutingPlanner.StaysInPlace(path.Count, rule.IsActive, CaseTypeOf(compound, out _) != null))
                        nestedTargets.Add(id);
                    if (rule.IsActive)
                        nestedTagged.Add(compound);
                }
                if (!rule.IsActive || !Receives(compound))
                    continue;
                targetById[id] = compound;
                targets.Add(new TagTarget { Id = id, Rule = rule });
                paths.Add(path);
            }
            if (targets.Count == 0)
                return null;
            var ranks = GridPath.Ranks(paths);
            for (int i = 0; i < targets.Count; i++)
                targets[i].OrderInGrid = ranks[i];
            var orderedTargets = TagRoutingPlanner.Order(targets);

            var sources = new List<(Item Item, TagSource Source)>();
            foreach (var item in topLevel)
            {
                if (CanMove(item))
                    sources.Add((item, new TagSource { Item = ToTagItem(item), OwnRule = rules[item] }));
            }
            var pullFrom = Settings.TagPullFromSetting.Value;
            var readFrom = new List<(CompoundItem Container, TagRule Rule, bool Locked)>();
            foreach (var item in topLevel)
            {
                var source = item as CompoundItem;
                // Pinned containers may be emptied: pinning fixes position, not contents (spec, our call).
                if (source == null || IsHeld(source))
                    continue;
                var containerRule = rules[item];
                bool locked = source.PinLockState == EItemPinLockState.Locked;
                // A locked container is read only as a tagged target (RouteIntoLocked), and nothing leaves it.
                if (locked && !(containerRule.IsActive && RoutesIntoLocked))
                    continue;
                // A tagged container is always read, whatever the pull setting: items its tag no
                // longer matches (it was retagged) must leave it.
                if (!containerRule.IsActive
                    && !TagRoutingPlanner.MayPullFrom(ItemClassifier.Classify(source), source.TemplateId.ToString(), containerRule, pullFrom))
                    continue;
                readFrom.Add((source, containerRule, locked));
            }
            // Tagged cases inside other containers are read too, for the same reason.
            foreach (var nested in nestedTagged)
            {
                bool locked = nested.PinLockState == EItemPinLockState.Locked;
                if (!locked || RoutesIntoLocked)
                    readFrom.Add((nested, Tags.RuleOf(nested), locked));
            }
            foreach (var (source, containerRule, locked) in readFrom)
            {
                string containerId = source.Id.ToString();
                foreach (var child in source.Grids.SelectMany(g => g.Items).ToList())
                {
                    if (nestedTargets.Contains(child.Id.ToString()))
                        continue;
                    // Contents of a locked container count as copies and stack room but never move.
                    bool movable = !locked && CanMove(child);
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

            var duplicates = TagRoutingPlanner.Duplicates(sources.Select(x => x.Source), orderedTargets);
            var full = new FullCaseCache();
            var moved = new HashSet<string>(StringComparer.Ordinal);
            // Partial stacks already in the tagged containers, so stackables (money...) top them up first.
            var stacks = new StackIndex();
            var stacksById = new Dictionary<string, Item>();
            foreach (var t in orderedTargets)
                IndexStacks(t.Id, targetById[t.Id], stacks, stacksById);
            // Duplicates, then items leaving a tagged container, then everything else (see MoveOrder).
            var byItemId = sources.ToDictionary(x => x.Source.Item.Id, StringComparer.Ordinal);
            var ordered = TagRoutingPlanner.MoveOrder(sources.Select(x => x.Source).ToList(), duplicates)
                .Select(src => byItemId[src.Item.Id]).ToList();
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
                var choices = isDuplicate ? dup.Destinations : TagRoutingPlanner.CandidatesFromOrdered(source, orderedTargets, moved);
                var size = item.CalculateCellSize();

                bool placed = false;
                if (!isDuplicate)
                {
                    var receiving = choices.Where(c => CanReceive(item, targetById[c.Id], RoutesIntoLocked)).Select(c => c.Id).ToList();
                    var (topUpError, toppedUp) = await TopUpStacks(item, receiving, stacks, stacksById, controller, counts);
                    if (topUpError != null)
                        return topUpError;
                    if (toppedUp)
                    {
                        counts.Tagged++;
                        moved.Add(source.Item.Id);
                        if (source.ContainerId != null)
                            full.Forget(source.ContainerId);
                        continue;
                    }
                }
                foreach (var candidate in choices)
                {
                    var target = targetById[candidate.Id];
                    if (!CanReceive(item, target, RoutesIntoLocked))
                        continue;
                    var address = FindAddress(item, target, controller, full, size.X, size.Y);
                    if (address == null)
                        continue; // full or filtered: try the next one
                    var error = await Execute(ItemManipulator.Move(item, address, controller, simulate: true), controller);
                    if (error != null)
                        return error;
                    if (source.ContainerId != null)
                        full.Forget(source.ContainerId); // it has room again
                    if (item.StackMaxSize > 1)
                        IndexStacks(candidate.Id, target, stacks, stacksById); // its rest can top up later ones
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
                if (source.ContainerId != null)
                    full.Forget(source.ContainerId);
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
                if (grid.Items.Contains(item))
                    return ReadingOrder(g, grid, item);
            }
            return int.MaxValue;
        }

        private static int ReadingOrder(int gridIndex, EFT.InventoryLogic.Grid grid, Item item)
        {
            var loc = grid.GetItemLocation(item);
            return loc == null ? int.MaxValue : gridIndex * 1000000 + loc.y * 1000 + loc.x;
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
        /// <summary>Measured once per template per sort: cases of one template share their filters.</summary>
        private static readonly Dictionary<string, (int Value, bool Measured)> _specificityByTemplate =
            new Dictionary<string, (int Value, bool Measured)>(StringComparer.Ordinal);

        private static int Specificity(CompoundItem caseItem, out bool measured)
        {
            string template = caseItem.TemplateId.ToString();
            (int Value, bool Measured) known;
            if (_specificityByTemplate.TryGetValue(template, out known))
            {
                measured = known.Measured;
                return known.Value;
            }
            int value = MeasureSpecificity(caseItem, out measured);
            _specificityByTemplate[template] = (value, measured);
            return value;
        }

        private static int MeasureSpecificity(CompoundItem caseItem, out bool measured)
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
                if (item.StackMaxSize <= 1 || IsHeld(item))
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

        /// <summary>Top-level ids held in the reserved area for this run (see <see cref="ReservedArea"/>).</summary>
        private static HashSet<string> _held = new HashSet<string>(StringComparer.Ordinal);

        private static bool IsHeld(Item item)
        {
            return _held.Count > 0 && _held.Contains(item.Id.ToString());
        }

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
            return !IsHeld(item)
                && GridAdapter.IsMovable(item)
                && !item.GetAllItems().Any(i => i != item && i.PinLockState != EItemPinLockState.Free);
        }

        /// <summary>"Route into locked containers" is on: case and tag routing may fill locked containers.</summary>
        private static bool RoutesIntoLocked
        {
            get { return Settings.RouteIntoLocked.Value; }
        }

        /// <summary>The container may be a case or tag routing target: it is not locked, or RoutesIntoLocked.</summary>
        private static bool Receives(CompoundItem container)
        {
            return container.PinLockState != EItemPinLockState.Locked || RoutesIntoLocked;
        }

        /// <summary>
        /// Target is not locked (unless <paramref name="lockedOk"/>), not held in the reserved area, not the item,
        /// and not inside the item.
        /// </summary>
        private static bool CanReceive(Item item, CompoundItem target, bool lockedOk = false)
        {
            return (lockedOk || target.PinLockState != EItemPinLockState.Locked)
                && !IsHeld(target)
                && item != target
                && !target.IsChildOf(item);
        }

        /// <summary>
        /// As <see cref="FindAddress(Item, CompoundItem, InventoryController)"/>, skipping a target the cache
        /// knows has no room for an item this size, and recording it when the target accepts the item's
        /// kind but no grid has a free spot. <paramref name="width"/>/<paramref name="height"/> are unrotated.
        /// </summary>
        private static GridItemAddress FindAddress(Item item, CompoundItem target, InventoryController controller,
            FullCaseCache full, int width, int height)
        {
            string id = target.Id.ToString();
            if (full.KnownFull(id, width, height))
                return null;
            bool accepted = false, located = false;
            foreach (var grid in target.Grids)
            {
                if (!grid.CanAccept(item))
                    continue;
                accepted = true;
                var address = grid.FindLocationForItem(item);
                if (address == null)
                    continue;
                located = true;
                if (ItemManipulator.Move(item, address, controller, simulate: true).Succeeded)
                    return address;
            }
            if (accepted && !located)
                full.MarkFull(id, width, height);
            return null;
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
