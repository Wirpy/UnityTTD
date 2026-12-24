using NUnit.Framework;
using UnityTTD.Core;

namespace UnityTTD.Tests
{
    public class TerrainTests
    {
        private static Simulation Hilly(int seed = 1) =>
            new Simulation(new GameSettings { seed = seed, hillHeight = 4, startMoney = 1000000 });

        /// <summary>A grass tile with room around it to reshape, found on a flat map.</summary>
        private static TileCoord OpenTile(Simulation simulation)
        {
            for (int y = 3; y < simulation.Map.Height - 3; y++)
            {
                for (int x = 3; x < simulation.Map.Width - 3; x++)
                {
                    bool open = true;
                    for (int dy = -3; dy <= 3; dy++)
                    {
                        for (int dx = -3; dx <= 3; dx++)
                        {
                            var type = simulation.Map[new TileCoord(x + dx, y + dy)];
                            open &= type == TileType.Grass;
                        }
                    }
                    if (open) return new TileCoord(x, y);
                }
            }
            Assert.Fail("No open ground.");
            return default;
        }

        [Test]
        public void HillsNeverStepMoreThanOneLevelAndLeaveBuildingsFlat()
        {
            for (int seed = 0; seed < 30; seed++)
            {
                var map = Hilly(seed).Map;
                int highest = 0;
                for (int y = 0; y <= map.Height; y++)
                {
                    for (int x = 0; x <= map.Width; x++)
                    {
                        int height = map.CornerHeight(x, y);
                        highest = System.Math.Max(highest, height);
                        if (x < map.Width) Assert.LessOrEqual(System.Math.Abs(height - map.CornerHeight(x + 1, y)), 1);
                        if (y < map.Height) Assert.LessOrEqual(System.Math.Abs(height - map.CornerHeight(x, y + 1)), 1);
                    }
                }
                Assert.That(highest, Is.InRange(1, 4), $"seed {seed}");

                for (int y = 0; y < map.Height; y++)
                {
                    for (int x = 0; x < map.Width; x++)
                    {
                        var tile = new TileCoord(x, y);
                        if (map[tile] != TileType.Grass && map[tile] != TileType.Trees) Assert.IsTrue(map.IsFlat(tile), $"seed {seed} {tile}");
                    }
                }
            }
        }

        [Test]
        public void RaisingACornerTwiceDragsItsNeighboursAndCosts()
        {
            var simulation = new Simulation(new GameSettings());
            var at = OpenTile(simulation);
            Assert.IsTrue(simulation.ChangeHeight(at.X, at.Y, 1).Ok);
            Assert.AreEqual(simulation.Settings.startMoney - 187, simulation.Company.Money);
            Assert.IsTrue(simulation.ChangeHeight(at.X, at.Y, 1).Ok);
            Assert.AreEqual(1, simulation.Map.CornerHeight(at.X + 1, at.Y + 1));
            Assert.AreEqual(simulation.Settings.startMoney - 187 * 10, simulation.Company.Money);
        }

        [Test]
        public void LandUnderSomethingBuiltDoesNotMove()
        {
            var simulation = new Simulation(new GameSettings());
            var centre = simulation.Towns[0].Centre;
            Assert.IsFalse(simulation.ChangeHeight(centre.X, centre.Y, 1).Ok);
            Assert.IsFalse(simulation.ChangeHeight(centre.X, centre.Y, -1).Ok);
            Assert.AreEqual(simulation.Settings.startMoney, simulation.Company.Money);
        }

        [Test]
        public void RoadAndTrackOnlyClimbStraightUpASlope()
        {
            var simulation = new Simulation(new GameSettings { startMoney = 100000 });
            var at = OpenTile(simulation);
            // Raise the east edge of one tile, so it climbs going east.
            Assert.IsTrue(simulation.ChangeHeight(at.X + 1, at.Y, 1).Ok);
            Assert.IsTrue(simulation.ChangeHeight(at.X + 1, at.Y + 1, 1).Ok);
            Assert.AreEqual(Slope.AlongX, simulation.Map.SlopeAt(at));

            Assert.IsFalse(simulation.BuildStop(at).Ok);
            Assert.IsTrue(simulation.BuildRoad(at).Ok);
            Assert.IsFalse(simulation.BuildStop(at).Ok);
            Assert.IsFalse(simulation.Map.HasFoundation(at));
            // Turning across the slope takes a foundation.
            Assert.IsTrue(simulation.BuildRoad(at.Offset(0, 1)).Ok);
            Assert.IsTrue(simulation.Map.HasFoundation(at));
        }

        [Test]
        public void LayersOnATileMayNotShareALevel()
        {
            var map = new GameMap(32);
            var tile = new TileCoord(5, 5);
            Assert.IsTrue(map.TryAddLayer(tile, new TileLayer(1, 2, true, TrackPieces.None)));
            Assert.IsFalse(map.TryAddLayer(tile, new TileLayer(1, 3, false, TrackPieces.WestEast)));
            Assert.IsTrue(map.TryAddLayer(tile, new TileLayer(2, 3, false, TrackPieces.WestEast)));
            Assert.AreEqual(2, map.LayersAt(tile).Count);
        }
    }
}
