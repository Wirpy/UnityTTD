using System.Collections.Generic;
using NUnit.Framework;
using UnityTTD.Core;

namespace UnityTTD.Tests
{
    public class TrainTests
    {
        private static void Run(Simulation simulation, float seconds)
        {
            for (int i = 0; i < (int)(seconds / Simulation.StepSeconds); i++) simulation.Step();
        }

        private static Simulation Rich(int seed = 1) => new Simulation(new GameSettings { startMoney = 1000000, seed = seed });

        /// <summary>The lower left corner of an empty, flat block of this size.</summary>
        private static TileCoord OpenBlock(Simulation simulation, int width, int height)
        {
            for (int y = 0; y + height <= simulation.Map.Size; y++)
            {
                for (int x = 0; x + width <= simulation.Map.Size; x++)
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

        private static List<TileCoord> Row(TileCoord start, int length)
        {
            var row = new List<TileCoord>();
            for (int i = 0; i < length; i++) row.Add(start.Offset(i, 0));
            return row;
        }

        /// <summary>A straight line with a two-tile platform at each end.</summary>
        private static List<TileCoord> Line(Simulation simulation, int length = 10)
        {
            var line = Row(OpenBlock(simulation, length, 1), length);
            Assert.IsTrue(simulation.BuildRailLine(line).Ok);
            Assert.IsTrue(simulation.BuildRailStation(line[0], line[1]).Ok);
            Assert.IsTrue(simulation.BuildRailStation(line[length - 2], line[length - 1]).Ok);
            return line;
        }

        private static CommandResult Buy(Simulation simulation, TileCoord a, TileCoord b) =>
            simulation.BuyTrain(simulation.RailStationAt(a), simulation.RailStationAt(b));

        [Test]
        public void TrainCarriesPassengersAndEarnsMoney()
        {
            // Stations beside the two towns, joined by a line south of the road.
            var simulation = Rich();
            var west = simulation.Towns[0].Centre;
            var east = simulation.Towns[1].Centre;
            int y = System.Math.Min(west.Y, east.Y) - 4;
            var line = Row(new TileCoord(west.X - 1, y), east.X - west.X + 3);
            Assert.IsTrue(simulation.BuildRailLine(line).Ok);
            Assert.IsTrue(simulation.BuildRailStation(line[0], line[2]).Ok);
            Assert.IsTrue(simulation.BuildRailStation(line[line.Count - 3], line[line.Count - 1]).Ok);
            Assert.IsTrue(Buy(simulation, line[0], line[line.Count - 1]).Ok);

            double before = simulation.Company.TotalEarned;
            int most = 0;
            for (int i = 0; i < 12000; i++)
            {
                simulation.Step();
                most = System.Math.Max(most, simulation.Trains[0].Passengers);
            }
            Assert.That(most, Is.InRange(1, simulation.Settings.trainCapacity));
            Assert.IsTrue(simulation.RailStationAt(line[0]).Served);
            Assert.Greater(simulation.Company.TotalEarned, before);
        }

        [Test]
        public void EngineLeadsBothWaysAndCarsStayOnTheTrack()
        {
            var simulation = Rich();
            var line = Line(simulation);
            Assert.IsTrue(Buy(simulation, line[0], line[9]).Ok);
            var train = simulation.Trains[0];
            var headings = new HashSet<bool>();
            float last = train.Position;
            for (int i = 0; i < 1000; i++)
            {
                simulation.Step();
                for (int car = 0; car < Train.Cars; car++)
                {
                    train.GetCar(car, out var leg, out var fraction);
                    Assert.AreNotEqual(TrackPieces.None, simulation.Map.TrackAt(leg.Tile) & leg.Piece);
                    Assert.That(fraction, Is.InRange(0f, 1f));
                }
                // The engine swaps ends on arrival, so only look at the train between stations.
                if (train.Position == last || train.Position <= 0f || train.Position >= 10 - Train.Length) continue;
                bool forward = train.Position > last;
                last = train.Position;
                train.GetCar(0, out var engine, out var a);
                train.GetCar(Train.Cars - 1, out var tail, out var b);
                Assert.AreEqual(forward, engine.Tile.X + a > tail.Tile.X + b);
                headings.Add(forward);
            }
            Assert.AreEqual(2, headings.Count);
        }

        [Test]
        public void SideBySideLinesStaySeparate()
        {
            var simulation = Rich();
            var corner = OpenBlock(simulation, 6, 2);
            var low = Row(corner, 6);
            var high = Row(corner.Offset(0, 1), 6);
            Assert.IsTrue(simulation.BuildRailLine(low).Ok);
            Assert.IsTrue(simulation.BuildRailLine(high).Ok);
            foreach (var tile in low) Assert.AreEqual(TrackPieces.WestEast, simulation.Map.TrackAt(tile));
            Assert.IsTrue(simulation.BuildRailStation(low[0], low[0]).Ok);
            Assert.IsTrue(simulation.BuildRailStation(high[5], high[5]).Ok);
            Assert.IsFalse(Buy(simulation, low[0], high[5]).Ok);
        }

        [Test]
        public void DiagonalTrackUsesCornerPiecesAndCarriesATrain()
        {
            var simulation = Rich();
            var at = OpenBlock(simulation, 6, 5);
            var path = new List<TileCoord> { at };
            for (int i = 0; i < 4; i++)
            {
                path.Add(at.Offset(i + 1, i));
                path.Add(at.Offset(i + 1, i + 1));
            }
            path.Add(at.Offset(5, 4));
            Assert.IsTrue(simulation.BuildRailLine(path).Ok);
            Assert.AreEqual(TrackPieces.NorthWest, simulation.Map.TrackAt(at.Offset(1, 0)));
            Assert.AreEqual(TrackPieces.SouthEast, simulation.Map.TrackAt(at.Offset(1, 1)));
            Assert.IsTrue(simulation.BuildRailStation(path[0], path[0]).Ok);
            Assert.IsTrue(simulation.BuildRailStation(path[path.Count - 1], path[path.Count - 1]).Ok);
            Assert.IsTrue(Buy(simulation, path[0], path[path.Count - 1]).Ok);
        }

        [Test]
        public void TrainsCannotTurnNinetyDegrees()
        {
            var simulation = Rich();
            var at = OpenBlock(simulation, 4, 4);
            // Two corner pieces in a row that would bend the line back.
            var path = new List<TileCoord> { at, at.Offset(1, 0), at.Offset(2, 0), at.Offset(2, 1), at.Offset(1, 1), at.Offset(0, 1) };
            Assert.IsTrue(simulation.BuildRailLine(path).Ok);
            Assert.IsTrue(simulation.BuildRailStation(path[0], path[0]).Ok);
            Assert.IsTrue(simulation.BuildRailStation(path[5], path[5]).Ok);
            Assert.IsFalse(Buy(simulation, path[0], path[5]).Ok);
        }

        [Test]
        public void TrackCrossesStraightRoadOnly()
        {
            var simulation = Rich();
            var at = OpenBlock(simulation, 5, 5);
            var road = new[] { at.Offset(2, 1), at.Offset(2, 2), at.Offset(2, 3) };
            foreach (var tile in road) Assert.IsTrue(simulation.BuildRoad(tile).Ok);
            Assert.IsFalse(simulation.BuildRail(road[1], TrackPieces.SouthNorth).Ok);
            Assert.IsFalse(simulation.BuildRail(road[1], TrackPieces.NorthEast).Ok);
            Assert.IsTrue(simulation.BuildRailLine(Row(at.Offset(0, 2), 5)).Ok);
            Assert.AreEqual(TileType.Road, simulation.Map[road[1]]);
            Assert.AreEqual(TrackPieces.WestEast, simulation.Map.TrackAt(road[1]));
            Assert.IsFalse(simulation.BuildRoad(at.Offset(1, 2)).Ok);
            Assert.IsFalse(simulation.BuildStop(road[1]).Ok);
            Assert.IsNotNull(PathFinder.Find(simulation.Map, road[0], road[2], t => simulation.Map[t] == TileType.Road));

            Assert.IsTrue(simulation.RemoveRoad(road[1]).Ok);
            Assert.AreEqual(TileType.Rail, simulation.Map[road[1]]);
            Assert.IsTrue(simulation.BuildRoad(road[1]).Ok);
            Assert.IsTrue(simulation.RemoveRail(road[1]).Ok);
            Assert.AreEqual(TileType.Road, simulation.Map[road[1]]);
        }

        [Test]
        public void AConnectedLineTakesOneTrain()
        {
            var simulation = Rich();
            var line = Line(simulation, 14);
            Assert.IsTrue(simulation.BuildRailStation(line[5], line[6]).Ok);
            Assert.IsTrue(Buy(simulation, line[0], line[5]).Ok);
            double money = simulation.Company.Money;
            Assert.IsFalse(Buy(simulation, line[6], line[13]).Ok);
            Assert.AreEqual(money, simulation.Company.Money);
            Assert.IsTrue(simulation.SellTrain().Ok);
            Assert.IsTrue(Buy(simulation, line[6], line[13]).Ok);
        }

        [Test]
        public void RemovingAStationTakesItsTrack()
        {
            var simulation = Rich();
            var line = Line(simulation);
            Assert.IsTrue(Buy(simulation, line[0], line[9]).Ok);
            Assert.IsFalse(simulation.RemoveRail(line[0]).Ok);
            Assert.IsTrue(simulation.SellTrain().Ok);
            Assert.IsTrue(simulation.RemoveRail(line[1]).Ok);
            Assert.IsNull(simulation.RailStationAt(line[0]));
            Assert.AreEqual(TileType.Grass, simulation.Map[line[0]]);
            Assert.AreEqual(TileType.Grass, simulation.Map[line[1]]);
        }

        [Test]
        public void CostsFollowOpenTtdsLowSetting()
        {
            var simulation = Rich();
            var line = Row(OpenBlock(simulation, 10, 1), 10);
            double money = simulation.Company.Money;
            Assert.IsTrue(simulation.BuildRailLine(line).Ok);
            Assert.AreEqual(money - 10 * 75, simulation.Company.Money);
            money = simulation.Company.Money;
            Assert.IsTrue(simulation.BuildRailStation(line[0], line[2]).Ok);
            Assert.AreEqual(money - 3 * 150 - 135, simulation.Company.Money);
            money = simulation.Company.Money;
            Assert.IsTrue(simulation.RemoveRail(line[9]).Ok);
            Assert.AreEqual(money + 52, simulation.Company.Money);
        }

        [Test]
        public void PlatformsCanBeAsLongAsOpenTtdsStationSpread()
        {
            var simulation = Rich();
            var at = OpenBlock(simulation, 13, 1);
            Assert.IsFalse(simulation.BuildRailStation(at, at.Offset(12, 0)).Ok);
            Assert.IsTrue(simulation.BuildRailStation(at, at.Offset(11, 0)).Ok);
            Assert.AreEqual(12, simulation.RailStationAt(at).Length);
        }

        [Test]
        public void RefusedStationsCostNothing()
        {
            var simulation = Rich();
            var at = OpenBlock(simulation, 9, 2);
            double money = simulation.Company.Money;
            Assert.IsFalse(simulation.BuildRailStation(at, at.Offset(1, 1)).Ok);
            Assert.IsFalse(simulation.BuildRailStation(simulation.Stops[0].Tile, simulation.Stops[0].Tile).Ok);
            Assert.AreEqual(money, simulation.Company.Money);
        }
    }
}
