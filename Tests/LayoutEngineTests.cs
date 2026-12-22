using System.Linq;
using StashSort.Core;
using Xunit;

namespace StashSort.Tests
{
    public class LayoutEngineTests
    {
        private static SortItem Item(string id, int w = 1, int h = 1, Category c = Category.Other, bool container = false)
            => new SortItem { Id = id, TemplateId = "t", Name = id, Category = c, Width = w, Height = h, IsContainer = container };

        private static SortItem Fixed(string id, int w, int h, int x, int y, int grid = 0, bool rotated = false)
        {
            var i = Item(id, w, h);
            i.Fixed = true; i.GridIndex = grid; i.X = x; i.Y = y; i.Rotated = rotated;
            return i;
        }

        private static GridSpace[] Grids(params (int w, int h)[] g) => g.Select(x => new GridSpace(x.w, x.h)).ToArray();

        private static string[] Pos(System.Collections.Generic.IEnumerable<Placement> ps)
            => ps.Select(p => p.Item.Id + "@" + p.GridIndex + ":" + p.X + "," + p.Y + (p.Rotated ? "r" : "")).ToArray();

        [Fact]
        public void Layout_TopDown_PacksRowByRow()
        {
            var items = new[] { Item("a"), Item("b"), Item("c"), Item("d") };
            var r = LayoutEngine.Layout(Grids((4, 2)), items, new SortOptions());
            Assert.Equal(new[] { "a@0:0,0", "b@0:1,0", "c@0:2,0", "d@0:3,0" }, Pos(r));
        }

        [Fact]
        public void Layout_BottomUp_StartsAtBottomRow()
        {
            var o = new SortOptions { Pattern = FillPattern.BottomUpLeftRight };
            var one = LayoutEngine.Layout(Grids((3, 3)), new[] { Item("a") }, o);
            Assert.Equal(new[] { "a@0:0,2" }, Pos(one));
            var tall = LayoutEngine.Layout(Grids((3, 3)), new[] { Item("t", 1, 2) }, o);
            Assert.Equal(new[] { "t@0:0,1" }, Pos(tall));
        }

        [Fact]
        public void Layout_ColumnMajor_FillsColumnsFirst()
        {
            var o = new SortOptions { Pattern = FillPattern.ColumnMajor };
            var r = LayoutEngine.Layout(Grids((2, 2)), new[] { Item("a"), Item("b"), Item("c") }, o);
            Assert.Equal(new[] { "a@0:0,0", "b@0:0,1", "c@0:1,0" }, Pos(r));
        }

        [Fact]
        public void Layout_RespectsFixedObstacles()
        {
            var r = LayoutEngine.Layout(Grids((4, 2)), new[] { Fixed("f", 2, 2, 0, 0), Item("a") }, new SortOptions());
            Assert.Equal(new[] { "a@0:2,0" }, Pos(r));
        }

        [Fact]
        public void Layout_RespectsRotatedFixedObstacle()
        {
            // 1x2 fixed item rotated occupies 2x1.
            var r = LayoutEngine.Layout(Grids((3, 2)), new[] { Fixed("f", 1, 2, 0, 0, rotated: true), Item("a") }, new SortOptions());
            Assert.Equal(new[] { "a@0:2,0" }, Pos(r));
        }

        [Fact]
        public void Layout_RotatesWhenOnlyRotatedFits()
        {
            var r = LayoutEngine.Layout(Grids((1, 3)), new[] { Item("a", 3, 1) }, new SortOptions());
            Assert.Equal(new[] { "a@0:0,0r" }, Pos(r));
        }

        [Fact]
        public void Layout_ReturnsNull_WhenItemsCannotFit()
        {
            var items = Enumerable.Range(0, 5).Select(i => Item("i" + i)).ToArray();
            Assert.Null(LayoutEngine.Layout(Grids((2, 2)), items, new SortOptions()));
        }

        [Fact]
        public void Layout_MultiGrid_FillsInIndexOrder()
        {
            var r = LayoutEngine.Layout(Grids((1, 1), (2, 1)), new[] { Item("a"), Item("b"), Item("c") }, new SortOptions());
            Assert.Equal(new[] { "a@0:0,0", "b@1:0,0", "c@1:1,0" }, Pos(r));
        }

        [Fact]
        public void Layout_LargestFirstPacking_FitsWhereCategoryOrderWouldNot()
        {
            var items = new[] { Item("A", c: Category.Keys), Item("B", c: Category.Keys), Item("C", 2, 2, Category.Barter) };
            var order = CategoryOrder.Parse("Keys,Barter", out _);
            var plain = new SortOptions { Order = order, Pattern = FillPattern.TopDownLeftRight };
            Assert.Null(LayoutEngine.Layout(Grids((3, 2)), items, plain));
            var packed = new SortOptions { Order = order, Pattern = FillPattern.LargestFirstPacking };
            Assert.Equal(new[] { "C@0:0,0", "A@0:2,0", "B@0:2,1" }, Pos(LayoutEngine.Layout(Grids((3, 2)), items, packed)));
        }

        [Fact]
        public void Layout_ContainersOnTop_ContainersOccupyFirstCells()
        {
            var items = new[] { Item("k", c: Category.Keys), Item("box", c: Category.Barter, container: true) };
            var r = LayoutEngine.Layout(Grids((2, 1)), items, new SortOptions { ContainersOnTop = true });
            Assert.Equal(new[] { "box@0:0,0", "k@0:1,0" }, Pos(r));
        }
    }
}
