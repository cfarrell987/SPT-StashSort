using System;
using System.Collections.Generic;
using System.Linq;

namespace StashSort.Core
{
    /// <summary>Where tagged containers may take items from, besides the loose grid.</summary>
    public enum TagPullFrom { CasesOnly, AllContainers }

    /// <summary>A tagged container on the sorted grid.</summary>
    public sealed class TagTarget
    {
        public string Id { get; set; }
        public TagRule Rule { get; set; } = TagRule.None;
        public int OrderInGrid { get; set; }
    }

    /// <summary>A movable item, loose on the sorted grid or inside a top-level container.</summary>
    public sealed class TagSource
    {
        public TagItem Item { get; set; }
        /// <summary>The item's own tag rule (a tagged container never moves).</summary>
        public TagRule OwnRule { get; set; } = TagRule.None;
        /// <summary>Container the item sits in; null when loose on the sorted grid.</summary>
        public string ContainerId { get; set; }
        public TagRule ContainerRule { get; set; } = TagRule.None;
        /// <summary>Pinned/locked (or holding such): counted as a copy where it sits, never moved.</summary>
        public bool Fixed { get; set; }
    }

    /// <summary>What to do with a duplicate key instead of normal routing.</summary>
    public sealed class TagDuplicate
    {
        /// <summary>Leave it where it is.</summary>
        public bool Stay { get; set; }
        /// <summary>Containers to try in order (Sell, then Keys).</summary>
        public List<TagTarget> Destinations { get; set; } = new List<TagTarget>();
        /// <summary>When no destination takes it, put it loose on the sorted grid (it is leaving its home).</summary>
        public bool EvictIfNone { get; set; }
        /// <summary>The copy kept for this key in its home; the game side moves it right after this one leaves.</summary>
        public string KeeperId { get; set; }
    }

    public static class TagRoutingPlanner
    {
        public const string DocumentsCase = "590c60fc86f77412b13fddcf";

        /// <summary>
        /// A case inside another container (depth 2 or more) that some routing step could fill stays
        /// where it is: never a source, whatever the case toggles. Cases on the grid (depth 1) keep their
        /// 0.3.0 behaviour.
        /// </summary>
        public static bool StaysInPlace(int depth, bool tagged, bool isCase)
        {
            return depth > 1 && (tagged || isCase);
        }

        /// <summary>
        /// Tagged containers the item may move into, first choice first: map tags before category and
        /// query tags, then grid order. Empty when the item is itself a tagged container. An item
        /// already in a container whose tag matches it is only offered better-ranked containers.
        /// Room, filter and lock checks are the game side's.
        /// </summary>
        public static List<TagTarget> CandidatesFor(TagSource source, IEnumerable<TagTarget> targets)
        {
            return CandidatesFor(source, targets, null);
        }

        /// <param name="movedContainers">
        /// Containers already moved this pass. Their items are skipped: the container now sits
        /// inside a tagged one, and reaching into it would go two levels deep.
        /// </param>
        public static List<TagTarget> CandidatesFor(TagSource source, IEnumerable<TagTarget> targets, ISet<string> movedContainers)
        {
            if (targets == null)
                return new List<TagTarget>();
            return CandidatesFromOrdered(source, Order(targets), movedContainers);
        }

        /// <summary>Grid order, nulls dropped. Rank depends on the item (multi-tags), so
        /// <see cref="CandidatesFromOrdered"/> ranks per item; a step sorts once and filters per item.</summary>
        public static List<TagTarget> Order(IEnumerable<TagTarget> targets)
        {
            return targets
                .Where(t => t != null)
                .OrderBy(t => t.OrderInGrid)
                .ThenBy(t => t.Id, StringComparer.Ordinal)
                .ToList();
        }

        /// <summary>As <see cref="CandidatesFor(TagSource, IEnumerable{TagTarget}, ISet{string})"/>, from targets
        /// already in <see cref="Order"/>; keeps their order.</summary>
        public static List<TagTarget> CandidatesFromOrdered(TagSource source, IReadOnlyList<TagTarget> ordered, ISet<string> movedContainers)
        {
            var result = new List<TagTarget>();
            if (source == null || source.Item == null || ordered == null || source.Fixed)
                return result;
            if (source.ContainerId != null && movedContainers != null && movedContainers.Contains(source.ContainerId))
                return result;
            if (source.OwnRule != null && source.OwnRule.IsActive)
                return result;
            // Already in a matching tagged container: only a better-ranked one (a map tag over a
            // category or query tag) may take it; never shuffle between equals. Ranks are the item's:
            // a multi-tag ranks by the part that matches it.
            int mustBeat = source.ContainerRule != null ? source.ContainerRule.RankFor(source.Item) : int.MaxValue;
            if (mustBeat == 0)
                return result;

            var matching = new List<(TagTarget Target, int Rank)>();
            foreach (var t in ordered)
            {
                if (t == null || t.Rule == null || !t.Rule.IsActive || t.Id == source.Item.Id || t.Id == source.ContainerId)
                    continue;
                int rank = t.Rule.RankFor(source.Item);
                if (rank < mustBeat)
                    matching.Add((t, rank));
            }
            // Stable: within a rank, keeps the grid order of `ordered`.
            result.AddRange(matching.OrderBy(m => m.Rank).Select(m => m.Target));
            return result;
        }

        /// <summary>
        /// Duplicate keys, keyed by item id: for each (home container, key template) one copy stays and
        /// the others get a <see cref="TagDuplicate"/> decision. A key's home is the tagged, non-Sell
        /// container it would end up in (its first candidate, else the matching tagged container it
        /// sits in). Keeper: a fixed copy, else most uses left, then already home, then lowest id.
        /// Duplicates go to Sell containers, then Keys containers (not when home is a Keys container).
        /// </summary>
        public static Dictionary<string, TagDuplicate> Duplicates(IEnumerable<TagSource> sources, IReadOnlyList<TagTarget> targets)
        {
            var result = new Dictionary<string, TagDuplicate>(StringComparer.Ordinal);
            if (sources == null || targets == null)
                return result;
            var byId = new Dictionary<string, TagTarget>(StringComparer.Ordinal);
            foreach (var t in targets)
                if (t != null && t.Id != null && t.Rule != null)
                    byId[t.Id] = t;
            Func<IEnumerable<TagTarget>, List<TagTarget>> inOrder = ts => ts
                .OrderBy(t => t.OrderInGrid).ThenBy(t => t.Id, StringComparer.Ordinal).ToList();
            var sells = inOrder(byId.Values.Where(t => t.Rule.Kind == TagRuleKind.Sell));
            var keysCases = inOrder(byId.Values.Where(t => t.Rule.IsKeysCategory));

            var groups = new Dictionary<string, List<TagSource>>(StringComparer.Ordinal);
            foreach (var s in sources)
            {
                if (s == null || s.Item == null || s.Item.Category != Category.Keys || s.Item.TemplateId == null)
                    continue;
                string home = HomeOf(s, targets, byId);
                if (home == null)
                    continue;
                List<TagSource> list;
                var key = home + "|" + s.Item.TemplateId;
                if (!groups.TryGetValue(key, out list))
                    groups[key] = list = new List<TagSource>();
                list.Add(s);
            }

            foreach (var kv in groups)
            {
                var copies = kv.Value;
                if (copies.Count < 2)
                    continue;
                var home = byId[kv.Key.Substring(0, kv.Key.IndexOf('|'))];
                bool keysHome = home.Rule.IsKeysCategory;
                var dests = sells.Concat(keysHome ? Enumerable.Empty<TagTarget>() : keysCases)
                    .Where(t => t.Id != home.Id).ToList();
                if (keysHome && dests.Count == 0)
                    continue; // a Keys container without a Sell container may hold copies

                var keepers = copies.Where(c => c.Fixed).ToList();
                if (keepers.Count == 0)
                {
                    keepers.Add(copies
                        .OrderByDescending(c => c.Item.UsesLeft)
                        .ThenBy(c => c.ContainerId == home.Id ? 0 : 1)
                        .ThenBy(c => c.Item.Id, StringComparer.Ordinal)
                        .First());
                }

                foreach (var dup in copies)
                {
                    if (dup.Fixed || keepers.Contains(dup))
                        continue;
                    bool inHome = dup.ContainerId == home.Id;
                    int at = dests.FindIndex(t => t.Id == dup.ContainerId);
                    var better = at >= 0 ? dests.Take(at).ToList() : dests;
                    // Leaving its home, or sitting in a tagged container whose tag doesn't match it:
                    // it must not stay, so it goes loose when no destination takes it.
                    bool strayInTagged = !inHome && at < 0 && ShouldEvict(dup, null);
                    var decision = new TagDuplicate
                    {
                        Destinations = better,
                        EvictIfNone = (inHome && !keysHome) || strayInTagged,
                        KeeperId = keepers[0].Fixed ? null : keepers[0].Item.Id,
                    };
                    decision.Stay = better.Count == 0 && !decision.EvictIfNone;
                    result[dup.Item.Id] = decision;
                }
            }
            return result;
        }

        private static string HomeOf(TagSource s, IReadOnlyList<TagTarget> targets, Dictionary<string, TagTarget> byId)
        {
            TagTarget container;
            bool inTagged = s.ContainerId != null && byId.TryGetValue(s.ContainerId, out container)
                && container.Rule.Kind != TagRuleKind.Sell;
            if (s.Fixed)
                return inTagged ? s.ContainerId : null;
            var first = CandidatesFor(s, targets).FirstOrDefault();
            if (first != null)
                return first.Id;
            if (inTagged && s.ContainerRule != null && s.ContainerRule.Matches(s.Item))
                return s.ContainerId;
            return null;
        }

        /// <summary>
        /// Whether the item must leave its container even when no tagged container takes it: it sits
        /// in a container with an active tag that doesn't match it (e.g. the case was retagged).
        /// The game side then moves it loose onto the sorted grid, where case routing picks it up.
        /// Tagged containers never move, and items of a container moved this pass are left alone.
        /// </summary>
        /// <summary>
        /// The order to move sources in. Duplicates first, each followed straight away by the copy kept in
        /// its place, so nothing else takes the freed slot. Then items leaving a tagged container their
        /// tag no longer matches (<see cref="ShouldEvict"/>), so the room they free is there for the items
        /// filling that container. Then everything else. Source order is kept within each group.
        /// </summary>
        public static List<TagSource> MoveOrder(IReadOnlyList<TagSource> sources, IReadOnlyDictionary<string, TagDuplicate> duplicates)
        {
            var result = new List<TagSource>(sources.Count);
            var byId = new Dictionary<string, TagSource>(StringComparer.Ordinal);
            foreach (var s in sources)
                byId[s.Item.Id] = s;
            var queued = new HashSet<string>(StringComparer.Ordinal);
            foreach (var s in sources)
            {
                TagDuplicate d;
                if (!duplicates.TryGetValue(s.Item.Id, out d) || !queued.Add(s.Item.Id))
                    continue;
                result.Add(s);
                if (d.KeeperId != null && byId.ContainsKey(d.KeeperId) && queued.Add(d.KeeperId))
                    result.Add(byId[d.KeeperId]);
            }
            result.AddRange(sources.Where(s => ShouldEvict(s, null) && queued.Add(s.Item.Id)));
            result.AddRange(sources.Where(s => queued.Add(s.Item.Id)));
            return result;
        }

        public static bool ShouldEvict(TagSource source, ISet<string> movedContainers)
        {
            if (source == null || source.Item == null || source.ContainerId == null || source.Fixed)
                return false;
            if (source.OwnRule != null && source.OwnRule.IsActive)
                return false;
            if (movedContainers != null && movedContainers.Contains(source.ContainerId))
                return false;
            return source.ContainerRule != null
                && source.ContainerRule.IsActive
                && !source.ContainerRule.Matches(source.Item);
        }

        /// <summary>
        /// Whether items may be taken out of a top-level container. Cases only leaves backpacks, rigs
        /// and Documents cases without an active tag alone (players pack those by hand).
        /// Locked containers are excluded by the game side.
        /// </summary>
        public static bool MayPullFrom(Category containerCategory, string containerTemplateId, TagRule containerRule, TagPullFrom pullFrom)
        {
            if (pullFrom == TagPullFrom.AllContainers)
                return true;
            if (containerCategory == Category.Backpacks || containerCategory == Category.Rigs)
                return false;
            if (containerTemplateId == DocumentsCase)
                return containerRule != null && containerRule.IsActive;
            return true;
        }
    }
}
