using System.Collections.Generic;
using NUnit.Framework;
using UnityTTD.Core;

namespace UnityTTD.Tests
{
    public class BuildPlanTests
    {
        private Simulation sim;
        private TileCoord corner;

        /// <summary>A flat game with an empty square of 20 tiles, which <see cref="At"/> counts from.</summary>
        [SetUp]
        public void Open()
        {
            sim = new Simulation(new GameSettings { mapSize = 128, hillHeight = 0, townCount = 1, startMoney = 10000000, vehicleBreakdowns = 0 });
            for (int y = 0; y + 20 <= sim.Map.Height; y++)
            {
                for (int x = 0; x + 20 <= sim.Map.Width; x++)
                {
                    bool open = true;
                    for (int dy = 0; dy < 20 && open; dy++)
                    {
                        for (int dx = 0; dx < 20 && open; dx++) { var type = sim.Map[new TileCoord(x + dx, y + dy)]; open = type == TileType.Grass || type == TileType.Trees; }
                    }
                    if (!open) continue;
                    corner = new TileCoord(x, y);
                    return;
                }
            }
            Assert.Fail("No open ground.");
        }

        private TileCoord At(int x, int y) => corner.Offset(x, y);

        /// <summary>Each piece must leave its tile by the side the next one is entered from.</summary>
        private static void AssertJoined(List<PlanPiece> run)
        {
            for (int i = 0; i + 1 < run.Count; i++)
            {
                var here = run[i];
                var next = run[i + 1];
                var side = Track.Toward(here.Tile, next.Tile);
                Assert.AreEqual(1, here.Tile.ManhattanDistance(next.Tile));
                Assert.IsTrue(Track.Touches(here.Piece, side), $"{i}: {here.Piece} towards {side}");
                Assert.IsTrue(Track.Touches(next.Piece, Track.Opposite(side)), $"{i + 1}: {next.Piece}");
            }
        }

        [TestCase(DragLock.Rising, 16, 16, 0.8f, 0.2f)]
        [TestCase(DragLock.Rising, 4, 3, 0.2f, 0.8f)]
        [TestCase(DragLock.Falling, 16, 4, 0.8f, 0.8f)]
        [TestCase(DragLock.Falling, 4, 16, 0.2f, 0.2f)]
        public void ADiagonalDragLaysAJoinedLineWithNoRightAngles(DragLock held, int x, int y, float fx, float fy)
        {
            var run = BuildPlan.Run(At(10, 10), At(x, y), held, fx, fy);
            Assert.Greater(run.Count, 5);
            AssertJoined(run);
            var two = new HashSet<TrackPieces>();
            foreach (var piece in run) two.Add(piece.Piece);
            Assert.AreEqual(2, two.Count);
            var built = sim.Execute(new BuildRailRunCommand(run));
            Assert.IsTrue(built.Ok, built.Error);
        }

        // The mouse is a tile to one side of the diagonal through the first tile.
        [TestCase(DragLock.Rising, 5, 4)]
        [TestCase(DragLock.Rising, 4, 5)]
        [TestCase(DragLock.Rising, -5, -4)]
        [TestCase(DragLock.Rising, -4, -5)]
        [TestCase(DragLock.Falling, 5, -4)]
        [TestCase(DragLock.Falling, 4, -5)]
        [TestCase(DragLock.Falling, -5, 4)]
        [TestCase(DragLock.Falling, -4, 5)]
        public void ADiagonalDragRunsAlongTheMouseSide(DragLock held, int dx, int dy)
        {
            var run = BuildPlan.Run(At(10, 10), At(10 + dx, 10 + dy), held, 0.5f, 0.5f);
            AssertJoined(run);
            Assert.AreEqual(At(10 + dx, 10 + dy), run[run.Count - 1].Tile);
        }

        [Test]
        public void AStraightDragKeepsToItsDirection()
        {
            var run = BuildPlan.Run(At(5, 5), At(9, 7), DragLock.WestEast, 0.5f, 0.5f);
            Assert.AreEqual(5, run.Count);
            foreach (var piece in run)
            {
                Assert.AreEqual(At(0, 5).Y, piece.Tile.Y);
                Assert.AreEqual(TrackPieces.WestEast, piece.Piece);
            }
        }

        [Test]
        public void ThePlanOfADraggedLineIsWhatGetsBuilt()
        {
            var tiles = new List<TileCoord> { At(3, 3), At(4, 3), At(5, 3), At(5, 4), At(5, 5) };
            var plan = sim.PlanRailLine(tiles);
            Assert.IsTrue(sim.Execute(new BuildRailLineCommand(tiles)).Ok);
            Assert.AreEqual(tiles.Count, plan.Count);
            foreach (var piece in plan) Assert.AreEqual(piece.Piece, sim.Map.TrackAt(piece.Tile));
        }

        [Test]
        public void ARoadDragIsOneCommandAndPassesOverRoadThatIsThere()
        {
            Assert.IsTrue(sim.Execute(new BuildRoadCommand(At(4, 4))).Ok);
            var tiles = BuildPlan.Straight(At(2, 4), At(7, 4), DragLock.WestEast);
            var built = sim.Execute(new BuildRoadLineCommand(tiles));
            Assert.IsTrue(built.Ok, built.Error);
            foreach (var tile in tiles) Assert.AreEqual(TileType.Road, sim.Map[tile]);
        }

        [Test]
        public void PlatformsRunTheChosenWayEvenWhenTheStationIsWider()
        {
            var built = sim.Execute(new BuildRailStationCommand(At(5, 5), At(6, 8), axis: TrackPieces.WestEast));
            Assert.IsTrue(built.Ok, built.Error);
            Assert.AreEqual(TrackPieces.WestEast, sim.Map.TrackAt(At(5, 8)));
        }

        [Test]
        public void ADepotOpensTheWayItIsTold()
        {
            Assert.IsTrue(sim.Execute(new BuildRailDepotCommand(At(5, 5), door: Side.East)).Ok);
            Assert.AreEqual(Side.East, sim.Depots[At(5, 5)]);
        }
    }
}
