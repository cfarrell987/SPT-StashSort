using System;
using System.Collections.Generic;
using EFT;
using EFT.InventoryLogic;
using EFT.UI.DragAndDrop;
using StashSort.Core;
using StashSort.Game;
using UnityEngine;
using InvGrid = EFT.InventoryLogic.Grid;

namespace StashSort.Ui
{
    /// <summary>
    /// Dims non-matching item views in the stash panel's grids and highlights containers that hold a
    /// match. Every touched view's original alpha/border colour is cached and restored by <see cref="Clear"/>.
    /// </summary>
    internal static class GridFilter
    {
        private const float DimAlpha = 0.25f;
        private static readonly Color HighlightColor = new Color32(0xE5, 0xC0, 0x4A, 0xFF);
        private static readonly Predicate<IContainer> OnlyGrids = c => c is InvGrid;

        private sealed class Original
        {
            public Item Item;
            public float Alpha;
            public bool BorderChanged;
            public Color Border;
        }

        private struct ItemText
        {
            public string Name;
            public string ShortName;
            public Category Category;
        }

        private static readonly Dictionary<ItemView, Original> _touched = new Dictionary<ItemView, Original>();
        // Template id -> localized names + category; templates don't change during a session.
        private static readonly Dictionary<string, ItemText> _textCache = new Dictionary<string, ItemText>();
        private static readonly List<GridView> _gridViews = new List<GridView>();
        private static readonly List<ItemView> _stale = new List<ItemView>();
        private static Transform _root;
        private static bool _errorLogged;

        /// <summary>The panel whose grids <see cref="Apply"/> works on. Switching roots clears the old one.</summary>
        public static void SetRoot(Transform root)
        {
            if (_root == root)
                return;
            Clear();
            _root = root;
        }

        public static void Apply(SearchQuery q)
        {
            if (q == null || q.IsEmpty)
            {
                Clear();
                return;
            }
            try
            {
                if (_root == null)
                    return;
                _root.GetComponentsInChildren(true, _gridViews);
                foreach (var gridView in _gridViews)
                {
                    if (gridView == null)
                        continue;
                    foreach (var view in gridView.GridItemViews)
                        ApplyTo(view, q);
                }
                _gridViews.Clear();
                PruneDestroyed();
            }
            catch (Exception e)
            {
                _gridViews.Clear();
                if (!_errorLogged)
                {
                    _errorLogged = true;
                    Plugin.Log.LogError($"Grid filter failed to apply (further errors suppressed): {e}");
                }
            }
        }

        public static void Clear()
        {
            foreach (var kv in _touched)
            {
                try
                {
                    var view = kv.Key;
                    var orig = kv.Value;
                    // Destroyed, or pooled and reused for another item: the game re-initialised it.
                    if (view == null || view.Item != orig.Item)
                        continue;
                    if (view.CanvasGroup != null)
                        view.CanvasGroup.alpha = orig.Alpha;
                    if (orig.BorderChanged && view._border != null)
                        view._border.color = orig.Border;
                }
                catch (Exception e)
                {
                    Plugin.Log.LogWarning($"Grid filter could not restore an item view: {e.Message}");
                }
            }
            _touched.Clear();
            _errorLogged = false;
        }

        private static void ApplyTo(ItemView view, SearchQuery q)
        {
            if (view == null || view.CanvasGroup == null)
                return;
            var item = view.Item;
            if (item == null || view.BeingDragged)
                return;

            bool self = Matches(item, q);
            bool viaContents = !self && HasMatchingContents(item, q);

            Original orig;
            if (!_touched.TryGetValue(view, out orig) || orig.Item != item)
            {
                orig = new Original { Item = item, Alpha = view.CanvasGroup.alpha };
                _touched[view] = orig;
            }

            float alpha = self || viaContents ? 1f : DimAlpha;
            if (!Mathf.Approximately(view.CanvasGroup.alpha, alpha))
                view.CanvasGroup.alpha = alpha;

            var border = view._border;
            if (border == null)
                return;
            if (viaContents)
            {
                if (!orig.BorderChanged)
                {
                    orig.Border = border.color;
                    orig.BorderChanged = true;
                }
                border.color = HighlightColor;
            }
            else if (orig.BorderChanged)
            {
                border.color = orig.Border;
                orig.BorderChanged = false;
            }
        }

        private static bool HasMatchingContents(Item item, SearchQuery q)
        {
            var compound = item as CompoundItem;
            if (compound == null || compound.Grids == null || compound.Grids.Length == 0)
                return false;
            foreach (var child in item.GetAllItems(null, OnlyGrids))
            {
                if (child != item && Matches(child, q))
                    return true;
            }
            return false;
        }

        private static bool Matches(Item item, SearchQuery q)
        {
            var key = item.TemplateId.ToString();
            ItemText text;
            if (!_textCache.TryGetValue(key, out text))
            {
                text = new ItemText
                {
                    Name = item.Name.Localized(),
                    ShortName = item.ShortName.Localized(),
                    Category = ItemClassifier.Classify(item),
                };
                _textCache[key] = text;
            }
            return q.Matches(text.Name, text.ShortName, text.Category);
        }

        private static void PruneDestroyed()
        {
            foreach (var view in _touched.Keys)
                if (view == null)
                    _stale.Add(view);
            foreach (var view in _stale)
                _touched.Remove(view);
            _stale.Clear();
        }
    }
}
