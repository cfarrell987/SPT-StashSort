using System.Linq;
using StashSort.Core;
using Xunit;

namespace StashSort.Tests
{
    public class ItemOrderingTests
    {
        private static SortItem Item(string id, Category c = Category.Other, int w = 1, int h = 1,
            string name = "n", string tpl = "t", bool container = false)
            => new SortItem { Id = id, TemplateId = tpl, Name = name, Category = c, Width = w, Height = h, IsContainer = container };

        private static string[] Ids(System.Collections.Generic.IEnumerable<SortItem> items)
            => items.Select(i => i.Id).ToArray();

        [Fact]
        public void Order_ContainersOnTop_BeatsCategory()
        {
            var box = Item("box", Category.Barter, container: true);
            var key = Item("key", Category.Keys);
            var on = ItemOrdering.Order(new[] { key, box }, new SortOptions { ContainersOnTop = true });
            Assert.Equal(new[] { "box", "key" }, Ids(on));
            var off = ItemOrdering.Order(new[] { box, key }, new SortOptions { ContainersOnTop = false });
            Assert.Equal(new[] { "key", "box" }, Ids(off));
        }

        [Fact]
        public void Order_FollowsCategoryOrder()
        {
            var o = new SortOptions { Order = CategoryOrder.Parse("Ammo,Meds", out _) };
            var r = ItemOrdering.Order(new[] { Item("m", Category.Meds), Item("k", Category.Keys), Item("a", Category.Ammo) }, o);
            Assert.Equal(new[] { "a", "m", "k" }, Ids(r));
        }

        [Fact]
        public void Order_LargerFirstWithinCategory()
        {
            var r = ItemOrdering.Order(new[] { Item("s", w: 1, h: 1), Item("l", w: 2, h: 3), Item("m", w: 2, h: 2) }, new SortOptions());
            Assert.Equal(new[] { "l", "m", "s" }, Ids(r));
        }

        [Fact]
        public void Order_NameThenIdTieBreak()
        {
            var r = ItemOrdering.Order(new[]
            {
                Item("2", name: "b"), Item("3", name: "a", tpl: "z"), Item("1", name: "a", tpl: "y"),
                Item("5", name: "a", tpl: "y"), Item("4", name: "a", tpl: "y"),
            }, new SortOptions());
            Assert.Equal(new[] { "1", "4", "5", "3", "2" }, Ids(r));
        }

        [Fact]
        public void Order_FirFirst_WhenEnabled()
        {
            var a = Item("a", name: "a"); var b = Item("b", name: "b"); b.Fir = true;
            Assert.Equal(new[] { "b", "a" }, Ids(ItemOrdering.Order(new[] { a, b }, new SortOptions { FirFirst = true })));
            Assert.Equal(new[] { "a", "b" }, Ids(ItemOrdering.Order(new[] { a, b }, new SortOptions())));
        }

        [Fact]
        public void Order_QuestFirst_WhenEnabled()
        {
            var a = Item("a", name: "a"); var b = Item("b", name: "b"); b.QuestNeeded = true;
            Assert.Equal(new[] { "b", "a" }, Ids(ItemOrdering.Order(new[] { a, b }, new SortOptions { QuestFirst = true })));
            Assert.Equal(new[] { "a", "b" }, Ids(ItemOrdering.Order(new[] { a, b }, new SortOptions())));
        }

        [Fact]
        public void Order_ExcludesFixed()
        {
            var f = Item("f"); f.Fixed = true;
            var r = ItemOrdering.Order(new[] { f, Item("x") }, new SortOptions());
            Assert.Equal(new[] { "x" }, Ids(r));
        }

        [Fact]
        public void SortOptions_Defaults()
        {
            var o = new SortOptions();
            Assert.True(o.ContainersOnTop);
            Assert.Same(CategoryOrder.Default, o.Order);
            Assert.Equal(FillPattern.TopDownLeftRight, o.Pattern);
            Assert.False(o.FirFirst);
            Assert.False(o.QuestFirst);
        }
    }
}
