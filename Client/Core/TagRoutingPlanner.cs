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
    }

    public static class TagRoutingPlanner
    {
        public const string DocumentsCase = "590c60fc86f77412b13fddcf";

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
            var result = new List<TagTarget>();
            if (source == null || source.Item == null || targets == null)
                return result;
            if (source.ContainerId != null && movedContainers != null && movedContainers.Contains(source.ContainerId))
                return result;
            if (source.OwnRule != null && source.OwnRule.IsActive)
                return result;
            // Already in a matching tagged container: only a better-ranked one (a map tag over a
            // category or query tag) may take it; never shuffle between equals.
            int mustBeat = source.ContainerRule != null && source.ContainerRule.Matches(source.Item)
                ? source.ContainerRule.Rank
                : int.MaxValue;
            if (mustBeat == 0)
                return result;

            result.AddRange(targets.Where(t =>
                t != null
                && t.Rule != null
                && t.Rule.IsActive
                && t.Id != source.Item.Id
                && t.Id != source.ContainerId
                && t.Rule.Rank < mustBeat
                && t.Rule.Matches(source.Item)));

            return result
                .OrderBy(t => t.Rule.Rank)
                .ThenBy(t => t.OrderInGrid)
                .ThenBy(t => t.Id, StringComparer.Ordinal)
                .ToList();
        }

        /// <summary>
        /// Whether the item must leave its container even when no tagged container takes it: it sits
        /// in a container with an active tag that doesn't match it (e.g. the case was retagged).
        /// The game side then moves it loose onto the sorted grid, where case routing picks it up.
        /// Tagged containers never move, and items of a container moved this pass are left alone.
        /// </summary>
        public static bool ShouldEvict(TagSource source, ISet<string> movedContainers)
        {
            if (source == null || source.Item == null || source.ContainerId == null)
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
