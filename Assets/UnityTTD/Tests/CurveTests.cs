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
                        var at = OpenBlock(simulation, 5, 5).Offset(ux + vx < 0 ? 4 : 0, uy + vy < 0 ? 4 : 0);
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
            Assert.IsFalse(simulation.BuildCurveByDrag(new[] { at, at.Offset(1, 0), at.Offset(3, 0) }).Ok);
        }

        /// <summary>A depot, a curve of the given size and a station where it ends.</summary>
        private static Train TrainRoundCurve(Simulation simulation, int size, out TileCoord station)
        {
            var at = OpenBlock(simulation, size + 1, size + 2).Offset(1, 0);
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
            Assert.AreEqual(new List<float> { 1.4f, 2f, 2.7f }, limits);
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
