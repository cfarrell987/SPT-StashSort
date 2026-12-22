using System;
using System.Collections.Generic;

namespace StashSort.Core
{
    /// <summary>
    /// Parsed grid-filter query. Whitespace-separated words must all match (AND) as
    /// case-insensitive substrings of the name or short name; <c>cat:&lt;Name&gt;</c> tokens
    /// restrict by category (unknown category matches nothing).
    /// </summary>
    public sealed class SearchQuery
    {
        private readonly List<string> _words = new List<string>();
        private readonly List<Category> _categories = new List<Category>();
        private bool _unknownCategory;

        private SearchQuery() { }

        public bool IsEmpty
        {
            get { return _words.Count == 0 && _categories.Count == 0 && !_unknownCategory; }
        }

        public static SearchQuery Parse(string text)
        {
            var q = new SearchQuery();
            if (string.IsNullOrWhiteSpace(text))
                return q;

            var tokens = text.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
            foreach (var token in tokens)
            {
                if (token.StartsWith("cat:", StringComparison.OrdinalIgnoreCase))
                {
                    var value = token.Substring(4);
                    Category c;
                    if (value.Length > 0 && !char.IsDigit(value[0])
                        && Enum.TryParse(value, true, out c) && Enum.IsDefined(typeof(Category), c))
                        q._categories.Add(c);
                    else
                        q._unknownCategory = true;
                }
                else
                {
                    q._words.Add(token);
                }
            }
            return q;
        }

        public bool Matches(string name, string shortName, Category category)
        {
            if (_unknownCategory)
                return false;
            foreach (var c in _categories)
                if (c != category)
                    return false;

            name = name ?? string.Empty;
            shortName = shortName ?? string.Empty;
            foreach (var w in _words)
            {
                if (name.IndexOf(w, StringComparison.OrdinalIgnoreCase) < 0
                    && shortName.IndexOf(w, StringComparison.OrdinalIgnoreCase) < 0)
                    return false;
            }
            return true;
        }
    }
}
