using System.Linq;
using StashSort.Core;
using Xunit;

namespace StashSort.Tests
{
    public class CategoryOrderTests
    {
        [Fact]
        public void Parse_DefaultString_RoundTrips()
        {
            var parsed = CategoryOrder.Parse(CategoryOrder.Format(CategoryOrder.Default), out var unknown);
            Assert.Equal(CategoryOrder.Default, parsed);
            Assert.Empty(unknown);
        }

        [Fact]
        public void Parse_ReordersAndAppendsMissing()
        {
            var r = CategoryOrder.Parse("Ammo, meds", out var u);
            Assert.Equal(Category.Ammo, r[0]);
            Assert.Equal(Category.Meds, r[1]);
            Assert.Equal(21, r.Count);
            var rest = CategoryOrder.Default.Where(c => c != Category.Ammo && c != Category.Meds).ToList();
            Assert.Equal(rest, r.Skip(2).ToList());
            Assert.Empty(u);
        }

        [Fact]
        public void Parse_UnknownNamesReported()
        {
            var r = CategoryOrder.Parse("Ammo,Bogus", out var u);
            Assert.Equal(new[] { "Bogus" }, u.ToArray());
            Assert.Equal(Category.Ammo, r[0]);
            Assert.Equal(21, r.Count);
        }

        [Fact]
        public void Parse_DuplicatesKeepFirst()
        {
            var r = CategoryOrder.Parse("Meds,Ammo,MEDS", out _);
            Assert.Equal(Category.Meds, r[0]);
            Assert.Equal(Category.Ammo, r[1]);
            Assert.Equal(21, r.Count);
            Assert.Equal(21, r.Distinct().Count());
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        public void Parse_EmptyOrNull_ReturnsDefault(string csv)
        {
            var r = CategoryOrder.Parse(csv, out var u);
            Assert.Equal(CategoryOrder.Default, r);
            Assert.Empty(u);
        }

        [Fact]
        public void Move_SwapsWithNeighbour()
        {
            var order = new[] { Category.Ammo, Category.Keys, Category.Money };
            Assert.Equal(new[] { Category.Keys, Category.Ammo, Category.Money }, CategoryOrder.Move(order, 1, -1));
            Assert.Equal(new[] { Category.Ammo, Category.Money, Category.Keys }, CategoryOrder.Move(order, 1, +1));
        }

        [Fact]
        public void Move_AtEdgeLeavesOrderUnchanged()
        {
            var order = new[] { Category.Ammo, Category.Keys };
            Assert.Equal(order, CategoryOrder.Move(order, 0, -1));
            Assert.Equal(order, CategoryOrder.Move(order, 1, +1));
            Assert.Equal(order, CategoryOrder.Move(order, 5, -1));
        }
    }
}
