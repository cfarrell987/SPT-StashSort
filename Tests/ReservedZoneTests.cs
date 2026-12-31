using System.Linq;
using StashSort.Core;
using Xunit;

namespace StashSort.Tests
{
    public class ReservedZoneTests
    {
        private static SortItem Item(string id, int w = 1, int h = 1)
            => new SortItem { Id = id, TemplateId = "t", Name = id, Category = Category.Other, Width = w, Height = h };

        private static SortItem At(string id, int w, int h, int x, int y, bool rotated = false, bool fixedItem = false)
        {
            var i = Item(id, w, h);
            i.X = x; i.Y = y; i.Rotated = rotated; i.Fixed = fixedItem;
            return i;
        }

        private static string[] Pos(System.Collections.Generic.IEnumerable<Placement> ps)
            => ps.Select(p => p.Item.Id + "@" + p.GridIndex + ":" + p.X + "," + p.Y + (p.Rotated ? "r" : "")).ToArray();

        [Fact]
        public void None_IsInactive()
        {
            Assert.False(ReservedZone.None.IsActive);
            Assert.Equal((0, 0), ReservedZone.None.RowsIn(10));
        }

        [Fact]
        public void RowsIn_Top_And_Bottom()
        {
            Assert.Equal((0, 3), new ReservedZone(3, ReservedPosition.Top).RowsIn(10));
            Assert.Equal((7, 10), new ReservedZone(3, ReservedPosition.Bottom).RowsIn(10));
        }

        [Fact]
        public void RowsIn_ClampsToGridHeight()
        {
            Assert.Equal((0, 4), new ReservedZone(9, ReservedPosition.Top).RowsIn(4));
            Assert.Equal((0, 4), new ReservedZone(9, ReservedPosition.Bottom).RowsIn(4));
        }

        [Fact]
        public void Covers_ItemOverlappingTheZoneEdge()
        {
            var top = new ReservedZone(2, ReservedPosition.Top);
            Assert.True(top.Covers(10, At("in", 1, 1, 0, 1)));
            Assert.True(top.Covers(10, At("edge", 1, 2, 0, 1)));
            Assert.False(top.Covers(10, At("below", 1, 3, 0, 2)));

            var bottom = new ReservedZone(2, ReservedPosition.Bottom);
            Assert.True(bottom.Covers(10, At("edge", 1, 3, 0, 6)));
            Assert.False(bottom.Covers(10, At("above", 1, 3, 0, 5)));
        }

        [Fact]
        public void Covers_UsesRotatedHeight()
        {
            var top = new ReservedZone(1, ReservedPosition.Top);
            // 3 wide, 1 tall, rotated: occupies 1 column x 3 rows starting at row 1.
            Assert.False(top.Covers(10, At("r", 3, 1, 0, 1, rotated: true)));
            // 1 wide, 3 tall, rotated: occupies 3 columns x 1 row at row 1.
            Assert.False(top.Covers(10, At("r2", 1, 3, 0, 1, rotated: true)));
            Assert.True(top.Covers(10, At("r3", 1, 3, 0, 0, rotated: true)));
        }

        [Fact]
        public void Layout_SkipsReservedTopRows()
        {
            var grids = new[] { new GridSpace(2, 3, new ReservedZone(1, ReservedPosition.Top)) };
            var r = LayoutEngine.Layout(grids, new[] { Item("a"), Item("b"), Item("c") }, new SortOptions());
            Assert.Equal(new[] { "a@0:0,1", "b@0:1,1", "c@0:0,2" }, Pos(r));
        }

        [Fact]
        public void Layout_SkipsReservedBottomRows()
        {
            var grids = new[] { new GridSpace(1, 3, new ReservedZone(2, ReservedPosition.Bottom)) };
            var o = new SortOptions { Pattern = FillPattern.BottomUpLeftRight };
            Assert.Equal(new[] { "a@0:0,0" }, Pos(LayoutEngine.Layout(grids, new[] { Item("a") }, o)));
            Assert.Null(LayoutEngine.Layout(grids, new[] { Item("a"), Item("b") }, o));
        }

        [Fact]
        public void Layout_TallItemCannotReachIntoZone()
        {
            var grids = new[] { new GridSpace(1, 3, new ReservedZone(1, ReservedPosition.Bottom)) };
            Assert.Null(LayoutEngine.Layout(grids, new[] { Item("tall", 1, 3) }, new SortOptions()));
        }

        [Fact]
        public void Layout_HeldItemInZone_StaysAndIsNotPlaced()
        {
            var grids = new[] { new GridSpace(2, 2, new ReservedZone(1, ReservedPosition.Top)) };
            var held = At("held", 1, 1, 1, 0, fixedItem: true);
            var r = LayoutEngine.Layout(grids, new[] { held, Item("a") }, new SortOptions());
            Assert.Equal(new[] { "a@0:0,1" }, Pos(r));
        }
    }
}
