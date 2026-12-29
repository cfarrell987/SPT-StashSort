using System;
using System.Reflection;
using System.Threading.Tasks;
using EFT;
using EFT.Communications;
using EFT.InventoryLogic;
using EFT.UI;
using EFT.UI.DragAndDrop;
using HarmonyLib;
using SPTushonka.Reflection.Patching;
using StashSort.Game;
using UnityEngine.EventSystems;

namespace StashSort.Patches
{
    /// <summary>
    /// Replaces the Sort button's click handler so the pre-pass (nest bags, route to cases, merge
    /// stacks) runs after the user confirms and before <see cref="GridSortPanel.Sort"/>. Sort itself
    /// is left alone, so UI Fixes' stack-first prefix (or vanilla SortAsync) and our layout patch
    /// still run as usual.
    /// </summary>
    internal class SortButtonPatch : ModulePatch
    {
        private const string SortConfirmationKey = "UI/Inventory/SortAcceptConfirmation";

        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(GridSortPanel), nameof(GridSortPanel.ButtonClickHandler));
        }

        [PatchPrefix]
        public static bool Prefix(GridSortPanel __instance)
        {
            if (!Settings.Enabled.Value)
                return true;

            EventSystem.current.SetSelectedGameObject(null);
            if (__instance._inProgress)
                return false;

            // Private game fields are public properties in the IL2CPP interop.
            var item = __instance._item;
            var controller = __instance._controller;
            ItemUiContext.Instance.ShowMessageWindow(SortConfirmationKey.Localized(),
                new Action(() => { var _ = RunAsync(__instance, item, controller); }),
                new Action(() => { }));
            return false;
        }

        // Never throws: every exception is caught and logged here (the task is not awaited).
        private static async Task RunAsync(GridSortPanel panel, CompoundItem item, InventoryController controller)
        {
            try
            {
                if (panel == null || panel._inProgress)
                    return;

                try
                {
                    panel.ChangeProgress(true);
                    var error = await PrePass.Run(item, controller);
                    if (error != null)
                    {
                        var inventoryError = error as InventoryError;
                        NotificationManager.DisplayWarningNotification(
                            inventoryError != null ? inventoryError.GetLocalizedDescription() : error.ToString());
                    }
                }
                catch (Exception e)
                {
                    Plugin.LogSource.LogError("StashSort pre-pass failed, sorting anyway: " + e);
                }
                finally
                {
                    // Unity null check: the panel may be destroyed (window closed) during the await.
                    if (panel != null)
                        panel.ChangeProgress(false);
                }

                // Destroyed panel: nothing left to sort from.
                if (panel == null)
                    return;
                // The panel may have been re-shown for another container during the await.
                if (panel._item != item)
                {
                    Plugin.LogSource.LogWarning("StashSort: sort panel switched containers during the pre-pass; skipping sort.");
                    return;
                }
                panel.Sort();
            }
            catch (Exception e)
            {
                Plugin.LogSource.LogError("StashSort sort button handler failed: " + e);
            }
        }
    }
}
