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
        /// <summary>A throwable (grenade); set by the game side from the template chain.</summary>
        public bool IsGrenade { get; set; }
        /// <summary>Uses left on a key; <see cref="int.MaxValue"/> for unlimited or non-keys.</summary>
        public int UsesLeft { get; set; } = int.MaxValue;
    }

    public enum TagRuleKind { None, Map, Query, Category, Sell, Currency, Multi }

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
                { "icebreaker", "Icebreaker" },
            };

        private static readonly IReadOnlyList<string> _all = _forms.Values.Distinct().ToList();

        public static IReadOnlyList<string> All { get { return _all; } }

        /// <summary>Canonical map name the text names, or null.</summary>
        public static string Canonical(string text)
        {
            string map;
            var collapsed = Collapse(text);
            return collapsed != null && _forms.TryGetValue(collapsed, out map) ? map : null;
        }

        /// <summary>Trimmed, inner whitespace collapsed to single spaces; null when blank.</summary>
        internal static string Collapse(string text)
        {
            if (string.IsNullOrWhiteSpace(text))
                return null;
            return string.Join(" ", text.Split((char[])null, StringSplitOptions.RemoveEmptyEntries));
        }
    }

    /// <summary>
    /// Currency tags (whole tag, case ignored): each collects one kind of money, by template. Physical
    /// Bitcoin counts too, though the game files it as a barter item.
    /// </summary>
    public static class CurrencyTags
    {
        public const string Roubles = "5449016a4bdc2d6f028b456f";
        public const string Dollars = "5696686a4bdc2da3298b456a";
        public const string Euros = "569668774bdc2da2298b4568";
        public const string GpCoins = "5d235b4d86f7742e017bc88a";
        public const string Bitcoin = "59faff1d86f7746c51718c9c";

        private static readonly Dictionary<string, string> _forms =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                { "rub", Roubles }, { "rouble", Roubles }, { "roubles", Roubles },
                { "ruble", Roubles }, { "rubles", Roubles }, { "\u20bd", Roubles },
                { "usd", Dollars }, { "dollar", Dollars }, { "dollars", Dollars }, { "$", Dollars },
                { "eur", Euros }, { "euro", Euros }, { "euros", Euros }, { "\u20ac", Euros },
                { "gp", GpCoins }, { "gp coin", GpCoins }, { "gp coins", GpCoins },
                { "btc", Bitcoin }, { "bitcoin", Bitcoin }, { "bitcoins", Bitcoin }, { "physical bitcoin", Bitcoin },
            };

        /// <summary>Template id of the money the tag names, or null.</summary>
        public static string TemplateOf(string text)
        {
            string templateId;
            var collapsed = MapNames.Collapse(text);
            return collapsed != null && _forms.TryGetValue(collapsed, out templateId) ? templateId : null;
        }
    }

    /// <summary>Plain category words a tag may be (whole tag, case ignored). Other and Containers are left out.</summary>
    public static class CategoryTags
    {
        // Synonyms only. Every Category name (spaces ignored, e.g. "Ammo Boxes") is a tag on its
        // own, read from the enum so a new or renamed category is picked up without editing this.
        private static readonly Dictionary<string, Category> _synonyms =
            new Dictionary<string, Category>(StringComparer.OrdinalIgnoreCase)
            {
                { "medical", Category.Meds },
                { "injectors", Category.Stims },
                { "food", Category.Provisions },
                { "mags", Category.Magazines },
                { "cash", Category.Money },
                { "intel", Category.Info },
                { "guns", Category.Weapons },
                { "mods", Category.WeaponParts },
            };

        private static readonly HashSet<string> _grenades =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "grenades", "throwables" };

        /// <summary>
        /// True when the tag is a category word: <paramref name="category"/> is set, or
        /// <paramref name="grenades"/> for the grenade words (grenades have no category of their own).
        /// </summary>
        public static bool TryParse(string text, out Category? category, out bool grenades)
        {
            category = null;
            grenades = false;
            var collapsed = MapNames.Collapse(text);
            if (collapsed == null)
                return false;
            if (_grenades.Contains(collapsed))
            {
                grenades = true;
                return true;
            }
            Category c;
            if (_synonyms.TryGetValue(collapsed, out c) || TryEnumName(collapsed, out c))
            {
                category = c;
                return true;
            }
            return false;
        }

        private static bool TryEnumName(string text, out Category category)
        {
            category = default(Category);
            var name = text.Replace(" ", "");
            foreach (var ch in name)
            {
                if (!char.IsLetter(ch))
                    return false; // Enum.TryParse would also accept "7"
            }
            if (!Enum.TryParse(name, true, out category))
                return false;
            return category != Category.Other && category != Category.Containers;
        }
    }

    /// <summary>
    /// A container tag read as a routing rule: a map name (that map's keys), a <c>?query</c> in the
    /// grid-search syntax, a currency (<see cref="CurrencyTags"/>), a category word (<see cref="CategoryTags"/>), or None for any other tag
    /// (the container behaves as untagged). A tag with commas is several rules (<see cref="TagRuleKind.Multi"/>):
    /// <c>RUB, USD</c> or <c>Meds, Stims</c> collects what any part matches.
    /// </summary>
    public sealed class TagRule
    {
        private static readonly TagRule _none = new TagRule(TagRuleKind.None, null, null);
        private static readonly TagRule _sell = new TagRule(TagRuleKind.Sell, null, null);

        private static readonly HashSet<string> _sellForms =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "sell", "dupes", "duplicates" };

        private readonly SearchQuery _query;
        private readonly Category? _category;
        private readonly bool _grenades;
        private readonly string _currency;
        private readonly TagRule[] _parts;

        private TagRule(TagRuleKind kind, string map, SearchQuery query, Category? category = null, bool grenades = false,
            string currency = null, TagRule[] parts = null)
        {
            _currency = currency;
            _parts = parts;
            Kind = kind;
            Map = map;
            _query = query;
            _category = category;
            _grenades = grenades;
        }

        public TagRuleKind Kind { get; private set; }

        /// <summary>Canonical map name for a Map rule; null otherwise.</summary>
        public string Map { get; private set; }

        public bool IsActive { get { return Kind != TagRuleKind.None; } }

        /// <summary>The plain <c>Keys</c> category tag: the fallback home for duplicate keys.</summary>
        public bool IsKeysCategory
        {
            get
            {
                if (Kind == TagRuleKind.Multi)
                    return _parts.Any(p => p.IsKeysCategory);
                return Kind == TagRuleKind.Category && !_grenades && _category == Category.Keys;
            }
        }

        /// <summary>
        /// Lower wins when several tagged containers match: map and currency tags beat category and
        /// query tags (a <c>RUB</c> case takes roubles from a <c>Money</c> case).
        /// </summary>
        public int Rank
        {
            get
            {
                switch (Kind)
                {
                    case TagRuleKind.Map:
                    case TagRuleKind.Currency: return 0;
                    case TagRuleKind.Query:
                    case TagRuleKind.Category: return 1;
                    case TagRuleKind.Multi: return _parts.Min(p => p.Rank);
                    default: return int.MaxValue;
                }
            }
        }

        /// <summary>
        /// The rank this rule has for the item: <see cref="Rank"/>, or for a multi-tag the best rank among
        /// the parts that match it (in <c>Customs, Meds</c> Customs keys rank as a map tag, meds as a
        /// category). <see cref="int.MaxValue"/> when nothing matches.
        /// </summary>
        public int RankFor(TagItem item)
        {
            if (Kind != TagRuleKind.Multi)
                return Matches(item) ? Rank : int.MaxValue;
            int best = int.MaxValue;
            foreach (var p in _parts)
            {
                if (p.Rank < best && p.Matches(item))
                    best = p.Rank;
            }
            return best;
        }

        public static TagRule None { get { return _none; } }

        public static TagRule Parse(string tag)
        {
            if (string.IsNullOrWhiteSpace(tag) || tag.IndexOf(',') < 0)
                return ParseOne(tag);
            // Several rules: unknown parts are ignored, and Sell only works on its own (it receives
            // duplicate keys and nothing else, which can't combine with collecting).
            var parsed = tag.Split(',').Select(ParseOne).ToList();
            var parts = parsed.Where(p => p.IsActive && p.Kind != TagRuleKind.Sell).ToArray();
            if (parts.Length == 0)
                return parsed.Count(p => p.Kind == TagRuleKind.Sell) == 1 ? _sell : _none;
            if (parts.Length == 1)
                return parts[0];
            return new TagRule(TagRuleKind.Multi, null, null, parts: parts);
        }

        private static TagRule ParseOne(string tag)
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
            var collapsed = MapNames.Collapse(text);
            if (collapsed != null && _sellForms.Contains(collapsed))
                return _sell; // receives duplicate keys only (see TagRoutingPlanner.Duplicates)
            var map = MapNames.Canonical(text);
            if (map != null)
                return new TagRule(TagRuleKind.Map, map, null);
            var currency = CurrencyTags.TemplateOf(text);
            if (currency != null)
                return new TagRule(TagRuleKind.Currency, null, null, currency: currency);
            Category? category;
            bool grenades;
            if (CategoryTags.TryParse(text, out category, out grenades))
                return new TagRule(TagRuleKind.Category, null, null, category, grenades);
            return _none;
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
                case TagRuleKind.Multi:
                    return _parts.Any(p => p.Matches(item));
                case TagRuleKind.Currency:
                    return string.Equals(item.TemplateId, _currency, StringComparison.OrdinalIgnoreCase);
                case TagRuleKind.Query:
                    return _query != null && _query.Matches(item.Name, item.ShortName, item.Category);
                case TagRuleKind.Category:
                    if (_grenades)
                        return item.IsGrenade;
                    // Grenades classify as Weapons; they belong to a Grenades tag, not Weapons/Guns.
                    if (_category == Category.Weapons && item.IsGrenade)
                        return false;
                    return item.Category == _category;
                default:
                    return false;
            }
        }
    }
}
