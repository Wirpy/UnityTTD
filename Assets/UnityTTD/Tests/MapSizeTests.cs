using NUnit.Framework;
using UnityTTD.Core;

namespace UnityTTD.Tests
{
    public class MapSizeTests
    {
        private static Simulation Game(int width, int height, int rivals = 0) => new Simulation(new GameSettings
        {
            seed = 5, mapSize = width, mapHeight = height, hillHeight = 4, seaCoasts = 2, rivers = 2, rivals = rivals,
        }, CargoTests.TestContent());

        [TestCase(64, 256)]
        [TestCase(256, 64)]
        [TestCase(128, 512)]
        public void TheSidesOfAMapCanDiffer(int width, int height)
        {
            var game = Game(width, height);
            var map = game.Map;
            Assert.AreEqual(width, map.Width);
            Assert.AreEqual(height, map.Height);
            Assert.IsTrue(map.Contains(new TileCoord(width - 1, height - 1)));
            Assert.IsFalse(map.Contains(new TileCoord(width, 0)));
            Assert.IsFalse(map.Contains(new TileCoord(0, height)));
            Assert.AreEqual(1, game.Buses.Count);

            // No step between neighbouring corners is more than one level, right to the far edges.
            for (int y = 0; y <= height; y++)
            {
                for (int x = 0; x <= width; x++)
                {
                    if (x < width) Assert.LessOrEqual(System.Math.Abs(map.CornerHeight(x, y) - map.CornerHeight(x + 1, y)), 1);
                    if (y < height) Assert.LessOrEqual(System.Math.Abs(map.CornerHeight(x, y) - map.CornerHeight(x, y + 1)), 1);
                }
            }
        }

        [Test]
        public void ANonSquareMapComesBackFromASaveAsItWas()
        {
            var game = Game(64, 256);
            for (int i = 0; i < 500; i++) game.Step();
            var loaded = SaveGame.Read(SaveGame.Write(game));
            Assert.AreEqual(64, loaded.Map.Width);
            Assert.AreEqual(256, loaded.Map.Height);
            Assert.AreEqual(StateHash.Of(game), StateHash.Of(loaded));
            for (int i = 0; i < 500; i++)
            {
                game.Step();
                loaded.Step();
            }
            Assert.AreEqual(StateHash.Of(game), StateHash.Of(loaded));
        }

        [Test]
        public void TheFirstTownsOfALargeMapStandByItsMiddle()
        {
            var game = Game(1024, 512);
            foreach (var town in game.Towns)
            {
                Assert.LessOrEqual(System.Math.Abs(town.Centre.X - 512), 64);
                Assert.LessOrEqual(System.Math.Abs(town.Centre.Y - 256), 64);
            }
            Assert.AreEqual(1, game.Buses.Count);
            // Each industry is found where it stands.
            Assert.IsNotEmpty(game.Cargo.Industries);
            foreach (var industry in game.Cargo.Industries) Assert.AreSame(industry, game.Cargo.At(industry.Cells[0]));
        }

        [Test]
        public void AComputerRivalFindsRoomToBuildOnALargeMap()
        {
            var game = Game(384, 384, rivals: 1);
            int stops = game.Stops.Count;
            for (int i = 0; i < 40000 && game.Stops.Count == stops && game.TruckStops.Count == 0 && game.RailStations.Count == 0; i++) game.Step();
            Assert.Greater(game.Stops.Count + game.TruckStops.Count + game.RailStations.Count, stops);
        }

        [Test]
        public void AHeightmapFitsAMapOfAnyShape()
        {
            var grey = new byte[] { 200, 200, 200, 200 };
            var game = new Simulation(new GameSettings { mapSize = 128, mapHeight = 64, hillHeight = 4 }, null, new Heightmap(2, 2, grey));
            // A square picture sits in the middle of a wide map, with sea at both ends.
            Assert.AreEqual(TileType.Water, game.Map[new TileCoord(2, 32)]);
            Assert.AreEqual(TileType.Water, game.Map[new TileCoord(125, 32)]);
            Assert.AreNotEqual(TileType.Water, game.Map[new TileCoord(64, 10)]);
        }
    }
}
