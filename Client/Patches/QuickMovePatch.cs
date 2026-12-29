using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using EFT.Communications;
using EFT.InventoryLogic;
using EFT.UI;
using HarmonyLib;
using SPTushonka.Reflection.Patching;
using StashSort.Core;
using StashSort.Game;
using SPTushonka.Reflection.Il2Cpp;
using Il2CppGeneric = Il2CppSystem.Collections.Generic;

namespace StashSort.Patches
{
    /// <summary>
    /// Ctrl-click sends items into open container windows, but only when no empty equipment slot
    /// would take the item first (guns and gear still equip).
    /// </summary>
    internal class QuickMovePatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(ItemManipulator), nameof(ItemManipulator.QuickFindAppropriatePlace));
        }

        [PatchPrefix]
        public static void Prefix(Item item, ItemController controller, ref Il2CppGeneric.IEnumerable<CompoundItem> targets,
            ItemManipulator.EMoveItemOrder order)
        {
            try
            {
                // Exactly the Ctrl-click UI order (not UnloadAmmo / forcePutInStash variants).
                var moveToAnotherSide = order == ItemManipulator.EMoveItemOrder.MoveToAnotherSide;
                // Cheap early outs: this runs on hover too.
                if (!moveToAnotherSide || !Settings.QuickMoveEnabled.Value || item == null || item.Parent == null || targets == null)
                    return;

                var context = ItemUiContext.Instance;
                if (context == null)
                    return;
                // Vanilla narrows targets to the priority window only when the item is outside it.
                var priority = context._currentPriorityCompoundItem;
                if (priority != null && !item.IsChildOf(priority))
                    return;

                var windows = FindOpenContainers(context, item);
                if (windows.Count == 0)
                    return;

                // Copy once: every element of a game collection is an IL2CPP call.
                var targetList = targets.ToManagedList();
                var equipAccepts = EmptyEquipSlotAccepts(item, controller, targetList);
                if (!QuickMoveRule.ShouldPrependOpenContainers(Settings.QuickMoveEnabled.Value, moveToAnotherSide, equipAccepts))
                    return;

                targets = windows.Concat(targetList).Distinct().ToIl2CppList().Cast<Il2CppGeneric.IEnumerable<CompoundItem>>();
            }
            catch (Exception e)
            {
                Plugin.LogSource.LogError($"Quick move patch failed, using vanilla targets: {e}");
            }
        }

        private static bool EmptyEquipSlotAccepts(Item item, ItemController controller, IEnumerable<CompoundItem> targets)
        {
            if (!targets.OfType<InventoryEquipment>().Any())
                return false;
            var ic = controller as InventoryController;
            if (ic == null)
                return false;
            var slot = ic.FindSlotToPickUp(item);
            if (slot == null)
                return false;
            return ItemManipulator.Move(item, slot, ic, true).Succeeded;
        }

        private static List<CompoundItem> FindOpenContainers(ItemUiContext context, Item item)
        {
            var result = new List<CompoundItem>();
            var windows = context._windows;
            if (windows == null)
                return result;

            var currentContainer = item.Parent.Container;
            for (var i = windows.Count - 1; i >= 0; i--)
            {
                var gridWindow = windows[i].Window as GridWindow;
                if (gridWindow == null)
                    continue;
                var windowItem = gridWindow._item;
                if (windowItem == null)
                    continue;
                // Item is already in this window; or the window is the item (or inside it).
                if (windowItem.Containers.Contains(currentContainer))
                    continue;
                if (windowItem == item || windowItem.IsChildOf(item))
                    continue;

                result.Add(windowItem);
                if (!Settings.QuickMoveAllOpenContainers.Value)
                    break;
            }
            return result;
        }
    }

    /// <summary>Shows a one-time notice when QuickMoveToContainer is installed and we stand down.</summary>
    internal class QuickMoveNoticePatch : ModulePatch
    {
        private const string Notice =
            "StashSort: QuickMoveToContainer detected — StashSort's quick move is off. Remove QuickMoveToContainer to fix Ctrl-click equipping.";
        private static bool _shown;

        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(SimpleStashPanel), nameof(SimpleStashPanel.Show));
        }

        [PatchPostfix]
        public static void Postfix()
        {
            if (_shown)
                return;
            _shown = true;
            try
            {
                NotificationManager.DisplayWarningNotification(Notice);
            }
            catch (Exception e)
            {
                Plugin.LogSource.LogWarning($"Could not show QuickMoveToContainer notice: {e.Message}");
            }
        }
    }
}
