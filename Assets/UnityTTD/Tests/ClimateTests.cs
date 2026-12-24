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
            for (int y = 0; y < simulation.Map.Size; y++)
            {
                for (int x = 0; x < simulation.Map.Size; x++) count += simulation.ZoneAt(new TileCoord(x, y)) == zone ? 1 : 0;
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
            Assert.AreEqual(temperate.Map.Size * temperate.Map.Size, Count(temperate, Zone.Normal));
        }
    }
}
