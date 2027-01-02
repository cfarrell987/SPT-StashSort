using System.Linq;
using StashSort.Core;
using Xunit;

namespace StashSort.Tests
{
    public class MultiTagTests
    {
        private const string Rub = "5449016a4bdc2d6f028b456f";
        private const string Usd = "5696686a4bdc2da3298b456a";
        private const string Eur = "569668774bdc2da2298b4568";
        private const string Dorm314 = "5780cf7f2459777de4559322"; // Customs

        private static TagItem Money(string tpl) => new TagItem { Id = "m" + tpl, TemplateId = tpl, Name = "money", ShortName = "money", Category = Category.Money };
        private static TagItem Meds() => new TagItem { Id = "salewa", TemplateId = "t-salewa", Name = "Salewa", ShortName = "Salewa", Category = Category.Meds };
        private static TagItem Stim() => new TagItem { Id = "propital", TemplateId = "t-prop", Name = "Propital", ShortName = "Propital", Category = Category.Stims };
        private static TagItem CustomsKey() => new TagItem { Id = "dorm", TemplateId = Dorm314, Name = "Dorm room 314", ShortName = "314", Category = Category.Keys };
        private static TagItem Ledx() => new TagItem { Id = "ledx", TemplateId = "t-ledx", Name = "LEDX Skin Transilluminator", ShortName = "LEDX", Category = Category.Special };

        private static TagTarget T(string id, string tag, int order) => new TagTarget { Id = id, Rule = TagRule.Parse(tag), OrderInGrid = order };
        private static string[] Ids(System.Collections.Generic.List<TagTarget> r) => r.Select(t => t.Id).ToArray();

        [Fact]
        public void CommaSeparated_MatchesAnyPart()
        {
            var r = TagRule.Parse("RUB, USD");
            Assert.Equal(TagRuleKind.Multi, r.Kind);
            Assert.True(r.IsActive);
            Assert.True(r.Matches(Money(Rub)));
            Assert.True(r.Matches(Money(Usd)));
            Assert.False(r.Matches(Money(Eur)));
        }

        [Fact]
        public void MixedKinds_AndQueries()
        {
            var r = TagRule.Parse("Meds,Stims , ?ledx");
            Assert.True(r.Matches(Meds()));
            Assert.True(r.Matches(Stim()));
            Assert.True(r.Matches(Ledx()));
            Assert.False(r.Matches(Money(Rub)));
        }

        [Fact]
        public void UnknownParts_AreIgnored_OneValidPartIsThatRule()
        {
            Assert.Equal(TagRuleKind.Category, TagRule.Parse("Meds, junk").Kind);
            Assert.Equal(TagRuleKind.Currency, TagRule.Parse("stuff, BTC").Kind);
            Assert.Equal(TagRuleKind.None, TagRule.Parse("junk, more junk").Kind);
            Assert.Equal(TagRuleKind.None, TagRule.Parse(" , ,").Kind);
            Assert.Equal(TagRuleKind.Category, TagRule.Parse("Meds,").Kind);
        }

        [Fact]
        public void Sell_WorksOnlyOnItsOwn()
        {
            Assert.Equal(TagRuleKind.Sell, TagRule.Parse("Sell,").Kind);
            var r = TagRule.Parse("Sell, Keys");
            Assert.Equal(TagRuleKind.Category, r.Kind); // the Sell part is dropped
            Assert.True(r.IsKeysCategory);
        }

        [Fact]
        public void IsKeysCategory_WhenAnyPartIsKeys()
        {
            Assert.True(TagRule.Parse("Keys, Meds").IsKeysCategory);
            Assert.False(TagRule.Parse("Customs, Meds").IsKeysCategory);
        }

        [Fact]
        public void RankFor_UsesBestMatchingPart()
        {
            var r = TagRule.Parse("Customs, Meds");
            Assert.Equal(0, r.RankFor(CustomsKey()));
            Assert.Equal(1, r.RankFor(Meds()));
            Assert.Equal(int.MaxValue, r.RankFor(Money(Rub)));
            Assert.Equal(0, r.Rank); // best of its parts, for item-independent ordering
        }

        [Fact]
        public void MixedTag_RanksPerItem_ThenGridOrder()
        {
            // Meds rank as a category in "Customs, Meds", so a plain Meds case nearer the top-left wins.
            var targets = new[] { T("CM", "Customs, Meds", 5), T("M", "Meds", 0) };
            Assert.Equal(new[] { "M", "CM" }, Ids(TagRoutingPlanner.CandidatesFor(new TagSource { Item = Meds() }, targets)));
            // Customs keys rank as a map tag there, so it beats a Keys case nearer the top-left.
            var keyTargets = new[] { T("K", "Keys", 0), T("CM", "Customs, Meds", 5) };
            Assert.Equal(new[] { "CM", "K" }, Ids(TagRoutingPlanner.CandidatesFor(new TagSource { Item = CustomsKey() }, keyTargets)));
        }

        [Fact]
        public void ItemInMixedTag_StaysUnlessABetterRankForItWins()
        {
            var targets = new[] { T("CM", "Customs, Meds", 0), T("M", "Meds", 1), T("C", "Customs", 2) };
            var meds = new TagSource { Item = Meds(), ContainerId = "CM", ContainerRule = TagRule.Parse("Customs, Meds") };
            Assert.Empty(TagRoutingPlanner.CandidatesFor(meds, targets)); // equal rank: never shuffle
            var key = new TagSource { Item = CustomsKey(), ContainerId = "CM", ContainerRule = TagRule.Parse("Customs, Meds") };
            Assert.Empty(TagRoutingPlanner.CandidatesFor(key, targets));

            var inKeys = new TagSource { Item = CustomsKey(), ContainerId = "K", ContainerRule = TagRule.Parse("Keys, Meds") };
            Assert.Equal(new[] { "CM", "C" }, Ids(TagRoutingPlanner.CandidatesFor(inKeys, targets)));
        }

        [Fact]
        public void ItemMatchingNoPart_IsEvicted()
        {
            var usd = new TagSource { Item = Money(Usd), ContainerId = "R", ContainerRule = TagRule.Parse("RUB, EUR") };
            Assert.True(TagRoutingPlanner.ShouldEvict(usd, null));
            var rub = new TagSource { Item = Money(Rub), ContainerId = "R", ContainerRule = TagRule.Parse("RUB, EUR") };
            Assert.False(TagRoutingPlanner.ShouldEvict(rub, null));
        }
    }
}
