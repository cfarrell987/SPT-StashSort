using System;
using System.Collections.Generic;
using EFT.InventoryLogic;
using StashSort.Core;

namespace StashSort.Game
{
    /// <summary>
    /// The stash's reserved rows (Settings → Reserved area) and the items held in them. Applies to
    /// the stash only, never to an opened container.
    /// <para>
    /// Held items are read when Sort is clicked (<see cref="Capture"/>, before the pre-sort steps) so
    /// that an item a pre-sort step puts loose into the zone is still moved out by the layout.
    /// </para>
    /// </summary>
    internal static class ReservedArea
    {
        // Sort's simulate and execute passes follow the click within moments; older captures are stale.
        private const float CaptureLifetimeSeconds = 30f;

        private static string _capturedContainerId;
        private static HashSet<string> _captured;
        private static float _capturedAt;

        public static ReservedZone ZoneFor(CompoundItem container, InventoryController controller)
        {
            int rows = Settings.ReservedRows.Value;
            if (rows <= 0 || container == null || !IsStash(container, controller))
                return ReservedZone.None;
            return new ReservedZone(rows, Settings.ReservedPositionSetting.Value);
        }

        /// <summary>Records which items are held right now. Call when Sort is clicked.</summary>
        public static void Capture(CompoundItem container, InventoryController controller)
        {
            _capturedContainerId = container.Id.ToString();
            _captured = Covered(container, controller);
            _capturedAt = UnityEngine.Time.realtimeSinceStartup;
        }

        /// <summary>
        /// Ids of top-level items Sort and the pre-sort steps leave where they are: those in the zone
        /// now that were also there at the click, if <see cref="Capture"/> ran for this container.
        /// Empty when the zone is off or "Sort items in reserved area" is on.
        /// </summary>
        public static HashSet<string> Held(CompoundItem container, InventoryController controller)
        {
            var now = Covered(container, controller);
            if (now.Count > 0 && _captured != null
                && _capturedContainerId == container.Id.ToString()
                && UnityEngine.Time.realtimeSinceStartup - _capturedAt <= CaptureLifetimeSeconds)
            {
                now.IntersectWith(_captured);
            }
            return now;
        }

        private static HashSet<string> Covered(CompoundItem container, InventoryController controller)
        {
            var result = new HashSet<string>(StringComparer.Ordinal);
            if (Settings.SortReservedItems.Value)
                return result;
            var zone = ZoneFor(container, controller);
            if (!zone.IsActive)
                return result;
            foreach (var grid in container.Grids)
            {
                foreach (var item in grid.Items)
                {
                    var location = grid.GetItemLocation(item);
                    if (location == null)
                        continue;
                    var size = item.CalculateCellSize();
                    var probe = new SortItem
                    {
                        Width = size.X,
                        Height = size.Y,
                        X = location.x,
                        Y = location.y,
                        Rotated = location.r == ItemRotation.Vertical,
                    };
                    if (zone.Covers(grid.GridHeight, probe))
                        result.Add(item.Id.ToString());
                }
            }
            return result;
        }

        private static bool IsStash(CompoundItem container, InventoryController controller)
        {
            var stash = controller?.Inventory?.Stash;
            return stash != null && stash.Id.ToString() == container.Id.ToString();
        }
    }
}
