using System.Collections.Generic;
using NUnit.Framework;
using UnityTTD.Core;

namespace UnityTTD.Tests
{
    public class WaterTests
    {
        private static int Water(GameMap map)
        {
            int count = 0;
            for (int y = 0; y < map.Height; y++)
            {
                for (int x = 0; x < map.Width; x++) count += map[new TileCoord(x, y)] == TileType.Water ? 1 : 0;
            }
            return count;
        }

        [Test]
        public void AnIslandHasSeaAlongEveryEdgeAndAWayBetweenItsTowns()
        {
            var simulation = new Simulation(new GameSettings { seaCoasts = 3, hillHeight = 4 });
            var map = simulation.Map;
            for (int i = 0; i < map.Width; i++)
            {
                foreach (var tile in new[] { new TileCoord(i, 0), new TileCoord(0, i), new TileCoord(i, map.Width - 1), new TileCoord(map.Width - 1, i) })
                {
                    Assert.IsTrue(map.IsNavigableWater(tile), $"{tile.X},{tile.Y}");
                    Assert.AreEqual(0, map.TileHeight(tile));
                }
            }
            Assert.AreEqual(1, simulation.Buses.Count);
        }

        [Test]
        public void RiversFlowOnFlatWaterAndStraightRapidsInEveryNewGame()
        {
            int rapids = 0, added = 0;
            for (int seed = 1; seed <= 20; seed++)
            {
                var settings = new GameSettings { seed = seed, mapSize = 96, hillHeight = 8, seaCoasts = 1, rivers = 2 };
                var map = new Simulation(settings).Map;
                settings.rivers = 0;
                added += Water(map) - Water(new Simulation(settings).Map);

                for (int y = 0; y < map.Height; y++)
                {
                    for (int x = 0; x < map.Width; x++)
                    {
                        var tile = new TileCoord(x, y);
                        if (map[tile] != TileType.Water || map.IsFlat(tile)) continue;
                        rapids++;
                        var slope = map.SlopeAt(tile);
                        Assert.AreNotEqual(Slope.Other, slope, $"Seed {seed} at {x},{y}");
                        var step = slope == Slope.AlongX ? new TileCoord(1, 0) : new TileCoord(0, 1);
                        Assert.IsTrue(map.IsNavigableWater(tile.Offset(step.X, step.Y)), $"Seed {seed} at {x},{y}");
                        Assert.IsTrue(map.IsNavigableWater(tile.Offset(-step.X, -step.Y)), $"Seed {seed} at {x},{y}");
                        Assert.IsFalse(map.IsNavigableWater(tile));
                    }
                }
            }
            Assert.That(added, Is.GreaterThan(20 * 20), "Rivers should add a good length of water.");
            Assert.That(rapids, Is.GreaterThan(10), "Rivers should drop down from high ground.");
        }

        [Test]
        public void ARiverMapSavesAndLoads()
        {
            var simulation = new Simulation(new GameSettings { hillHeight = 8, rivers = 2, seaCoasts = 2 });
            var loaded = SaveGame.Read(SaveGame.Write(simulation));
            Assert.AreEqual(Water(simulation.Map), Water(loaded.Map));
        }

        /// <summary>Land in the middle of the picture, rising eastwards, with sea around it.</summary>
        private static Heightmap Island()
        {
            const int size = 64;
            var grey = new byte[size * size];
            for (int y = 4; y < size - 4; y++)
            {
                for (int x = 4; x < size - 4; x++) grey[y * size + x] = (byte)(20 + x * 3);
            }
            return new Heightmap(size, size, grey);
        }

        [Test]
        public void AHeightmapShapesTheLandWithSeaWhereItIsBlack()
        {
            var simulation = new Simulation(new GameSettings { mapSize = 64, hillHeight = 4, rivers = 1 }, null, Island());
            var map = simulation.Map;
            Assert.IsTrue(map.IsNavigableWater(new TileCoord(0, 0)));
            Assert.That(map.TileHeight(new TileCoord(52, 8)), Is.GreaterThan(map.TileHeight(new TileCoord(8, 8))));
            Assert.AreEqual(2, simulation.Towns.Count);
            Assert.AreEqual(0, simulation.Buses.Count);
            foreach (var town in simulation.Towns)
            {
                Assert.AreEqual(TileType.Road, map[town.Centre]);
                Assert.IsTrue(map.IsFlat(town.Centre));
                Assert.That(town.Houses, Is.GreaterThan(0));
            }
            for (int i = 0; i < 2000; i++) simulation.Step();
        }

        [Test]
        public void AHeightmapWithNoLandIsRefused()
        {
            var sea = new Heightmap(8, 8, new byte[64]);
            Assert.Throws<System.InvalidOperationException>(() => new Simulation(new GameSettings(), null, sea));
        }
    }
}
