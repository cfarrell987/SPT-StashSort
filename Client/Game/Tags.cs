using System;
using EFT.InventoryLogic;
using StashSort.Core;

namespace StashSort.Game
{
    /// <summary>Reads the player's container tags (the same public component UI Fixes reads).</summary>
    internal static class Tags
    {
        private static bool _warned;

        /// <summary>Call at the start of each sort so a broken read warns once per sort.</summary>
        public static void ResetWarning()
        {
            _warned = false;
        }

        /// <summary>The item's tag name, or null when it has none or it can't be read.</summary>
        public static string NameOf(Item item)
        {
            if (item == null)
                return null;
            try
            {
                var tag = item.GetItemComponent<TagComponent>();
                return tag != null && !string.IsNullOrEmpty(tag.Name) ? tag.Name : null;
            }
            catch (Exception e)
            {
                if (!_warned)
                {
                    _warned = true;
                    Plugin.LogSource.LogWarning($"Could not read container tags; tag routing skipped for them: {e.Message}");
                }
                return null;
            }
        }

        public static TagRule RuleOf(Item item)
        {
            return TagRule.Parse(NameOf(item));
        }
    }
}
