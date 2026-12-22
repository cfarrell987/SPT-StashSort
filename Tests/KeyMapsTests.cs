using System.Linq;
using StashSort.Core;
using Xunit;

namespace StashSort.Tests
{
    public class KeyMapsTests
    {
        [Fact]
        public void MultiMapKey()
        {
            var maps = KeyMaps.MapsOf("5448ba0b4bdc2d02308b456c");
            Assert.Contains("Factory", maps);
            Assert.Contains("Shoreline", maps);
        }

        [Fact]
        public void OverrideApplied()
        {
            Assert.Equal(new[] { "Shoreline" }, KeyMaps.MapsOf("5a0eff2986f7741fd654e684"));
            Assert.Equal(new[] { "Interchange" }, KeyMaps.MapsOf("5ad7247386f7747487619dc3"));
        }

        [Fact]
        public void KnownLockKey()
        {
            Assert.Equal(new[] { "Customs" }, KeyMaps.MapsOf("5780cf7f2459777de4559322"));
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("5751916f24597720a27126df")]
        public void Unknown_Empty(string id)
        {
            var maps = KeyMaps.MapsOf(id);
            Assert.NotNull(maps);
            Assert.Empty(maps);
        }

        [Fact]
        public void OnlyCanonicalNames()
        {
            Assert.NotEmpty(KeyMaps.AllIds);
            foreach (var id in KeyMaps.AllIds)
                foreach (var map in KeyMaps.MapsOf(id))
                    Assert.Contains(map, MapNames.All);
        }
    }
}
