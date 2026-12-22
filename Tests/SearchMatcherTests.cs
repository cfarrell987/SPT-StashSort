using StashSort.Core;
using Xunit;

namespace StashSort.Tests
{
    public class SearchMatcherTests
    {
        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        public void Empty_MatchesEverything(string text)
        {
            var q = SearchQuery.Parse(text);
            Assert.True(q.IsEmpty);
            Assert.True(q.Matches("Anything", "Any", Category.Other));
            Assert.True(q.Matches(null, null, Category.Ammo));
        }

        [Fact]
        public void Substring_CaseInsensitive_OnNameOrShortName()
        {
            var q = SearchQuery.Parse("  salew ");
            Assert.False(q.IsEmpty);
            Assert.True(q.Matches("Salewa First Aid Kit", "Salewa", Category.Meds));
            Assert.True(q.Matches("Kit", "SALEWA", Category.Meds));
            Assert.False(q.Matches("Grizzly", "Grizzly", Category.Meds));
            Assert.False(q.Matches(null, null, Category.Meds));
        }

        [Fact]
        public void AllWordsMustMatch()
        {
            var q = SearchQuery.Parse("first kit");
            Assert.True(q.Matches("Salewa First Aid Kit", "Salewa", Category.Meds));
            Assert.True(q.Matches("First thing", "Kit", Category.Meds));
            Assert.False(q.Matches("First Aid", "FAK", Category.Meds));
        }

        [Fact]
        public void CatToken_FiltersByCategory()
        {
            var q = SearchQuery.Parse("cat:meds");
            Assert.True(q.Matches("x", "x", Category.Meds));
            Assert.False(q.Matches("x", "x", Category.Ammo));

            var q2 = SearchQuery.Parse("CAT:Ammo 556");
            Assert.False(q2.Matches("5.56x45 M855", "M855", Category.Ammo));
            Assert.True(q2.Matches("5.56 556 M855", "M855", Category.Ammo));
            Assert.False(q2.Matches("556 thing", "x", Category.Meds));
        }

        [Theory]
        [InlineData("cat:bogus")]
        [InlineData("cat:7")]
        [InlineData("cat:")]
        public void UnknownCat_MatchesNothing(string text)
        {
            var q = SearchQuery.Parse(text);
            Assert.False(q.Matches("x", "x", Category.Meds));
            Assert.False(q.Matches("x", "x", (Category)7));
        }

        [Fact]
        public void TwoDifferentCats_MatchNothing()
        {
            var q = SearchQuery.Parse("cat:meds cat:ammo");
            Assert.False(q.Matches("x", "x", Category.Meds));
            Assert.False(q.Matches("x", "x", Category.Ammo));
        }
    }
}
