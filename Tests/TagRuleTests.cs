using StashSort.Core;
using Xunit;

namespace StashSort.Tests
{
    public class TagRuleTests
    {
        private static TagItem Item(string name = "x", string shortName = "x", Category c = Category.Other, string templateId = null)
        {
            return new TagItem { Id = "i", TemplateId = templateId, Name = name, ShortName = shortName, Category = c };
        }

        [Theory]
        [InlineData("Customs", "Customs")]
        [InlineData("  customs ", "Customs")]
        [InlineData("STREETS", "Streets of Tarkov")]
        [InlineData("gz", "Ground Zero")]
        [InlineData("Night Factory", "Factory")]
        [InlineData("labs", "The Lab")]
        [InlineData("The Labyrinth", "The Labyrinth")]
        [InlineData("icebreaker", "Icebreaker")]
        public void Map_AcceptsFormsCaseAndSpace(string tag, string expected)
        {
            var r = TagRule.Parse(tag);
            Assert.Equal(TagRuleKind.Map, r.Kind);
            Assert.Equal(expected, r.Map);
            Assert.True(r.IsActive);
        }

        [Theory]
        [InlineData("Customs keys")]
        [InlineData("my woods")]
        public void Map_NotSubstring(string tag)
        {
            Assert.Equal(TagRuleKind.None, TagRule.Parse(tag).Kind);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("  ")]
        [InlineData("Junk")]
        [InlineData("?")]
        [InlineData("?   ")]
        public void Ignored_Tags(string tag)
        {
            var r = TagRule.Parse(tag);
            Assert.Equal(TagRuleKind.None, r.Kind);
            Assert.False(r.IsActive);
            Assert.False(r.Matches(Item("Sell", "Junk", Category.Keys, "5780cf7f2459777de4559322")));
        }

        [Fact]
        public void Query_MatchesOwnNameShortNameCategory()
        {
            var ledx = TagRule.Parse("?ledx");
            Assert.Equal(TagRuleKind.Query, ledx.Kind);
            Assert.True(ledx.Matches(Item("LEDX Skin Transilluminator", "LEDX", Category.Special)));
            Assert.False(ledx.Matches(Item("Salewa", "Salewa", Category.Meds)));

            var keys = TagRule.Parse("? cat:Keys factory");
            Assert.True(keys.Matches(Item("Factory exit key", "Exit", Category.Keys)));
            Assert.False(keys.Matches(Item("Factory exit key", "Exit", Category.Info)));
        }

        [Fact]
        public void Query_UnknownCategoryMatchesNothing()
        {
            var r = TagRule.Parse("?cat:Nope");
            Assert.Equal(TagRuleKind.Query, r.Kind);
            Assert.False(r.Matches(Item("Anything", "Any", Category.Keys)));
        }

        [Fact]
        public void Map_MatchesKeysOfThatMapOnly()
        {
            var exit = Item(templateId: "5448ba0b4bdc2d02308b456c", c: Category.Keys);
            Assert.True(TagRule.Parse("Factory").Matches(exit));
            Assert.False(TagRule.Parse("Shoreline").Matches(exit));
            Assert.False(TagRule.Parse("Customs").Matches(exit));
            Assert.False(TagRule.Parse("Factory").Matches(Item(templateId: null)));
            Assert.False(TagRule.Parse("Factory").Matches(null));
        }

        [Theory]
        [InlineData("meds", Category.Meds)]
        [InlineData(" Medical ", Category.Meds)]
        [InlineData("AMMO  boxes", Category.AmmoBoxes)]
        [InlineData("ammo", Category.Ammo)]
        [InlineData("mags", Category.Magazines)]
        [InlineData("cash", Category.Money)]
        [InlineData("mods", Category.WeaponParts)]
        [InlineData("Weapon parts", Category.WeaponParts)]
        [InlineData("guns", Category.Weapons)]
        [InlineData("intel", Category.Info)]
        [InlineData("Keys", Category.Keys)]
        [InlineData("food", Category.Provisions)]
        [InlineData("injectors", Category.Stims)]
        [InlineData("plates", Category.Plates)]
        public void Category_Forms(string tag, Category expected)
        {
            var r = TagRule.Parse(tag);
            Assert.Equal(TagRuleKind.Category, r.Kind);
            Assert.True(r.IsActive);
            Assert.True(r.Matches(Item(c: expected)));
            Assert.False(r.Matches(Item(c: expected == Category.Barter ? Category.Meds : Category.Barter)));
        }

        [Fact]
        public void Category_EveryEnumNameIsATag()
        {
            foreach (Category c in System.Enum.GetValues(typeof(Category)))
            {
                if (c == Category.Other || c == Category.Containers)
                    continue;
                var r = TagRule.Parse(c.ToString());
                Assert.True(r.Kind == TagRuleKind.Category, c + " is not a category tag");
                Assert.True(r.Matches(Item(c: c)), c + " tag does not match its category");
            }
        }

        [Theory]
        [InlineData("Grenades")]
        [InlineData("throwables")]
        public void Grenades_UseFlag(string tag)
        {
            var r = TagRule.Parse(tag);
            Assert.Equal(TagRuleKind.Category, r.Kind);
            var grenade = Item("F-1 hand grenade", "F-1", Category.Weapons);
            grenade.IsGrenade = true;
            Assert.True(r.Matches(grenade));
            Assert.False(r.Matches(Item("AK-74N", "AK-74N", Category.Weapons)));
        }

        [Theory]
        [InlineData("Weapons")]
        [InlineData("guns")]
        public void WeaponsTag_LeavesGrenadesToGrenadesTag(string tag)
        {
            var grenade = Item("F-1 hand grenade", "F-1", Category.Weapons);
            grenade.IsGrenade = true;
            Assert.False(TagRule.Parse(tag).Matches(grenade));
            Assert.True(TagRule.Parse(tag).Matches(Item("AK-74N", "AK-74N", Category.Weapons)));
        }

        [Theory]
        [InlineData("Containers")]
        [InlineData("other")]
        public void Containers_Other_Ignored(string tag)
        {
            Assert.Equal(TagRuleKind.None, TagRule.Parse(tag).Kind);
        }

        [Fact]
        public void Rank_MapBeatsCategoryAndQuery()
        {
            Assert.True(TagRule.Parse("Customs").Rank < TagRule.Parse("Keys").Rank);
            Assert.True(TagRule.Parse("Customs").Rank < TagRule.Parse("?cat:Keys").Rank);
            Assert.Equal(TagRule.Parse("Keys").Rank, TagRule.Parse("?cat:Keys").Rank);
            Assert.True(TagRule.Parse("Keys").Rank < TagRule.None.Rank);
        }

        [Theory]
        [InlineData("Sell")]
        [InlineData(" dupes ")]
        [InlineData("DUPLICATES")]
        public void Sell_IsActiveButMatchesNothing(string tag)
        {
            var r = TagRule.Parse(tag);
            Assert.Equal(TagRuleKind.Sell, r.Kind);
            Assert.True(r.IsActive);
            Assert.False(r.Matches(Item(c: Category.Keys, templateId: "5780cf7f2459777de4559322")));
        }

        [Fact]
        public void IsKeysCategory_OnlyForKeysTag()
        {
            Assert.True(TagRule.Parse("Keys").IsKeysCategory);
            Assert.False(TagRule.Parse("Meds").IsKeysCategory);
            Assert.False(TagRule.Parse("?cat:Keys").IsKeysCategory);
            Assert.False(TagRule.Parse("Customs").IsKeysCategory);
        }
    }
}
