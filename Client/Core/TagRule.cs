using System;
using System.Collections.Generic;
using System.Linq;

namespace StashSort.Core
{
    /// <summary>What a tag rule needs to know about an item.</summary>
    public sealed class TagItem
    {
        public string Id { get; set; }
        public string TemplateId { get; set; }
        public string Name { get; set; }
        public string ShortName { get; set; }
        public Category Category { get; set; }
    }

    public enum TagRuleKind { None, Map, Query }

    /// <summary>Canonical map names and the tag forms that select each (whole tag, case ignored).</summary>
    public static class MapNames
    {
        private static readonly Dictionary<string, string> _forms =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                { "customs", "Customs" },
                { "factory", "Factory" },
                { "night factory", "Factory" },
                { "woods", "Woods" },
                { "shoreline", "Shoreline" },
                { "interchange", "Interchange" },
                { "reserve", "Reserve" },
                { "lighthouse", "Lighthouse" },
                { "streets", "Streets of Tarkov" },
                { "streets of tarkov", "Streets of Tarkov" },
                { "labs", "The Lab" },
                { "lab", "The Lab" },
                { "the lab", "The Lab" },
                { "ground zero", "Ground Zero" },
                { "gz", "Ground Zero" },
                { "terminal", "Terminal" },
                { "labyrinth", "The Labyrinth" },
                { "the labyrinth", "The Labyrinth" },
            };

        private static readonly IReadOnlyList<string> _all = _forms.Values.Distinct().ToList();

        public static IReadOnlyList<string> All { get { return _all; } }

        /// <summary>Canonical map name the text names, or null.</summary>
        public static string Canonical(string text)
        {
            if (string.IsNullOrWhiteSpace(text))
                return null;
            var collapsed = string.Join(" ", text.Split((char[])null, StringSplitOptions.RemoveEmptyEntries));
            string map;
            return _forms.TryGetValue(collapsed, out map) ? map : null;
        }
    }

    /// <summary>
    /// A container tag read as a routing rule: a map name (that map's keys), a <c>?query</c> in the
    /// grid-search syntax, or None for any other tag (the container behaves as untagged).
    /// </summary>
    public sealed class TagRule
    {
        private static readonly TagRule _none = new TagRule(TagRuleKind.None, null, null);

        private readonly SearchQuery _query;

        private TagRule(TagRuleKind kind, string map, SearchQuery query)
        {
            Kind = kind;
            Map = map;
            _query = query;
        }

        public TagRuleKind Kind { get; private set; }

        /// <summary>Canonical map name for a Map rule; null otherwise.</summary>
        public string Map { get; private set; }

        public bool IsActive { get { return Kind != TagRuleKind.None; } }

        public static TagRule None { get { return _none; } }

        public static TagRule Parse(string tag)
        {
            if (string.IsNullOrWhiteSpace(tag))
                return _none;
            var text = tag.Trim();
            if (text[0] == '?')
            {
                // An empty query matches everything: never route on one.
                var query = SearchQuery.Parse(text.Substring(1));
                return query.IsEmpty ? _none : new TagRule(TagRuleKind.Query, null, query);
            }
            var map = MapNames.Canonical(text);
            return map != null ? new TagRule(TagRuleKind.Map, map, null) : _none;
        }

        /// <summary>Whether the item itself (never its contents) belongs here.</summary>
        public bool Matches(TagItem item)
        {
            if (item == null)
                return false;
            switch (Kind)
            {
                case TagRuleKind.Map:
                    return KeyMaps.MapsOf(item.TemplateId).Contains(Map);
                case TagRuleKind.Query:
                    return _query.Matches(item.Name, item.ShortName, item.Category);
                default:
                    return false;
            }
        }
    }
}
