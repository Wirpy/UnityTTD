using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityTTD.Core;

namespace UnityTTD.Tests
{
    public class CurveTests
    {
        private static Simulation Rich()
        {
            var simulation = new Simulation(new GameSettings { startMoney = 1000000 });
            return simulation;
        }

        /// <summary>The lower left corner of an empty block of this size.</summary>
        private static TileCoord OpenBlock(Simulation simulation, int width, int height)
        {
            for (int y = 0; y + height <= simulation.Map.Height; y++)
            {
                for (int x = 0; x + width <= simulation.Map.Width; x++)
                {
                    bool open = true;
                    for (int dy = 0; dy < height; dy++)
                    {
                        for (int dx = 0; dx < width; dx++) open &= simulation.Map[new TileCoord(x + dx, y + dy)] == TileType.Grass;
                    }
                    if (open) return new TileCoord(x, y);
                }
            }
            Assert.Fail("No open ground.");
            return default;
        }

        private static float Distance(float x, float y, float u, float v) => (float)Math.Sqrt((x - u) * (x - u) + (y - v) * (y - v));

        [Test]
        public void EachSizeStartsAndEndsStraightAndStaysNearItsTiles()
        {
            foreach (int size in TrackCurve.Sizes)
            {
                foreach (var heading in Track.Sides)
                {
                    foreach (bool left in new[] { true, false })
                    {
                        var simulation = Rich();
                        Track.Offset(heading, out int ux, out int uy);
                        Track.Offset((Side)(((int)heading + (left ? 1 : 3)) % 4), out int vx, out int vy);
                        var at = OpenBlock(simulation, 7, 7).Offset(ux + vx < 0 ? 6 : 0, uy + vy < 0 ? 6 : 0);
                        Assert.IsTrue(simulation.BuildCurve(at, heading, left, size).Ok);
                        var legs = simulation.Curves[0].Legs;
                        Assert.AreEqual(2 * size - 1, legs.Count);
                        Assert.AreEqual(Track.Opposite(heading), legs[0].In);
                        for (int i = 1; i < legs.Count; i++)
                        {
                            Assert.AreEqual(Track.Next(legs[i - 1].Tile, legs[i - 1].Out), legs[i].Tile);
                            Assert.IsFalse(Track.IsRightAngle(legs[i - 1], legs[i]));
                        }
                        for (int i = 0; i < legs.Count; i++)
                        {
                            simulation.Curves[0].Point((i + 0.5f) / legs.Count, out var x, out var y, out _, out _);
                            Assert.Less(Distance(x, y, legs[i].Tile.X, legs[i].Tile.Y), 0.75f);
                        }
                    }
                }
            }
        }

        [Test]
        public void ACurveIsBuiltAndLiftedAsOne()
        {
            var simulation = Rich();
            var at = OpenBlock(simulation, 5, 5);
            double money = simulation.Company.Money;
            Assert.IsTrue(simulation.BuildCurve(at, Side.East, true, 3).Ok);
            Assert.AreEqual(money - 5 * (75 + 15), simulation.Company.Money, 0.001);
            Assert.IsFalse(simulation.BuildCurve(at, Side.East, true, 3).Ok);
            Assert.IsFalse(simulation.BuildSignal(at).Ok);
            Assert.IsFalse(simulation.BuildRailStation(at, at).Ok);

            money = simulation.Company.Money;
            Assert.IsTrue(simulation.RemoveRail(at.Offset(2, 1)).Ok);
            Assert.AreEqual(money + 5 * 52, simulation.Company.Money, 0.001);
            Assert.AreEqual(0, simulation.Curves.Count);
            Assert.AreEqual(TileType.Grass, simulation.Map[at]);
        }

        [Test]
        public void LiftingACurveLeavesTheLineItBranchedFrom()
        {
            var simulation = Rich();
            var at = OpenBlock(simulation, 5, 3);
            Assert.IsTrue(simulation.BuildRailLine(new[] { at, at.Offset(1, 0), at.Offset(2, 0) }).Ok);
            Assert.IsTrue(simulation.BuildCurve(at, Side.East, true, 3).Ok);
            Assert.IsTrue(simulation.RemoveRail(at.Offset(2, 2)).Ok);
            Assert.AreEqual(TrackPieces.WestEast, simulation.Map.TrackAt(at));
            Assert.AreEqual(TrackPieces.WestEast, simulation.Map.TrackAt(at.Offset(1, 0)));
        }

        [Test]
        public void ACurveNeedsLevelGround()
        {
            var simulation = Rich();
            var at = OpenBlock(simulation, 7, 7).Offset(1, 1);
            var corner = at.Offset(3, 2);
            Assert.IsTrue(simulation.ChangeHeight(corner.X, corner.Y, 1).Ok);
            Assert.IsFalse(simulation.BuildCurve(at, Side.East, true, 3).Ok);
            Assert.AreEqual(0, simulation.Curves.Count);
        }

        [Test]
        public void ACurveCannotCoverTheEndOfABridge()
        {
            var simulation = Rich();
            var at = OpenBlock(simulation, 7, 7);
            Assert.IsTrue(simulation.BuildBridge(at, at.Offset(3, 0), false).Ok);
            Assert.IsFalse(simulation.BuildCurve(at, Side.East, true, 3).Ok);
            Assert.AreEqual(0, simulation.Curves.Count);
        }

        [Test]
        public void DraggingPicksTheSizeAndTheSide()
        {
            var simulation = Rich();
            var at = OpenBlock(simulation, 5, 5).Offset(0, 4);
            Assert.IsTrue(simulation.BuildCurveByDrag(new[] { at, at.Offset(1, 0), at.Offset(4, -4) }).Ok);
            var curve = simulation.Curves[0];
            Assert.AreEqual(5, curve.Size);
            Assert.AreEqual(at.Offset(4, -4), curve.Legs[curve.Legs.Count - 1].Tile);
        }

        [Test]
        public void AStraightDragLaysPlainTrack()
        {
            var simulation = Rich();
            var at = OpenBlock(simulation, 5, 1);
            Assert.IsTrue(simulation.BuildCurveByDrag(new[] { at, at.Offset(1, 0), at.Offset(4, 0) }).Ok);
            Assert.AreEqual(0, simulation.Curves.Count);
            Assert.AreEqual(TrackPieces.WestEast, simulation.Map.TrackAt(at.Offset(4, 0)));
        }

        [Test]
        public void FlippingADragTurnsTheCurveTheOtherWayRound()
        {
            var simulation = Rich();
            var at = OpenBlock(simulation, 5, 5);
            var drag = new[] { at, at.Offset(1, 0), at.Offset(2, 2) };
            var plain = simulation.PlanCurveByDrag(drag, out _);
            var flipped = simulation.PlanCurveByDrag(drag, out _, true);
            Assert.AreEqual(at.Offset(1, 0), plain.Legs[1].Tile);
            Assert.AreEqual(at.Offset(0, 1), flipped.Legs[1].Tile);
            Assert.AreEqual(plain.Legs[plain.Legs.Count - 1].Tile, flipped.Legs[flipped.Legs.Count - 1].Tile);
        }

        [Test]
        public void ACurveGetsAFoundationWhereTheGroundAloneWouldNotDo()
        {
            var simulation = Rich();
            var at = OpenBlock(simulation, 7, 7).Offset(1, 1);
            // One corner up where the curve starts, which takes a ramp.
            Assert.IsTrue(simulation.ChangeHeight(at.X, at.Y, 1).Ok);
            var result = simulation.BuildCurve(at, Side.East, true, 3);
            Assert.IsTrue(result.Ok, result.Error);
            Assert.AreEqual(Side.West, simulation.Map.RampAt(at));
            var legs = simulation.Curves[0].Legs;
            for (int i = 1; i < legs.Count; i++)
            {
                Assert.AreEqual(simulation.Map.EdgeHeight2(legs[i - 1].Tile, legs[i - 1].Out), simulation.Map.EdgeHeight2(legs[i].Tile, legs[i].In), $"leg {i}");
            }
        }

        [Test]
        public void ADiagonalLineClimbsAHillsideAndATrainFollows()
        {
            var simulation = Rich();
            var at = OpenBlock(simulation, 7, 7).Offset(1, 1);
            // A slope rising east across the third column of tiles.
            for (int y = -1; y <= 6; y++) Assert.IsTrue(Raise(simulation, at.X + 3, at.Y + y, 1));
            var tiles = new List<TileCoord> { at };
            for (int i = 1; i < 9; i++) tiles.Add(tiles[i - 1].Offset(i % 2, 1 - i % 2));
            var result = simulation.BuildRailLine(tiles);
            Assert.IsTrue(result.Ok, result.Error);
            foreach (var tile in tiles) Assert.AreEqual(TileType.Rail, simulation.Map[tile]);
        }

        [Test]
        public void DiagonalRoadClimbsAHillside()
        {
            var simulation = Rich();
            var at = OpenBlock(simulation, 7, 7).Offset(1, 1);
            for (int y = -1; y <= 6; y++) Assert.IsTrue(Raise(simulation, at.X + 3, at.Y + y, 1));
            var tiles = new List<TileCoord>();
            for (int i = 0; i < 5; i++) tiles.Add(at.Offset(i, i));
            var result = simulation.Execute(new BuildRoadLineCommand(tiles) { Company = simulation.Company.Id });
            Assert.IsTrue(result.Ok, result.Error);
            foreach (var tile in tiles) Assert.AreEqual(TileType.Road, simulation.Map[tile]);
            Assert.IsFalse(simulation.Map.HasFoundation(at.Offset(2, 2)));
        }

        [Test]
        public void DiagonalsAreNeverRefusedForTheLieOfTheLand()
        {
            var game = new Simulation(new GameSettings { startMoney = 100000000, mapSize = 96, hillHeight = 4 });
            var refused = new List<string>();
            int tried = 0;
            for (int y = 2; y < game.Map.Height - 12; y += 5)
            {
                for (int x = 2; x < game.Map.Width - 12; x += 5)
                {
                    var tiles = new List<TileCoord> { new TileCoord(x, y) };
                    for (int i = 1; i < 8; i++) tiles.Add(tiles[i - 1].Offset(i % 2, 1 - i % 2));
                    if (!tiles.TrueForAll(t => game.Map[t] == TileType.Grass || game.Map[t] == TileType.Trees)) continue;
                    if (tiles.TrueForAll(game.Map.IsFlat)) continue;
                    tried++;
                    // Dragged with autorail, which lays only corner pieces.
                    var copy = game.Copy();
                    var drag = copy.Autorail(tiles[0], tiles[0].Offset(4, 4), 0.5f, 0.5f);
                    var run = copy.Execute(new BuildRailRunCommand(drag) { Company = copy.Company.Id });
                    // Laid as a line, which starts and ends with a straight piece.
                    var line = game.Copy().BuildRailLine(tiles);
                    if (!run.Ok && run.Error.Contains("slope")) refused.Add($"{x}:{y} autorail {run.Error}");
                    if (!line.Ok) refused.Add($"{x}:{y} line {line.Error}");
                }
            }
            Assert.Greater(tried, 20);
            Assert.IsEmpty(refused, string.Join("\n", refused));
        }

        [Test]
        public void ABranchDraggedOntoACurveTurnsIntoItBothWays()
        {
            var simulation = Rich();
            var at = ClearedBlock(simulation, 6, 8).Offset(1, 3);
            Assert.IsTrue(simulation.BuildCurve(at, Side.East, true, 3).Ok);
            var middle = simulation.Curves[0].Legs[1];
            var from = middle.Tile.Offset(0, -3);
            if (middle.Tile.Offset(0, -1).Equals(simulation.Curves[0].Legs[0].Tile)) from = middle.Tile.Offset(3, 0);
            var run = simulation.JoinBends(BuildPlan.Autorail(from, middle.Tile, 0.5f, 0.5f));
            var turns = run.FindAll(p => p.Tile.Equals(middle.Tile));
            Assert.AreEqual(2, turns.Count);
            var result = simulation.Execute(new BuildRailRunCommand(run) { Company = simulation.Company.Id });
            Assert.IsTrue(result.Ok, result.Error);
        }

        private static bool Raise(Simulation simulation, int x, int y, int height)
        {
            if (simulation.Map.CornerHeight(x, y) >= height) return true;
            return simulation.ChangeHeight(x, y, 1).Ok;
        }

        /// <summary>A flat block with the trees and whatever else is loose taken off it.</summary>
        private static TileCoord ClearedBlock(Simulation simulation, int width, int height)
        {
            var map = simulation.Map;
            for (int y = 0; y + height <= map.Height; y++)
            {
                for (int x = 0; x + width <= map.Width; x++)
                {
                    bool flat = true;
                    for (int dy = 0; dy < height; dy++)
                    {
                        for (int dx = 0; dx < width; dx++)
                        {
                            var tile = new TileCoord(x + dx, y + dy);
                            flat &= map.IsFlat(tile) && (map[tile] == TileType.Grass || map[tile] == TileType.Trees);
                        }
                    }
                    if (!flat) continue;
                    for (int dy = 0; dy < height; dy++)
                    {
                        for (int dx = 0; dx < width; dx++) map[new TileCoord(x + dx, y + dy)] = TileType.Grass;
                    }
                    return new TileCoord(x, y);
                }
            }
            Assert.Fail("No flat ground.");
            return default;
        }

        /// <summary>A depot, a curve of the given size and a station where it ends.</summary>
        private static Train TrainRoundCurve(Simulation simulation, int size, out TileCoord station)
        {
            var at = ClearedBlock(simulation, size + 1, size + 2).Offset(1, 0);
            Assert.IsTrue(simulation.BuildCurve(at, Side.East, true, size).Ok);
            station = at.Offset(size - 1, size);
            Assert.IsTrue(simulation.BuildRailStation(station, station).Ok);
            Assert.IsTrue(simulation.BuildDepot(at.Offset(-1, 0)).Ok);
            Assert.IsTrue(simulation.BuyTrain(at.Offset(-1, 0), simulation.Settings.engines[2], 1).Ok);
            var train = simulation.Trains[0];
            Assert.IsTrue(simulation.AddOrder(train, station).Ok);
            Assert.IsTrue(simulation.StartStopTrain(train).Ok);
            return train;
        }

        [Test]
        public void TrainsFollowTheArcWithoutJumping()
        {
            foreach (int size in TrackCurve.Sizes)
            {
                var simulation = Rich();
                var train = TrainRoundCurve(simulation, size, out var station);
                float lastX = 0f, lastY = 0f;
                bool seen = false, arrived = false;
                for (int i = 0; i < 1000 && !arrived; i++)
                {
                    simulation.Step();
                    if (!simulation.CarPosition(train, 0, out var x, out var y, out _, out _)) continue;
                    if (seen) Assert.Less(Distance(x, y, lastX, lastY), 0.3f, $"size {size}");
                    seen = true;
                    lastX = x;
                    lastY = y;
                    arrived = train.State == TrainState.Loading;
                }
                Assert.IsTrue(arrived, $"size {size}");
            }
        }

        [Test]
        public void WiderCurvesAllowMoreSpeed()
        {
            var limits = new List<float>();
            foreach (int size in TrackCurve.Sizes)
            {
                var simulation = Rich();
                var train = TrainRoundCurve(simulation, size, out _);
                float slowest = float.MaxValue;
                for (int i = 0; i < 400; i++)
                {
                    simulation.Step();
                    if (train.State == TrainState.Running) slowest = Math.Min(slowest, simulation.BendSpeedLimit(train));
                }
                limits.Add(slowest);
            }
            Assert.AreEqual(new List<float> { 1.4f, 2f, 2f, 2.7f, 2.7f }, limits);
        }

        [Test]
        public void ShortBendsAreDrawnAsASmoothLine()
        {
            var simulation = Rich();
            var at = OpenBlock(simulation, 4, 4);
            var path = new[] { at, at.Offset(1, 0), at.Offset(2, 0), at.Offset(2, 1), at.Offset(2, 2) };
            Assert.IsTrue(simulation.BuildRailLine(path).Ok);
            var legs = new[]
            {
                new RailLeg(path[0], Side.West, Side.East),
                new RailLeg(path[1], Side.West, Side.East),
                new RailLeg(path[2], Side.West, Side.North),
                new RailLeg(path[3], Side.South, Side.North),
            };
            for (int i = 1; i < legs.Length; i++)
            {
                simulation.TrackPoint(legs[i - 1], 1f, out var x1, out var y1, out var ax, out var ay);
                simulation.TrackPoint(legs[i], 0f, out var x2, out var y2, out var bx, out var by);
                Assert.Less(Distance(x1, y1, x2, y2), 0.001f);
                double turn = Math.Atan2(ay, ax) - Math.Atan2(by, bx);
                Assert.Less(Math.Abs(turn), 0.001);
            }
        }
    }
}
