using System.Collections.Generic;
using System.Linq;

namespace StashSort.Core
{
    public sealed class GridSpace
    {
        public int Width { get; }
        public int Height { get; }
        /// <summary>Rows the layout leaves empty (fixed items may still sit there).</summary>
        public ReservedZone Reserved { get; }

        public GridSpace(int width, int height) : this(width, height, ReservedZone.None) { }

        public GridSpace(int width, int height, ReservedZone reserved)
        {
            Width = width;
            Height = height;
            Reserved = reserved;
        }
    }

    public readonly struct Placement
    {
        public SortItem Item { get; }
        public int GridIndex { get; }
        public int X { get; }
        public int Y { get; }
        public bool Rotated { get; }

        public Placement(SortItem item, int gridIndex, int x, int y, bool rotated)
        {
            Item = item;
            GridIndex = gridIndex;
            X = x;
            Y = y;
            Rotated = rotated;
        }
    }

    public static class LayoutEngine
    {
        /// <summary>
        /// Places every non-fixed item into the grids, outside their reserved rows. Fixed items are obstacles at their stored position.
        /// Returns null if any non-fixed item cannot be placed.
        /// </summary>
        public static List<Placement> Layout(IReadOnlyList<GridSpace> grids, IReadOnlyList<SortItem> items, SortOptions o)
        {
            var occupied = new bool[grids.Count][,];
            for (int g = 0; g < grids.Count; g++)
            {
                occupied[g] = new bool[grids[g].Width, grids[g].Height];
                var (from, to) = grids[g].Reserved.RowsIn(grids[g].Height);
                Mark(occupied[g], 0, from, grids[g].Width, to - from);
            }

            foreach (var f in items.Where(i => i.Fixed))
            {
                if (f.GridIndex < 0 || f.GridIndex >= grids.Count) continue;
                int w = Dim(f.Rotated ? f.Height : f.Width), h = Dim(f.Rotated ? f.Width : f.Height);
                Mark(occupied[f.GridIndex], f.X, f.Y, w, h);
            }

            var ordered = ItemOrdering.Order(items, o);
            if (o.Pattern == FillPattern.LargestFirstPacking)
                ordered = ordered.OrderByDescending(i => Dim(i.Width) * Dim(i.Height)).ToList(); // stable

            var result = new List<Placement>(ordered.Count);
            foreach (var item in ordered)
            {
                int w = Dim(item.Width), h = Dim(item.Height);
                Placement p;
                if (!TryPlace(grids, occupied, item, w, h, false, o.Pattern, out p)
                    && (w == h || !TryPlace(grids, occupied, item, h, w, true, o.Pattern, out p)))
                    return null;
                result.Add(p);
            }
            return result;
        }

        private static int Dim(int v) { return v < 1 ? 1 : v; }

        private static bool TryPlace(IReadOnlyList<GridSpace> grids, bool[][,] occupied, SortItem item,
            int w, int h, bool rotated, FillPattern pattern, out Placement placement)
        {
            for (int g = 0; g < grids.Count; g++)
            {
                int gw = grids[g].Width, gh = grids[g].Height;
                if (pattern == FillPattern.ColumnMajor)
                {
                    for (int x = 0; x < gw; x++)
                        for (int y = 0; y < gh; y++)
                            if (Take(occupied[g], g, item, x, y, w, h, rotated, out placement)) return true;
                }
                else if (pattern == FillPattern.BottomUpLeftRight)
                {
                    for (int row = gh - 1; row >= 0; row--)
                        for (int x = 0; x < gw; x++)
                            if (Take(occupied[g], g, item, x, row - h + 1, w, h, rotated, out placement)) return true;
                }
                else
                {
                    for (int y = 0; y < gh; y++)
                        for (int x = 0; x < gw; x++)
                            if (Take(occupied[g], g, item, x, y, w, h, rotated, out placement)) return true;
                }
            }
            placement = default(Placement);
            return false;
        }

        private static bool Take(bool[,] grid, int g, SortItem item, int x, int y, int w, int h, bool rotated, out Placement placement)
        {
            placement = default(Placement);
            if (x < 0 || y < 0 || x + w > grid.GetLength(0) || y + h > grid.GetLength(1)) return false;
            for (int i = x; i < x + w; i++)
                for (int j = y; j < y + h; j++)
                    if (grid[i, j]) return false;
            Mark(grid, x, y, w, h);
            placement = new Placement(item, g, x, y, rotated);
            return true;
        }

        private static void Mark(bool[,] grid, int x, int y, int w, int h)
        {
            for (int i = x; i < x + w; i++)
                for (int j = y; j < y + h; j++)
                    if (i >= 0 && j >= 0 && i < grid.GetLength(0) && j < grid.GetLength(1))
                        grid[i, j] = true;
        }
    }
}
