using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityTTD.Core;

namespace UnityTTD.Tests
{
    public class RoutePlanTests
    {
        private static List<TileCoord> Points(params (int x, int y)[] at) => at.Select(p => new TileCoord(p.x, p.y)).ToList();

        [TestCase(false)]
        [TestCase(true)]
        public void TheLinePassesThroughEveryPointStepByStep(bool road)
        {
            var points = Points((10, 10), (20, 13), (24, 24), (12, 26), (11, 18));
            var tiles = RoutePlan.Through(points, road);
            int next = 0;
            foreach (var tile in tiles)
            {
                if (next < points.Count && tile.Equals(points[next])) next++;
            }
            Assert.AreEqual(points.Count, next);
            for (int i = 1; i < tiles.Count; i++)
            {
                int dx = Math.Abs(tiles[i].X - tiles[i - 1].X), dy = Math.Abs(tiles[i].Y - tiles[i - 1].Y);
                Assert.AreEqual(1, road ? Math.Max(dx, dy) : dx + dy);
            }
        }

        [Test]
        public void AStraightRunThenASlantBecomesTrackThatBuilds()
        {
            var game = new Simulation(new GameSettings { seed = 8, mapSize = 64, hillHeight = 0, startMoney = 10000000 }, CargoTests.TestContent());
            var free = new List<TileCoord>();
            // Somewhere with nothing in the way of a line that runs east and then north-east.
            for (int y = 2; y < 40; y++)
            {
                for (int x = 2; x < 40; x++)
                {
                    var tiles = RoutePlan.Through(Points((x, y), (x + 5, y), (x + 9, y + 4), (x + 14, y + 4)), false);
                    if (!tiles.All(t => game.Map[t] == TileType.Grass && game.Map.IsFlat(t))) continue;
                    var result = game.Execute(new BuildRailLineCommand(tiles));
                    Assert.IsTrue(result.Ok, result.Error);
                    foreach (var tile in tiles) Assert.AreNotEqual(TrackPieces.None, game.Map.TrackAt(tile));
                    return;
                }
            }
            Assert.Fail("No open ground.");
        }

        [Test]
        public void ANewPointGoesIntoTheStretchItIsOn()
        {
            var points = Points((10, 10), (16, 10), (16, 16));
            Assert.AreEqual(1, RoutePlan.StretchAt(points, new TileCoord(13, 10), true));
            Assert.AreEqual(2, RoutePlan.StretchAt(points, new TileCoord(16, 13), true));
            Assert.AreEqual(-1, RoutePlan.StretchAt(points, new TileCoord(30, 30), true));
        }
    }
}
