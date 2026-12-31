using System.Linq;
using StashSort.Core;
using Xunit;

namespace StashSort.Tests
{
    public class CurrencyTagTests
    {
        private const string Rub = "5449016a4bdc2d6f028b456f";
        private const string Usd = "5696686a4bdc2da3298b456a";
        private const string Eur = "569668774bdc2da2298b4568";
        private const string Gp = "5d235b4d86f7742e017bc88a";
        private const string Btc = "59faff1d86f7746c51718c9c";

        private static TagItem Money(string templateId, string id = "m")
            => new TagItem { Id = id, TemplateId = templateId, Name = "money", ShortName = "money", Category = Category.Money };

        [Theory]
        [InlineData("RUB", Rub)]
        [InlineData(" roubles ", Rub)]
        [InlineData("Rubles", Rub)]
        [InlineData("₽", Rub)]
        [InlineData("usd", Usd)]
        [InlineData("Dollars", Usd)]
        [InlineData("$", Usd)]
        [InlineData("EUR", Eur)]
        [InlineData("euros", Eur)]
        [InlineData("€", Eur)]
        [InlineData("GP", Gp)]
        [InlineData("GP coins", Gp)]
        [InlineData("BTC", Btc)]
        [InlineData("bitcoin", Btc)]
        [InlineData("Bitcoins", Btc)]
        [InlineData("physical  bitcoin", Btc)]
        public void Parse_CurrencyForms(string tag, string templateId)
        {
            var r = TagRule.Parse(tag);
            Assert.Equal(TagRuleKind.Currency, r.Kind);
            Assert.True(r.IsActive);
            Assert.True(r.Matches(Money(templateId)));
        }

        [Fact]
        public void Currency_MatchesOnlyItsOwnMoney()
        {
            var rub = TagRule.Parse("RUB");
            Assert.False(rub.Matches(Money(Usd)));
            Assert.False(rub.Matches(Money(Eur)));
            Assert.False(rub.Matches(Money(Gp)));
            Assert.False(rub.Matches(new TagItem { Id = "k", TemplateId = "5780cf7f2459777de4559322", Name = "key", ShortName = "key", Category = Category.Keys }));
        }

        [Theory]
        [InlineData("RUB stash")]
        [InlineData("my dollars")]
        public void Currency_WholeTagOnly(string tag)
        {
            Assert.Equal(TagRuleKind.None, TagRule.Parse(tag).Kind);
        }

        [Fact]
        public void MoneyTag_StillCategory()
        {
            Assert.Equal(TagRuleKind.Category, TagRule.Parse("Money").Kind);
            Assert.Equal(TagRuleKind.Category, TagRule.Parse("Cash").Kind);
        }

        [Fact]
        public void Currency_BeatsMoneyCategory_WhateverTheGridOrder()
        {
            var targets = new[]
            {
                new TagTarget { Id = "M", Rule = TagRule.Parse("Money"), OrderInGrid = 0 },
                new TagTarget { Id = "R", Rule = TagRule.Parse("RUB"), OrderInGrid = 1 },
            };
            var loose = new TagSource { Item = Money(Rub) };
            Assert.Equal(new[] { "R", "M" }, TagRoutingPlanner.CandidatesFor(loose, targets).Select(t => t.Id).ToArray());

            // Roubles already in the Money case move to the RUB case; dollars stay.
            var inMoney = new TagSource { Item = Money(Rub), ContainerId = "M", ContainerRule = TagRule.Parse("Money") };
            Assert.Equal(new[] { "R" }, TagRoutingPlanner.CandidatesFor(inMoney, targets).Select(t => t.Id).ToArray());
            var dollars = new TagSource { Item = Money(Usd), ContainerId = "M", ContainerRule = TagRule.Parse("Money") };
            Assert.Empty(TagRoutingPlanner.CandidatesFor(dollars, targets));
        }

        [Fact]
        public void Btc_BeatsBarterTag_AndMatchesOnlyBitcoin()
        {
            var btc = TagRule.Parse("BTC");
            var bitcoin = new TagItem { Id = "b", TemplateId = Btc, Name = "Physical Bitcoin", ShortName = "0.2BTC", Category = Category.Barter };
            var gpu = new TagItem { Id = "g", TemplateId = "57347ca924597744596b4e71", Name = "Graphics card", ShortName = "GPU", Category = Category.Barter };
            Assert.True(btc.Matches(bitcoin));
            Assert.False(btc.Matches(gpu));

            var targets = new[]
            {
                new TagTarget { Id = "J", Rule = TagRule.Parse("Barter"), OrderInGrid = 0 },
                new TagTarget { Id = "B", Rule = TagRule.Parse("BTC"), OrderInGrid = 1 },
            };
            var inBarter = new TagSource { Item = bitcoin, ContainerId = "J", ContainerRule = TagRule.Parse("Barter") };
            Assert.Equal(new[] { "B" }, TagRoutingPlanner.CandidatesFor(inBarter, targets).Select(t => t.Id).ToArray());
        }

        [Fact]
        public void Currency_InOwnCase_Stays()
        {
            var targets = new[]
            {
                new TagTarget { Id = "R1", Rule = TagRule.Parse("RUB"), OrderInGrid = 0 },
                new TagTarget { Id = "R2", Rule = TagRule.Parse("roubles"), OrderInGrid = 1 },
            };
            var inR2 = new TagSource { Item = Money(Rub), ContainerId = "R2", ContainerRule = TagRule.Parse("roubles") };
            Assert.Empty(TagRoutingPlanner.CandidatesFor(inR2, targets));
        }

        [Fact]
        public void WrongCurrency_IsEvicted()
        {
            var inRub = new TagSource { Item = Money(Usd), ContainerId = "R", ContainerRule = TagRule.Parse("RUB") };
            Assert.True(TagRoutingPlanner.ShouldEvict(inRub, new System.Collections.Generic.HashSet<string>()));
        }
    }
}
