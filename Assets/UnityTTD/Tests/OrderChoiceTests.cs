using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityTTD.Core;

namespace UnityTTD.Tests
{
    /// <summary>Moving orders and what an order can ask for beyond loading.</summary>
    public class OrderChoiceTests
    {
        private static Simulation Rich() =>
            new Simulation(new GameSettings { startMoney = 50000000, vehicleBreakdowns = 0 }, CargoTests.TestContent());

        private static void Run(Simulation simulation, float seconds)
        {
            // Rounded, because the Unity editor's runtime would else come out one step short.
            for (int i = 0; i < (int)System.Math.Round(seconds / Simulation.StepSeconds); i++) simulation.Step();
        }

        /// <summary>Steps until something is true, for at most this long.</summary>
        private static bool Until(Simulation simulation, float seconds, System.Func<bool> done)
        {
            for (int i = 0; i < (int)(seconds / Simulation.StepSeconds); i++)
            {
                simulation.Step();
                if (done()) return true;
            }
            return false;
        }

        /// <summary>A depot and a straight line with four-tile platforms at both ends and, if asked, the middle.</summary>
        private static List<TileCoord> Line(Simulation simulation, bool middle = false)
        {
            const int length = 24;
            TileCoord? start = null;
            var map = simulation.Map;
            for (int y = 0; y < map.Height && !start.HasValue; y++)
            {
                for (int x = 1; x + length < map.Width && !start.HasValue; x++)
                {
                    if (Enumerable.Range(-1, length + 1).All(dx => map[new TileCoord(x + dx, y)] == TileType.Grass && map.IsFlat(new TileCoord(x + dx, y))))
                        start = new TileCoord(x, y);
                }
            }
            Assert.IsTrue(start.HasValue, "no open ground");
            var line = Enumerable.Range(0, length).Select(i => start.Value.Offset(i, 0)).ToList();
            Assert.IsTrue(simulation.BuildRailLine(line).Ok);
            Assert.IsTrue(simulation.BuildDepot(line[0].Offset(-1, 0)).Ok);
            Assert.IsTrue(simulation.BuildRailStation(line[0], line[3]).Ok);
            Assert.IsTrue(simulation.BuildRailStation(line[20], line[23]).Ok);
            if (middle) Assert.IsTrue(simulation.BuildRailStation(line[10], line[13]).Ok);
            return line;
        }

        private static Train Train(Simulation simulation, List<TileCoord> line, params string[] wagons)
        {
            var bought = simulation.BuyTrain(line[0].Offset(-1, 0), simulation.Settings.engines[0], wagons);
            Assert.IsTrue(bought.Ok, bought.Error);
            var train = simulation.Trains[simulation.Trains.Count - 1];
            Assert.IsTrue(simulation.AddOrder(train, line[23]).Ok);
            Assert.IsTrue(simulation.AddOrder(train, line[0]).Ok);
            return train;
        }

        [Test]
        public void MovingAnOrderKeepsEveryVehicleAndJumpOnTheirOwnOrder()
        {
            var simulation = Rich();
            var bus = simulation.Buses[0];
            var west = bus.Orders.All[0].Tile;
            var east = bus.Orders.All[1].Tile;
            Assert.IsTrue(simulation.AddOrder(bus, west).Ok);
            Assert.IsTrue(simulation.AddConditionalOrder(bus).Ok);
            Assert.IsTrue(simulation.SetOrderCondition(bus, 3, ConditionVariable.Always, Comparator.Equal, 0, 1).Ok);
            Assert.IsTrue(simulation.CloneVehicle(bus, share: true).Ok);
            var other = simulation.Buses[1];
            bus.Orders.SkipTo(1);
            other.Orders.SkipTo(2);

            var moved = simulation.Execute(new MoveOrderCommand(bus.Id, 1, 0));
            Assert.IsTrue(moved.Ok, moved.Error);
            Assert.AreEqual(east, bus.Orders.All[0].Tile);
            Assert.AreEqual(0, bus.Orders.Index);
            Assert.AreEqual(2, other.Orders.Index);
            Assert.AreEqual(0, bus.Orders.All[3].JumpTo, "the jump follows the order it pointed at");

            Assert.IsTrue(simulation.Execute(new InsertOrderCommand(bus.Id, 0, west)).Ok);
            Assert.AreEqual(5, other.Orders.All.Count);
            Assert.AreEqual(west, bus.Orders.All[0].Tile);
            Assert.AreEqual(1, bus.Orders.Index);
            Assert.AreEqual(3, other.Orders.Index);
            Assert.AreEqual(1, bus.Orders.All[4].JumpTo);
            Assert.IsFalse(simulation.Execute(new MoveOrderCommand(bus.Id, 0, 9)).Ok);
        }

        [Test]
        public void FullLoadOfAnyCargoLeavesWhenOneKindIsFull()
        {
            foreach (var choice in new[] { LoadChoice.Full, LoadChoice.FullAny })
            {
                var simulation = Rich();
                var line = Line(simulation);
                var train = Train(simulation, line, "coal", "goods");
                Assert.IsTrue(simulation.SetOrderLoad(train, 0, choice).Ok);
                var station = simulation.RailStationAt(line[23]);
                station.Cargo.Receive("coal", new CargoPacket(500, line[0], 0f));
                Assert.IsTrue(simulation.StartStopTrain(train).Ok);
                Assert.AreEqual(choice == LoadChoice.FullAny, Until(simulation, 90f, () => train.Orders.Index == 1), choice.ToString());
            }
        }

        [Test]
        public void ATrainStopsWhereItsOrderSaysAlongThePlatform()
        {
            var fronts = new List<int>();
            foreach (var stopAt in new[] { PlatformStop.NearEnd, PlatformStop.Middle, PlatformStop.FarEnd })
            {
                var simulation = Rich();
                var line = Line(simulation);
                var train = Train(simulation, line, "", "");
                train.Orders.All[0].FullLoad = true;
                Assert.IsTrue(simulation.SetOrderStopAt(train, 0, stopAt).Ok);
                Assert.IsTrue(simulation.StartStopTrain(train).Ok);
                Assert.IsTrue(Until(simulation, 90f, () => train.State == TrainState.Loading), stopAt.ToString());
                Assert.IsTrue(train.GetCar(0, out var leg, out _));
                fronts.Add(leg.Tile.X - line[0].X);
            }
            Assert.That(fronts, Is.Ordered.Ascending);
            Assert.AreEqual(23, fronts[2]);
            Assert.Less(fronts[0], 22);
        }

        [Test]
        public void ATrainCallsOnTheWayOnlyWhenItsOrderSays()
        {
            foreach (bool calls in new[] { false, true })
            {
                var simulation = Rich();
                var line = Line(simulation, middle: true);
                var train = Train(simulation, line, "", "");
                Assert.IsTrue(simulation.SetOrderCallsOnTheWay(train, 0, calls).Ok);
                Assert.IsTrue(simulation.StartStopTrain(train).Ok);
                int stopsInTheMiddle = 0;
                bool was = false;
                Assert.IsTrue(Until(simulation, 120f, () =>
                {
                    bool middle = train.State == TrainState.Loading && train.GetCar(0, out var leg, out _)
                        && leg.Tile.X - line[0].X >= 10 && leg.Tile.X - line[0].X <= 13;
                    if (middle && !was) stopsInTheMiddle++;
                    was = middle;
                    return train.Orders.Index == 1;
                }));
                Assert.AreEqual(calls ? 1 : 0, stopsInTheMiddle);
            }
        }

        [Test]
        public void ABusCallsAtStopsOnTheWay()
        {
            var simulation = Rich();
            var bus = simulation.Buses[0];
            var first = bus.Orders.All[0].Tile;
            var second = bus.Orders.All[1].Tile;
            var road = PathFinder.FindRoad(simulation.Map, first, second);
            var between = road.Skip(2).Take(road.Count - 4).First(t => simulation.BuildStop(t).Ok);
            for (int i = 0; i < 2; i++) Assert.IsTrue(simulation.SetOrderCallsOnTheWay(bus, i, true).Ok);
            Assert.IsTrue(Until(simulation, 120f, () =>
            {
                bus.GetSegment(out var from, out var to, out var fraction);
                return bus.AtStop && (fraction < 0.5f ? from : to).Equals(between);
            }));
            // And goes on to where it was heading.
            var heading = bus.Orders.Current.Tile;
            var loaded = SaveGame.Read(SaveGame.Write(simulation));
            SaveTests.AssertSame(simulation, loaded);
            Assert.IsTrue(Until(simulation, 120f, () => !bus.Orders.Current.Tile.Equals(heading)));
        }

        [Test]
        public void ALoadedGameKeepsTheDepotPickedUnderSharedOrders()
        {
            var simulation = Rich();
            var bus = simulation.Buses[0];
            Assert.IsTrue(simulation.Execute(new AddNearestDepotOrderCommand(bus.Id)).Ok);
            Assert.IsTrue(simulation.Execute(new CloneVehicleCommand(bus, share: true)).Ok);
            var second = simulation.Buses[1];
            simulation.SkipToOrder(second, 2);
            // The depot is picked as it sets out.
            Assert.IsTrue(Until(simulation, 10f, () => !second.Orders.Current.Tile.Equals(second.Orders.All[2].Tile)));
            var loaded = SaveGame.Read(SaveGame.Write(simulation));
            SaveTests.AssertSame(simulation, loaded);
        }

        [Test]
        public void ABusAndATrainGoToTheNearestDepot()
        {
            var simulation = Rich();
            var bus = simulation.Buses[0];
            Assert.IsTrue(simulation.Execute(new AddNearestDepotOrderCommand(bus.Id)).Ok);
            Assert.IsTrue(simulation.SetOrderDepot(bus, 2, DepotChoice.Stop).Ok);
            simulation.SkipToOrder(bus, 2);
            Assert.IsTrue(Until(simulation, 200f, () => bus.Parked));

            var line = Line(simulation);
            var train = Train(simulation, line, "");
            Assert.IsTrue(simulation.RemoveOrder(train, 1).Ok);
            Assert.IsTrue(simulation.AddNearestDepotOrder(train).Ok);
            Assert.IsTrue(simulation.SetOrderDepot(train, 1, DepotChoice.Stop).Ok);
            Assert.IsTrue(simulation.StartStopTrain(train).Ok);
            Assert.IsTrue(Until(simulation, 200f, () => train.Orders.Index == 1));
            SaveTests.AssertSame(simulation, SaveGame.Read(SaveGame.Write(simulation)));
            Assert.IsTrue(Until(simulation, 200f, () => train.State == TrainState.InDepot && !train.Started));
        }

        [Test]
        public void WagonsAndTrucksAreRefittedAtAStation()
        {
            var simulation = Rich();
            var line = Line(simulation);
            var train = Train(simulation, line, "coal", "");
            Assert.IsTrue(simulation.SetOrderRefit(train, 0, Order.AnyCargo).Ok);
            Assert.IsFalse(simulation.SetOrderRefit(train, 0, "cheese").Ok);
            Assert.IsFalse(simulation.SetOrderRefit(simulation.Buses[0], 0, "coal").Ok);
            simulation.RailStationAt(line[23]).Cargo.Receive("goods", new CargoPacket(500, line[0], 0f));
            Assert.IsTrue(simulation.StartStopTrain(train).Ok);
            Assert.IsTrue(Until(simulation, 120f, () => train.Orders.Index == 1));
            Assert.AreEqual("goods", train.Wagons[0].CargoId);
            Assert.Greater(train.Wagons[0].Load, 0);
            Assert.IsTrue(train.Wagons[1].IsCarriage);

            var (from, to) = CargoTests.Connect(simulation, CargoTests.Named(simulation, "mine"), CargoTests.Named(simulation, "plant"));
            Assert.IsTrue(simulation.BuyTruck(from, to).Ok);
            var truck = simulation.Trucks[0];
            Assert.IsTrue(simulation.SetOrderRefit(truck, 0, "goods").Ok);
            Assert.IsTrue(Until(simulation, 200f, () => truck.CargoId == "goods"));
        }

        [Test]
        public void ConditionsLookAtTopSpeedLifeLeftAndBestReliability()
        {
            var simulation = Rich();
            var bus = simulation.Buses[0];
            Assert.IsTrue(simulation.AddConditionalOrder(bus).Ok);
            foreach (var (variable, value) in new[]
            {
                (ConditionVariable.MaxSpeed, (int)System.Math.Round(bus.Type.tilesPerSecond * 56f)),
                (ConditionVariable.RemainingLifetime, simulation.Settings.roadVehicleLifeYears),
                (ConditionVariable.MaxReliability, 80),
            })
            {
                Assert.IsTrue(simulation.SetOrderCondition(bus, 2, variable, Comparator.Equal, value, 1).Ok);
                Assert.IsTrue(simulation.SkipToOrder(bus, 2).Ok);
                bus.Orders.Resolve(o => (bool)typeof(Simulation).GetMethod("Holds", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                    .Invoke(simulation, new object[] { o, bus }));
                Assert.AreEqual(1, bus.Orders.Index, variable.ToString());
            }
        }

        [Test]
        public void ATimetableCanLimitSpeedAndStartLater()
        {
            var times = new List<int>();
            foreach (int limit in new[] { 0, 28 })
            {
                var simulation = Rich();
                var line = Line(simulation);
                var train = Train(simulation, line, "");
                Assert.IsTrue(simulation.SetOrderSpeedLimit(train, 0, limit).Ok);
                Assert.IsTrue(simulation.StartStopTrain(train).Ok);
                int steps = 0;
                Assert.IsTrue(Until(simulation, 300f, () => { steps++; return train.State == TrainState.Loading; }));
                times.Add(steps);
            }
            Assert.Greater(times[1], times[0] * 3 / 2);

            var game = Rich();
            var rails = Line(game);
            var waiting = Train(game, rails, "");
            Assert.IsTrue(game.SetTimetableStart(waiting, 60).Ok);
            Assert.IsTrue(game.StartStopTrain(waiting).Ok);
            Run(game, 50f * game.Settings.daySeconds);
            Assert.AreEqual(0, waiting.Orders.Index, "it waits for its start date");
            Assert.AreEqual(10, waiting.Orders.StartsInDays);
            SaveTests.AssertSame(game, SaveGame.Read(SaveGame.Write(game)));
            Assert.IsTrue(Until(game, 30f * game.Settings.daySeconds, () => waiting.Orders.Index == 1));
            Assert.IsNull(waiting.Orders.StartsInDays);
        }
    }
}
