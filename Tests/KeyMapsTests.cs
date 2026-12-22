using System.Linq;
using StashSort.Core;
using Xunit;

namespace StashSort.Tests
{
    public class KeyMapsTests
    {
        [Fact]
        public void DefaultDoorKeyArtifacts_PinnedToRealMap()
        {
            // tarkov.dev lists these on unkeyed doors of many maps; overrides pin the real one.
            Assert.Equal(new[] { "Factory" }, KeyMaps.MapsOf("5448ba0b4bdc2d02308b456c"));
            Assert.Equal(new[] { "Lighthouse" }, KeyMaps.MapsOf("61aa5ba8018e9821b7368da9"));
        }

        [Fact]
        public void DayAndNightVariantsMerge()
        {
            Assert.Equal(new[] { "Factory" }, KeyMaps.MapsOf("66acd6702b17692df20144c0"));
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
