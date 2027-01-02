using System.Linq;
using NUnit.Framework;
using UnityTTD.Core;

namespace UnityTTD.Tests
{
    public class ClimateTests
    {
        private static int Count(Simulation simulation, Zone zone)
        {
            int count = 0;
            for (int y = 0; y < simulation.Map.Height; y++)
            {
                for (int x = 0; x < simulation.Map.Width; x++) count += simulation.ZoneAt(new TileCoord(x, y)) == zone ? 1 : 0;
            }
            return count;
        }

        [Test]
        public void TheArcticHasSnowOnHighGroundAndTheTropicsHaveDeserts()
        {
            var arctic = new Simulation(new GameSettings { climate = "arctic", hillHeight = 4 });
            Assert.That(Count(arctic, Zone.Snow), Is.GreaterThan(20));
            var tropic = new Simulation(new GameSettings { climate = "tropic", mapSize = 96 });
            Assert.That(Count(tropic, Zone.Desert), Is.GreaterThan(100));
            var temperate = new Simulation(new GameSettings { hillHeight = 8 });
            Assert.AreEqual(temperate.Map.Area, Count(temperate, Zone.Normal));
        }

        [Test]
        public void OnlyATownInSnowOrDesertNamesWhatItNeedsToGrow()
        {
            var temperate = new Simulation(new GameSettings());
            Assert.That(temperate.GrowthNeeds(temperate.Towns[0]), Is.Empty);
            var tropic = new Simulation(new GameSettings { climate = "tropic", mapSize = 256 });
            foreach (var town in tropic.Towns)
            {
                var needs = tropic.GrowthNeeds(town);
                bool any = tropic.ZoneAt(town.Centre) == Zone.Desert && tropic.Cargo.Content.cargo.Any(c => c.neededIn != null && c.neededIn.Contains("desert"));
                Assert.AreEqual(any, needs.Count > 0, town.Name);
                Assert.IsFalse(needs.Any(n => n.Delivered), "Nothing has been sent yet.");
            }
        }
    }
}
