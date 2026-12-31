using System;
using System.Reflection;
using Diz.LanguageExtensions;
using EFT.Communications;
using EFT.InventoryLogic;
using HarmonyLib;
using SPTushonka.Reflection.Patching;
using StashSort.Core;
using StashSort.Game;

namespace StashSort.Patches
{
    /// <summary>
    /// Replaces the layout computed by <c>ItemManipulator.Sort</c> with StashSort's, keeping the
    /// same all-or-nothing transaction (one <see cref="ApplySortItemsPositionResult"/>) that the
    /// game sends to the server. Falls back to vanilla whenever our layout can't be applied.
    /// </summary>
    internal class SortLayoutPatch : ModulePatch
    {
        private const string NoFitWarning = "StashSort: layout didn't fit, used default sort";
        private static int _lastWarningFrame = -1;

        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(ItemManipulator), nameof(ItemManipulator.Sort),
                new[] { typeof(CompoundItem), typeof(InventoryController), typeof(bool) });
        }

        [PatchPrefix]
        public static bool Prefix(CompoundItem sortedItem, InventoryController controller, bool simulate,
            ref OperationResult<ApplySortItemsPositionResult> __result)
        {
            if (!Settings.Enabled.Value)
                return true;

            try
            {
                // Vanilla's own validations: let vanilla run and produce its errors.
                foreach (var grid in sortedItem.Grids)
                {
                    foreach (var item in grid.Items)
                    {
                        if (!grid.CanAccept(item))
                            return true;
                    }
                }
                if (!controller.IsAllowedToSort(sortedItem))
                    return true;

                // Read before mutating anything: captures fixed items' current positions.
                var zone = ReservedArea.ZoneFor(sortedItem, controller);
                var held = ReservedArea.Held(sortedItem, controller);
                var (grids, items, byId) = GridAdapter.Read(sortedItem, zone, held);
                var placements = LayoutEngine.Layout(grids, items, Settings.BuildSortOptions());
                if (placements == null)
                {
                    WarnNoFit();
                    return true;
                }

                // BuildResult rolls back everything itself on failure or exception.
                var result = GridAdapter.BuildResult(sortedItem, controller, placements, byId, held, simulate);
                if (result.Failed)
                {
                    Plugin.LogSource.LogWarning("StashSort layout could not be applied, using default sort: " + result.Error);
                    WarnNoFit();
                    return true;
                }

                __result = result;
                return false;
            }
            catch (Exception e)
            {
                Plugin.LogSource.LogError("StashSort layout failed, using default sort: " + e);
                return true;
            }
        }

        // Sort runs more than once per click (simulate, then execute); warn once.
        private static void WarnNoFit()
        {
            int frame = UnityEngine.Time.frameCount;
            if (frame == _lastWarningFrame)
                return;
            _lastWarningFrame = frame;
            NotificationManager.DisplayWarningNotification(NoFitWarning);
        }
    }
}
