using System;
using BepInEx.Unity.IL2CPP;
using BepInEx.Configuration;
using StashSort.Core;

namespace StashSort.Game
{
    internal static class Compat
    {
        // Mirrors UI Fixes' Settings.Section.ItemStacking / its setting key.
        private const string UiFixesSection = "J. Item Stacking";
        private const string UiFixesKey = "Combine Stacks Before Sorting";

        public static CompatState Read()
        {
            var state = new CompatState
            {
                UiFixesPresent = IL2CPPChainloader.Instance.Plugins.ContainsKey(Plugin.UiFixesGuid),
                QuickMoveModPresent = IL2CPPChainloader.Instance.Plugins.ContainsKey(Plugin.QuickMoveGuid),
                OurMergeEnabled = Settings.MergeStacks.Value,
                OurQuickMoveEnabled = Settings.QuickMoveEnabled.Value,
                UiFixesStackBeforeSort = true, // safe default: assume UI Fixes merges, so we don't double merge
            };

            if (state.UiFixesPresent)
                state.UiFixesStackBeforeSort = ReadUiFixesStackBeforeSort();

            return state;
        }

        private static bool ReadUiFixesStackBeforeSort()
        {
            try
            {
                var config = ((BasePlugin)IL2CPPChainloader.Instance.Plugins[Plugin.UiFixesGuid].Instance).Config;
                ConfigEntry<bool> entry;
                if (config.TryGetEntry(UiFixesSection, UiFixesKey, out entry))
                    return entry.Value;
                Plugin.LogSource.LogWarning($"UI Fixes setting '{UiFixesSection}/{UiFixesKey}' not found; assuming it is on.");
            }
            catch (Exception e)
            {
                Plugin.LogSource.LogWarning($"Could not read UI Fixes setting; assuming it is on. {e.Message}");
            }
            return true;
        }
    }
}
