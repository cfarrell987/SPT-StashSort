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
        [InlineData("Sell")]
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
    }
}
