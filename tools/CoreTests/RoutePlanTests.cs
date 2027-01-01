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
    
        /// <summary>The pieces a train would run over, and that no two bends are sharper than it can take.</summary>
        private static void AssertNoKinks(List<TileCoord> tiles)
        {
            for (int i = 1; i < tiles.Count; i++)
            {
                Assert.AreEqual(1, tiles[i].ManhattanDistance(tiles[i - 1]));
                if (i > 1) Assert.AreNotEqual(tiles[i - 2], tiles[i], "doubles back");
            }
            // Two steps one way and then two across is a quarter turn within one tile.
            for (int i = 4; i < tiles.Count; i++)
            {
                var a = (tiles[i - 3].X - tiles[i - 4].X, tiles[i - 3].Y - tiles[i - 4].Y);
                var b = (tiles[i - 2].X - tiles[i - 3].X, tiles[i - 2].Y - tiles[i - 3].Y);
                var c = (tiles[i - 1].X - tiles[i - 2].X, tiles[i - 1].Y - tiles[i - 2].Y);
                var d = (tiles[i].X - tiles[i - 1].X, tiles[i].Y - tiles[i - 1].Y);
                Assert.IsFalse(a == b && c == d && b != c, $"sharp corner at {tiles[i - 2]}");
            }
        }

        [TestCase(10, 30, 30, 30, 30, 50)]
        [TestCase(20, 20, 30, 30, 22, 14)]
        [TestCase(30, 40, 30, 20, 30, 45)]
        [TestCase(20, 40, 20, 20, 14, 10)]
        public void TrackThroughPointsReachesThemAllWithoutSharpCorners(int ax, int ay, int bx, int by, int cx, int cy)
        {
            var points = Points((ax, ay), (bx, by), (cx, cy));
            var tiles = RoutePlan.Through(points, false);
            int first = tiles.IndexOf(points[0]), second = tiles.IndexOf(points[1]);
            Assert.AreEqual(0, first);
            Assert.Greater(second, 0);
            Assert.AreEqual(points[2], tiles[tiles.Count - 1]);
            AssertNoKinks(tiles);
        }

        [TestCase(16, 13, 8, 14, 13)]
        [TestCase(13, 16, 8, 13, 14)]
        [TestCase(6, 7, 8, 6, 7)]
        [TestCase(13, 13, 7, 13, 13)]
        [TestCase(11, 10, 2, 11, 10)]
        [TestCase(18, 13, 9, 18, 10)]
        public void AutorailSnapsAsOpenTtdDoes(int x, int y, int pieces, int lastX, int lastY)
        {
            var run = BuildPlan.Autorail(new TileCoord(10, 10), new TileCoord(x, y), 0.5f, 0.5f);
            Assert.AreEqual(pieces, run.Count);
            Assert.AreEqual(new TileCoord(10, 10), run[0].Tile);
            Assert.AreEqual(new TileCoord(lastX, lastY), run[run.Count - 1].Tile);
            // Each piece joins the next across the side they share.
            for (int i = 1; i < run.Count; i++)
            {
                var side = Track.Toward(run[i - 1].Tile, run[i].Tile);
                Assert.IsTrue(Track.Touches(run[i - 1].Piece, side));
                Assert.IsTrue(Track.Touches(run[i].Piece, Track.Opposite(side)));
            }
        }

        [Test]
        public void AutorailAndAutoroadRunStraightTowardsTheMouse()
        {
            var start = new TileCoord(10, 10);
            Assert.AreEqual(DragLock.WestEast, BuildPlan.Towards(start, new TileCoord(18, 12)));
            Assert.AreEqual(DragLock.SouthNorth, BuildPlan.Towards(start, new TileCoord(9, 3)));
            Assert.AreEqual(DragLock.Rising, BuildPlan.Towards(start, new TileCoord(16, 15)));
            Assert.AreEqual(DragLock.None, BuildPlan.Towards(start, start));
            CollectionAssert.AreEqual(Points((10, 10), (11, 11), (12, 12)), BuildPlan.Toward(start, new TileCoord(12, 12)));
        }
    }
}
