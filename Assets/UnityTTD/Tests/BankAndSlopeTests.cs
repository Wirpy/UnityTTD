using System.Collections.Generic;
using NUnit.Framework;
using UnityTTD.Core;

namespace UnityTTD.Tests
{
    /// <summary>Rivers, bridge heads and road on awkward slopes.</summary>
    public class BankAndSlopeTests
    {
        private static Simulation Flat() =>
            new Simulation(new GameSettings { mapSize = 128, hillHeight = 0, townCount = 1, startMoney = 10000000, vehicleBreakdowns = 0 });

        /// <summary>The south-west corner of a block of empty ground, raised to one height.</summary>
        private static TileCoord Block(Simulation game, int size, int height)
        {
            var map = game.Map;
            for (int y = 1; y + size + 1 < map.Height; y++)
            {
                for (int x = 1; x + size + 1 < map.Width; x++)
                {
                    bool open = true;
                    for (int dy = -1; dy <= size; dy++)
                    {
                        for (int dx = -1; dx <= size; dx++) open &= map[new TileCoord(x + dx, y + dy)] == TileType.Grass;
                    }
                    if (!open) continue;
                    for (int cy = y; cy <= y + size; cy++)
                    {
                        for (int cx = x; cx <= x + size; cx++) map.SetCornerHeight(cx, cy, height);
                    }
                    return new TileCoord(x, y);
                }
            }
            Assert.Fail("No open ground.");
            return default;
        }

        [Test]
        public void ARiverHasToBeDemolishedBeforeTheGroundIsRaised()
        {
            var game = Flat();
            var at = Block(game, 7, 1).Offset(3, 3);
            game.Map[at] = TileType.Water;

            var refused = game.ChangeHeight(at.X, at.Y, 1);
            StringAssert.Contains("river", refused.Error);
            var cleared = game.DemolishArea(at, at);
            Assert.IsTrue(cleared.Ok, cleared.Error);
            Assert.AreEqual(TileType.Grass, game.Map[at]);
            Assert.IsTrue(game.ChangeHeight(at.X, at.Y, 1).Ok);
        }

        [Test]
        public void TreesDoNotStopTheGroundBeingRaised()
        {
            var game = Flat();
            var at = Block(game, 5, 0).Offset(2, 2);
            game.Map[at] = TileType.Trees;
            Assert.IsTrue(game.ChangeHeight(at.X, at.Y, 1).Ok);
        }

        [Test]
        public void ABridgeHeadOnAnAwkwardSlopeGetsAFoundation()
        {
            var game = Flat();
            var from = Block(game, 7, 0).Offset(0, 3);
            var to = from.Offset(4, 0);
            // One corner up: no way for the deck to meet it as it lies.
            game.Map.SetCornerHeight(from.X, from.Y, 1);
            game.Map.SetCornerHeight(to.X + 1, to.Y + 1, 1);

            var built = game.BuildBridge(from, to, true);
            Assert.IsTrue(built.Ok, built.Error);
            Assert.IsTrue(game.Map.HasFoundation(from));
            Assert.IsTrue(game.Map.HasFoundation(to));
            Assert.AreEqual(2, game.Map.SpanAt(from).Level);
            Assert.IsTrue(game.RemoveRoad(from).Ok);
            Assert.IsFalse(game.Map.HasFoundation(from));
        }

        [Test]
        public void BridgeHeadsAtDifferentHeightsStillHaveToMeet()
        {
            var game = Flat();
            var from = Block(game, 7, 0).Offset(0, 3);
            var to = from.Offset(4, 0);
            foreach (var (x, y) in new[] { (to.X, to.Y), (to.X + 1, to.Y), (to.X, to.Y + 1), (to.X + 1, to.Y + 1) })
            {
                game.Map.SetCornerHeight(x, y, 1);
            }
            Assert.IsFalse(game.BuildBridge(from, to, true).Ok);
        }

        [Test]
        public void ABendOnTheFlatSideOfASlopeLiesOnTheGround()
        {
            var game = Flat();
            var corner = Block(game, 7, 0).Offset(3, 3);
            game.Map.SetCornerHeight(corner.X + 1, corner.Y + 1, 1);
            var drag = new List<TileCoord> { corner.Offset(-2, 0), corner.Offset(-1, 0), corner, corner.Offset(0, -1), corner.Offset(0, -2) };
            var command = new BuildRoadLineCommand(drag) { Company = game.Company.Id };

            Assert.IsTrue(game.Execute(command).Ok);
            Assert.IsFalse(game.Map.HasFoundation(corner));
            for (int i = 1; i < drag.Count; i++)
            {
                Assert.AreEqual(TileType.Road, game.Map[drag[i]]);
                Assert.IsTrue(game.Map.Joins(drag[i - 1], drag[i]), $"Parted at {drag[i]}.");
            }
        }

        [Test]
        public void StraightTrackBesideABendStaysStraight()
        {
            var game = Flat();
            var at = Block(game, 7, 0).Offset(2, 3);
            var corner = at.Offset(2, 0);
            Assert.IsTrue(game.BuildRail(at, TrackPieces.WestEast).Ok);
            Assert.IsTrue(game.BuildRail(at.Offset(1, 0), TrackPieces.WestEast).Ok);
            var bend = Track.Joining(Side.West, Side.North);
            Assert.IsTrue(game.BuildRail(corner, bend).Ok);
            var leg = new RailLeg(at.Offset(1, 0), Side.West, Side.East);
            for (int i = 0; i <= 10; i++)
            {
                game.TrackPoint(leg, i / 10f, out _, out float y, out _, out _);
                Assert.AreEqual(at.Y, y, 0.0001f);
            }
            game.TrackPoint(new RailLeg(corner, Side.West, Side.North), 0f, out _, out _, out _, out float alongY);
            Assert.AreEqual(0f, alongY, 0.0001f);
        }

        [Test]
        public void WhatStandsOnAFoundationIsDrawnOnItsTop()
        {
            var game = Flat();
            var at = Block(game, 3, 1).Offset(1, 1);
            var map = game.Map;
            map.SetCornerHeight(at.X + 1, at.Y + 1, 2);
            map.SetFoundation(at, true);
            foreach (float x in new[] { 0f, 0.25f, 0.5f, 1f })
            {
                foreach (float y in new[] { 0f, 0.5f, 0.75f, 1f })
                    Assert.AreEqual(2f, map.DrawnHeight(at, at.X + x, at.Y + y), 0.0001f);
            }

            // A ramp climbing east: one level at its west side, two at its east.
            map.SetRamp(at, Side.East);
            Assert.AreEqual(1f, map.DrawnHeight(at, at.X, at.Y + 0.5f), 0.0001f);
            Assert.AreEqual(1.5f, map.DrawnHeight(at, at.X + 0.5f, at.Y + 0.5f), 0.0001f);
            Assert.AreEqual(2f, map.DrawnHeight(at, at.X + 1, at.Y + 0.5f), 0.0001f);
        }

        [Test]
        public void BareGroundIsDrawnFoldedAlongItsLevelDiagonal()
        {
            var game = Flat();
            var at = Block(game, 3, 0).Offset(1, 1);
            var map = game.Map;
            map.SetCornerHeight(at.X + 1, at.Y + 1, 1);
            Assert.IsFalse(map.FoldsRising(at));
            // The single raised corner leaves the other half of the tile level.
            Assert.AreEqual(0f, map.DrawnHeight(at, at.X + 0.5f, at.Y + 0.5f), 0.0001f);
            Assert.AreEqual(0.5f, map.DrawnHeight(at, at.X + 0.75f, at.Y + 0.75f), 0.0001f);
        }
    }
}
