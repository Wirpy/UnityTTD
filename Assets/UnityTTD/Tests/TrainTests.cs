using System;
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

        private static Simulation Rich() => new Simulation(new GameSettings { startMoney = 1000000 });

        /// <summary>The lower left corner of an empty, flat block of this size.</summary>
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

        private static List<TileCoord> Row(TileCoord start, int length)
        {
            var row = new List<TileCoord>();
            for (int i = 0; i < length; i++) row.Add(start.Offset(i, 0));
            return row;
        }

        /// <summary>A depot, then a straight line with a two-tile platform at each end.</summary>
        internal static List<TileCoord> Line(Simulation simulation, int length = 12)
        {
            var line = Row(OpenBlock(simulation, length + 1, 1).Offset(1, 0), length);
            Assert.IsTrue(simulation.BuildRailLine(line).Ok);
            Assert.IsTrue(simulation.BuildDepot(line[0].Offset(-1, 0)).Ok);
            Assert.IsTrue(simulation.BuildRailStation(line[0], line[1]).Ok);
            Assert.IsTrue(simulation.BuildRailStation(line[length - 2], line[length - 1]).Ok);
            return line;
        }

        private static Train Buy(Simulation simulation, TileCoord depot, int carriages = 2)
        {
            Assert.IsTrue(simulation.BuyTrain(depot, simulation.Settings.engines[0], carriages).Ok);
            return simulation.Trains[simulation.Trains.Count - 1];
        }

        internal static Train Start(Simulation simulation, TileCoord depot, params TileCoord[] orders)
        {
            var train = Buy(simulation, depot);
            foreach (var tile in orders) Assert.IsTrue(simulation.AddOrder(train, tile).Ok);
            Assert.IsTrue(simulation.StartStopTrain(train).Ok);
            return train;
        }

        [Test]
        public void ATrainIsRefittedOnlyInItsDepot()
        {
            var simulation = new Simulation(new GameSettings { startMoney = 1000000, vehicleBreakdowns = 0 }, CargoTests.TestContent());
            var line = Line(simulation);
            var train = Buy(simulation, line[0].Offset(-1, 0), 3);
            var wanted = new[] { "coal", "", "coal" };
            int price = simulation.TrainRefitPrice(train, wanted);
            double money = simulation.Company.Money;

            Assert.IsFalse(simulation.RefitTrain(train, new[] { "coal" }).Ok, "Same number of cars.");
            Assert.IsFalse(simulation.RefitTrain(train, new[] { "", "", "" }).Ok, "Nothing to change.");
            var refit = simulation.Execute(new RefitTrainCommand(train, wanted));
            Assert.IsTrue(refit.Ok, refit.Error);
            Assert.AreEqual(1, train.PassengerCarriages);
            Assert.AreEqual("coal", train.Wagons[2].CargoId);
            Assert.Greater(price, 0);
            Assert.Less(simulation.Company.Money, money);
            SaveTests.AssertSame(simulation, SaveGame.Read(SaveGame.Write(simulation)));

            Assert.IsTrue(simulation.AddOrder(train, line[0]).Ok);
            Assert.IsTrue(simulation.AddOrder(train, line[line.Count - 1]).Ok);
            Assert.IsTrue(simulation.StartStopTrain(train).Ok);
            for (int i = 0; i < 200; i++) simulation.Step();
            Assert.IsFalse(simulation.RefitTrain(train, new[] { "", "", "" }).Ok);
        }

        internal static TileCoord Front(Train train)
        {
            Assert.IsTrue(train.GetCar(0, out var leg, out _));
            return leg.Tile;
        }

        /// <summary>Runs until the engine is on a tile, or fails.</summary>
        internal static void RunUntilAt(Simulation simulation, Train train, TileCoord tile, float limit = 200f)
        {
            for (int i = 0; i < limit / Simulation.StepSeconds; i++)
            {
                simulation.Step();
                if (train.State != TrainState.InDepot && train.GetCar(0, out var leg, out _) && leg.Tile.Equals(tile)) return;
            }
            Assert.Fail($"The train never reached {tile}; it is {train.State}.");
        }

        /// <summary>No two trains may ever hold the same track.</summary>
        internal static void AssertApart(Simulation simulation)
        {
            var held = new Dictionary<TileCoord, Train>();
            foreach (var train in simulation.Trains)
            {
                for (int car = 0; car < train.Cars; car++)
                {
                    if (!train.GetCar(car, out var leg, out _)) continue;
                    if (held.TryGetValue(leg.Tile, out var other)) Assert.AreSame(train, other, $"Two trains on {leg.Tile}");
                    held[leg.Tile] = train;
                }
            }
        }

        [Test]
        public void ATrainNeedsADepotAndOrders()
        {
            var simulation = Rich();
            var line = Line(simulation);
            var depot = line[0].Offset(-1, 0);
            Assert.IsFalse(simulation.BuyTrain(line[0], simulation.Settings.engines[0], 2).Ok);
            var train = Buy(simulation, depot);
            Assert.IsFalse(simulation.StartStopTrain(train).Ok);
            Run(simulation, 5f);
            Assert.AreEqual(TrainState.InDepot, train.State);
            Assert.IsFalse(train.GetCar(0, out _, out _));
        }

        [Test]
        public void TrainShuttlesBetweenItsOrdersWithTheEngineLeading()
        {
            var simulation = Rich();
            var line = Line(simulation);
            var train = Start(simulation, line[0].Offset(-1, 0), line[11], line[0]);
            RunUntilAt(simulation, train, line[11]);
            RunUntilAt(simulation, train, line[0]);
            RunUntilAt(simulation, train, line[11]);
            Assert.IsTrue(train.GetCar(train.Cars - 1, out var tail, out _));
            Assert.Less(tail.Tile.X, Front(train).X);
        }

        [Test]
        public void EnginesAppearWithTheirYear()
        {
            var simulation = Rich();
            // Without the shifted dates and the year on offer to one company.
            simulation.Settings.modelVariation = false;
            var engines = simulation.Settings.engines;
            Assert.AreEqual(1950, simulation.Calendar.Date.Year);
            Assert.IsTrue(simulation.CanBuy(engines[2]));
            Assert.IsFalse(simulation.CanBuy(engines[3]));
            Assert.AreEqual(8203 + 2 * 1447, simulation.TrainPrice(engines[0], 2));
            Run(simulation, 365f * 2f * 4f + 4f);
            Assert.IsTrue(simulation.CanBuy(engines[3]));
        }

        [Test]
        public void TrainsCarryPassengersBetweenTowns()
        {
            var simulation = Rich();
            var west = simulation.Towns[0].Centre;
            var east = simulation.Towns[1].Centre;
            int y = Math.Min(west.Y, east.Y) - 4;
            var line = Row(new TileCoord(west.X - 1, y), east.X - west.X + 3);
            Assert.IsTrue(simulation.BuildRailLine(line).Ok);
            Assert.IsTrue(simulation.BuildDepot(line[0].Offset(-1, 0)).Ok);
            Assert.IsTrue(simulation.BuildRailStation(line[0], line[2]).Ok);
            Assert.IsTrue(simulation.BuildRailStation(line[line.Count - 3], line[line.Count - 1]).Ok);
            var train = Start(simulation, line[0].Offset(-1, 0), line[0], line[line.Count - 1]);

            double before = simulation.Company.TotalEarned;
            int most = 0;
            for (int i = 0; i < 20000; i++)
            {
                simulation.Step();
                most = Math.Max(most, train.Passengers);
            }
            Assert.That(most, Is.InRange(1, 2 * simulation.Settings.carriageCapacity));
            Assert.Greater(simulation.Company.TotalEarned, before);
        }

        [Test]
        public void FullLoadHoldsTheTrainAtTheStation()
        {
            var simulation = Rich();
            var line = Line(simulation);
            var train = Start(simulation, line[0].Offset(-1, 0), line[11], line[0]);
            train.Orders.All[0].FullLoad = true;
            RunUntilAt(simulation, train, line[11]);
            Run(simulation, 60f);
            Assert.AreEqual(TrainState.Loading, train.State);
        }

        [Test]
        public void WithoutSignalsTheSecondTrainWaits()
        {
            var simulation = Rich();
            var line = Line(simulation);
            var depot = line[0].Offset(-1, 0);
            var first = Start(simulation, depot, line[11]);
            var second = Start(simulation, depot, line[11]);
            for (int i = 0; i < 2000; i++)
            {
                simulation.Step();
                AssertApart(simulation);
            }
            Assert.AreNotEqual(TrainState.InDepot, first.State);
            Assert.AreEqual(TrainState.InDepot, second.State);
        }

        [Test]
        public void SignalsLetASecondTrainFollow()
        {
            var simulation = Rich();
            var line = Line(simulation, 20);
            var depot = line[0].Offset(-1, 0);
            Assert.IsTrue(simulation.BuildSignal(line[6]).Ok);
            Assert.IsTrue(simulation.BuildSignal(line[12]).Ok);
            Assert.AreEqual(Side.East, simulation.Signals[line[6]].Facing);
            var first = Start(simulation, depot, line[19]);
            var second = Start(simulation, depot, line[19]);
            RunUntilAt(simulation, first, line[19]);
            for (int i = 0; i < 1000; i++)
            {
                simulation.Step();
                AssertApart(simulation);
            }
            // It has followed as far as the last signal before the occupied platform.
            Assert.AreEqual(TrainState.Waiting, second.State);
            Assert.AreEqual(line[11], Front(second));
        }

        [Test]
        public void AOneWaySignalCannotBePassedBackwards()
        {
            var simulation = Rich();
            var line = Line(simulation);
            Assert.IsTrue(simulation.BuildSignal(line[5]).Ok);
            Assert.IsTrue(simulation.BuildSignal(line[5]).Ok);
            Assert.AreEqual(Side.West, simulation.Signals[line[5]].Facing);
            var train = Start(simulation, line[0].Offset(-1, 0), line[11]);
            // It has no way there, so it drives about, but never past the signal.
            for (int i = 0; i < 600; i++)
            {
                simulation.Step();
                if (train.GetCar(0, out var leg, out _)) Assert.Less(leg.Tile.X, line[5].X);
            }

            Assert.IsTrue(simulation.BuildSignal(line[5]).Ok);
            Assert.IsFalse(simulation.Signals[line[5]].OneWay);
            RunUntilAt(simulation, train, line[11]);
        }

        [Test]
        public void TwoPlatformsTakeTwoTrains()
        {
            var simulation = Rich();
            var corner = OpenBlock(simulation, 14, 2);
            var depot = corner;
            // A single line that splits in two before the station.
            Assert.IsTrue(simulation.BuildRailLine(Row(corner.Offset(1, 0), 13)).Ok);
            var branch = new List<TileCoord> { corner.Offset(4, 0), corner.Offset(5, 0), corner.Offset(5, 1) };
            branch.AddRange(Row(corner.Offset(6, 1), 8));
            Assert.IsTrue(simulation.BuildRailLine(branch).Ok);
            Assert.IsTrue(simulation.BuildDepot(depot).Ok);
            Assert.IsTrue(simulation.BuildRailStation(corner.Offset(11, 0), corner.Offset(13, 1)).Ok);
            Assert.AreEqual(1, simulation.RailStations.Count);
            var station = simulation.RailStations[0];
            Assert.AreEqual(3, station.PlatformLength(corner.Offset(11, 1)));
            Assert.IsTrue(simulation.BuildSignal(corner.Offset(3, 0)).Ok);

            var first = Start(simulation, depot, corner.Offset(11, 0));
            var second = Start(simulation, depot, corner.Offset(11, 0));
            for (int i = 0; i < 4000; i++)
            {
                simulation.Step();
                AssertApart(simulation);
            }
            Assert.AreEqual(corner.Offset(13, 0).X, Front(first).X);
            Assert.AreEqual(corner.Offset(13, 0).X, Front(second).X);
            Assert.AreNotEqual(Front(first).Y, Front(second).Y);
        }

        [Test]
        public void ATrainSentToTheDepotStopsThereAndCanBeSold()
        {
            var simulation = Rich();
            var line = Line(simulation);
            var train = Start(simulation, line[0].Offset(-1, 0), line[11], line[0]);
            RunUntilAt(simulation, train, line[11]);
            Assert.IsFalse(simulation.SellTrain(train).Ok);
            Assert.IsTrue(simulation.SendToDepot(train).Ok);
            Run(simulation, 60f);
            Assert.AreEqual(TrainState.InDepot, train.State);
            Assert.IsFalse(train.Started);
            double money = simulation.Company.Money;
            Assert.IsTrue(simulation.SellTrain(train).Ok);
            Assert.Greater(simulation.Company.Money, money);
            Assert.AreEqual(0, simulation.Trains.Count);
        }

        [Test]
        public void RoadTrafficIsHeldAtAClosedCrossing()
        {
            var simulation = Rich();
            var at = OpenBlock(simulation, 12, 3);
            var line = Row(at.Offset(1, 1), 11);
            var crossing = at.Offset(7, 1);
            for (int dy = 0; dy < 3; dy++) Assert.IsTrue(simulation.BuildRoad(at.Offset(7, dy)).Ok);
            Assert.IsTrue(simulation.BuildRailLine(line).Ok);
            Assert.IsTrue(simulation.BuildDepot(at.Offset(0, 1)).Ok);
            Assert.IsTrue(simulation.BuildRailStation(line[9], line[10]).Ok);
            Assert.IsFalse(simulation.CrossingClosed(crossing));

            var train = Start(simulation, at.Offset(0, 1), line[10]);
            bool closed = false;
            for (int i = 0; i < 1000; i++)
            {
                simulation.Step();
                closed |= simulation.CrossingClosed(crossing);
            }
            Assert.IsTrue(closed);
            Assert.IsFalse(simulation.CrossingClosed(crossing));
        }

        [Test]
        public void BusesWaitAtAClosedCrossing()
        {
            // A train out of the depot keeps this crossing closed however far off it is.
            var simulation = new Simulation(new GameSettings { startMoney = 1000000, crossingClosesTilesAhead = 100 });
            var at = OpenBlock(simulation, 9, 5);
            var line = Row(at.Offset(1, 2), 8);
            var crossing = at.Offset(5, 2);
            for (int dy = 0; dy < 5; dy++) Assert.IsTrue(simulation.BuildRoad(at.Offset(5, dy)).Ok);
            Assert.IsTrue(simulation.BuildRailLine(line).Ok);
            Assert.IsFalse(simulation.BuildTruckStop(crossing).Ok);
            Assert.IsTrue(simulation.BuildDepot(at.Offset(0, 2)).Ok);
            Assert.IsTrue(simulation.BuildRailStation(line[6], line[7]).Ok);
            Assert.IsTrue(simulation.BuildStop(at.Offset(5, 0)).Ok);
            Assert.IsTrue(simulation.BuildStop(at.Offset(5, 4)).Ok);
            Assert.IsTrue(simulation.BuildRoadDepot(at.Offset(4, 1)).Ok);

            Start(simulation, at.Offset(0, 2), line[7]);
            Assert.IsTrue(simulation.BuyBus(simulation.StopAt(at.Offset(5, 0)), simulation.StopAt(at.Offset(5, 4))).Ok);
            var bus = simulation.Buses[simulation.Buses.Count - 1];
            simulation.Step();
            Assert.IsTrue(simulation.CrossingClosed(crossing));
            Assert.IsTrue(bus.TileClosed(crossing), "The bus is told about the crossing.");

            // Hold it closed, to see the bus wait for as long as that lasts.
            bus.TileClosed = tile => tile.Equals(crossing);
            for (int i = 0; i < 1200; i++)
            {
                simulation.Step();
                bus.GetSegment(out var from, out var to, out var fraction);
                Assert.IsFalse(to.Equals(crossing) && fraction > 0.5f, "Drove onto a closed crossing.");
                Assert.AreNotEqual(crossing, from);
            }
            Assert.IsTrue(bus.Stopped);
        }

        [Test]
        public void DiagonalRoadDoesNotCrossTrack()
        {
            var simulation = Rich();
            var at = OpenBlock(simulation, 6, 6);
            Assert.IsTrue(simulation.BuildRailLine(Row(at.Offset(0, 2), 6)).Ok);
            // A diagonal road arriving at the track cannot go on to cross it.
            Assert.IsTrue(simulation.BuildRoad(at).Ok);
            Assert.IsTrue(simulation.BuildRoad(at.Offset(1, 1)).Ok);
            Assert.IsFalse(simulation.BuildRoad(at.Offset(2, 2)).Ok);
            Assert.AreEqual(TileType.Rail, simulation.Map[at.Offset(2, 2)]);
            // Nor can a straight crossing be given a diagonal road afterwards.
            Assert.IsTrue(simulation.BuildRoad(at.Offset(4, 2)).Ok);
            Assert.IsFalse(simulation.BuildRoad(at.Offset(5, 3)).Ok);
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
        }

        [Test]
        public void DiagonalTrackUsesCornerPiecesAndCarriesATrain()
        {
            var simulation = Rich();
            var at = OpenBlock(simulation, 7, 5).Offset(1, 0);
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
            Assert.IsTrue(simulation.BuildDepot(at.Offset(-1, 0)).Ok);
            Assert.IsTrue(simulation.BuildRailStation(path[path.Count - 1], path[path.Count - 1]).Ok);
            var train = Start(simulation, at.Offset(-1, 0), path[path.Count - 1]);
            RunUntilAt(simulation, train, path[path.Count - 1]);
        }

        [Test]
        public void TrainsCannotTurnNinetyDegrees()
        {
            var simulation = Rich();
            var at = OpenBlock(simulation, 5, 3).Offset(1, 0);
            var path = new List<TileCoord> { at, at.Offset(1, 0), at.Offset(2, 0), at.Offset(2, 1), at.Offset(1, 1), at.Offset(0, 1) };
            Assert.IsTrue(simulation.BuildRailLine(path).Ok);
            Assert.IsTrue(simulation.BuildDepot(at.Offset(-1, 0)).Ok);
            Assert.IsTrue(simulation.BuildRailStation(path[5], path[5]).Ok);
            var train = Start(simulation, at.Offset(-1, 0), path[5]);
            for (int i = 0; i < 600; i++)
            {
                simulation.Step();
                if (train.GetCar(0, out var leg, out _)) Assert.AreNotEqual(path[5], leg.Tile);
            }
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
            Assert.IsFalse(simulation.BuildRoad(at.Offset(1, 2)).Ok);
            Assert.IsFalse(simulation.BuildStop(road[1]).Ok);

            Assert.IsTrue(simulation.RemoveRoad(road[1]).Ok);
            Assert.AreEqual(TileType.Rail, simulation.Map[road[1]]);
            Assert.IsTrue(simulation.BuildRoad(road[1]).Ok);
            Assert.IsTrue(simulation.RemoveRail(road[1]).Ok);
            Assert.AreEqual(TileType.Road, simulation.Map[road[1]]);
        }

        [Test]
        public void RemovingAStationTakesItsTrack()
        {
            var simulation = Rich();
            var line = Line(simulation);
            Assert.IsTrue(simulation.RemoveRail(line[1]).Ok);
            Assert.IsNull(simulation.RailStationAt(line[0]));
            Assert.AreEqual(TileType.Grass, simulation.Map[line[0]]);
            Assert.AreEqual(TileType.Grass, simulation.Map[line[1]]);
        }

        [Test]
        public void AStopBesideAPlatformIsTheSameStation()
        {
            var simulation = Rich();
            var at = OpenBlock(simulation, 3, 2);
            Assert.IsTrue(simulation.BuildRailStation(at, at.Offset(2, 0)).Ok);
            Assert.IsTrue(simulation.BuildRoad(at.Offset(1, 1)).Ok);
            Assert.IsTrue(simulation.BuildStop(at.Offset(1, 1)).Ok);
            var stop = simulation.StopAt(at.Offset(1, 1));
            Assert.IsTrue(stop.SameStationAs(simulation.RailStationAt(at)));
            Assert.IsFalse(stop.SameStationAs(simulation.Stops[0]));
        }

        [Test]
        public void CostsFollowOpenTtdsLowSetting()
        {
            var simulation = Rich();
            var line = Row(OpenBlock(simulation, 11, 1).Offset(1, 0), 10);
            double money = simulation.Company.Money;
            void Costs(int amount, CommandResult result)
            {
                Assert.IsTrue(result.Ok, result.Error);
                Assert.AreEqual(money - amount, simulation.Company.Money, 0.001);
                money = simulation.Company.Money;
            }
            Costs(10 * (75 + 15), simulation.BuildRailLine(line));
            Costs(450 + 15, simulation.BuildDepot(line[0].Offset(-1, 0)));
            Costs(3 * 150 + 135, simulation.BuildRailStation(line[0], line[2]));
            Costs(49, simulation.BuildSignal(line[5]));
            Costs(7, simulation.RemoveRail(line[5]));
            Costs(-52, simulation.RemoveRail(line[9]));
        }

        [Test]
        public void PlatformsCanBeAsLongAsOpenTtdsStationSpread()
        {
            var simulation = Rich();
            var at = OpenBlock(simulation, 13, 1);
            double money = simulation.Company.Money;
            Assert.IsFalse(simulation.BuildRailStation(at, at.Offset(12, 0)).Ok);
            Assert.IsFalse(simulation.BuildRailStation(simulation.Stops[0].Tile, simulation.Stops[0].Tile).Ok);
            Assert.AreEqual(money, simulation.Company.Money);
            Assert.IsTrue(simulation.BuildRailStation(at, at.Offset(11, 0)).Ok);
            Assert.AreEqual(12, simulation.RailStationAt(at).PlatformLength(at));
        }
    }
}
