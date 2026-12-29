using NUnit.Framework;
using UnityTTD.Core;

namespace UnityTTD.Tests
{
    public class SimulationTests
    {
        private static void Run(Simulation simulation, float seconds)
        {
            for (int i = 0; i < (int)(seconds / Simulation.StepSeconds); i++) simulation.Step();
        }

        [Test]
        public void EverySeedGivesTwoTownsJoinedByRoad()
        {
            for (int seed = 0; seed < 200; seed++)
            {
                var simulation = new Simulation(new GameSettings { seed = seed });
                var path = PathFinder.Find(simulation.Map, simulation.Towns[0].Centre, simulation.Towns[1].Centre,
                    t => simulation.Map[t] == TileType.Road);
                Assert.IsNotNull(path, $"seed {seed}");
                Assert.AreEqual(24, simulation.Towns[0].Houses, $"seed {seed}");
            }
        }

        [Test]
        public void BusEarnsMoneyOverTime()
        {
            var simulation = new Simulation(new GameSettings());
            Run(simulation, 120f);
            // The fares have to beat the bus's own costs. One bus does not cover the interest on the starting loan.
            var year = simulation.Company.ThisYear;
            Assert.Greater(year[FinanceCategory.TransportIncome], -year[FinanceCategory.RunningCosts]);
        }

        [Test]
        public void BusStaysOnTheRoadAndWithinCapacity()
        {
            var simulation = new Simulation(new GameSettings());
            for (int i = 0; i < 5000; i++)
            {
                simulation.Step();
                simulation.Buses[0].GetSegment(out var from, out var to, out var fraction);
                // It may turn off to a depot to be serviced.
                Assert.That(simulation.Map[from], Is.EqualTo(TileType.Road).Or.EqualTo(TileType.RoadDepot));
                Assert.That(simulation.Map[to], Is.EqualTo(TileType.Road).Or.EqualTo(TileType.RoadDepot));
                Assert.AreEqual(1, from.ManhattanDistance(to));
                Assert.That(fraction, Is.InRange(0f, 1f));
                Assert.That(simulation.Buses[0].Passengers, Is.InRange(0, simulation.Buses[0].Type.capacity));
            }
        }

        [Test]
        public void SameSeedGivesSameResult()
        {
            var a = new Simulation(new GameSettings { seed = 7 });
            var b = new Simulation(new GameSettings { seed = 7 });
            Run(a, 300f);
            Run(b, 300f);
            Assert.AreEqual(a.Company.Money, b.Company.Money);
        }

        [Test]
        public void WaitingPassengersAreCapped()
        {
            var simulation = new Simulation(new GameSettings { passengersPerHousePerSecond = 100f });
            Run(simulation, 5f);
            foreach (var stop in simulation.Stops) Assert.LessOrEqual(stop.Waiting, simulation.Settings.maxWaitingPassengers);
        }

        /// <summary>Finds a straight run of open ground and returns its tiles.</summary>
        private static TileCoord[] OpenRow(Simulation simulation, int length)
        {
            for (int y = 0; y < simulation.Map.Height; y++)
            {
                for (int x = 0; x + length <= simulation.Map.Width; x++)
                {
                    var row = new TileCoord[length];
                    bool open = true;
                    for (int i = 0; i < length; i++)
                    {
                        row[i] = new TileCoord(x + i, y);
                        open &= simulation.Map[row[i]] == TileType.Grass;
                    }
                    if (open) return row;
                }
            }
            Assert.Fail("No open ground.");
            return null;
        }

        [Test]
        public void BuildingRoadStopsAndABusCostsMoney()
        {
            var simulation = new Simulation(new GameSettings());
            var row = OpenRow(simulation, 5);
            foreach (var tile in row) Assert.IsTrue(simulation.BuildRoad(tile).Ok);
            Assert.IsTrue(simulation.BuildStop(row[0]).Ok);
            Assert.IsTrue(simulation.BuildStop(row[4]).Ok);
            Assert.IsFalse(simulation.BuyBus(simulation.StopAt(row[0]), simulation.StopAt(row[4])).Ok, "No depot yet.");
            var spot = row[2].Offset(0, 1);
            if (simulation.Map[spot] != TileType.Grass) spot = row[2].Offset(0, -1);
            Assert.IsTrue(simulation.BuildRoadDepot(spot).Ok);
            Assert.IsTrue(simulation.BuyBus(simulation.StopAt(row[0]), simulation.StopAt(row[4])).Ok);
            Assert.AreEqual(2, simulation.Buses.Count);
            Assert.AreEqual(100000 - 5 * (142 + 15) - 2 * 150 - (375 + 15) - 4921, simulation.Company.Money);
        }

        [Test]
        public void RefusedActionsCostNothing()
        {
            var simulation = new Simulation(new GameSettings());
            var stop = simulation.Stops[0];
            Assert.IsFalse(simulation.BuildRoad(stop.Tile).Ok);
            Assert.IsFalse(simulation.BuildRoad(new TileCoord(-1, 0)).Ok);
            Assert.IsFalse(simulation.RemoveRoad(stop.Tile).Ok);
            Assert.IsFalse(simulation.BuildStop(stop.Tile).Ok);
            Assert.IsFalse(simulation.BuyBus(stop, stop).Ok);
            var row = OpenRow(simulation, 1);
            Assert.IsFalse(simulation.BuildStop(row[0]).Ok);
            Assert.AreEqual(100000, simulation.Company.Money);

            var poor = new Simulation(new GameSettings { startMoney = 10 });
            Assert.IsFalse(poor.BuildRoad(OpenRow(poor, 1)[0]).Ok);
            Assert.AreEqual(10, poor.Company.Money);
        }

        [Test]
        public void RoadUnderABusCannotBeRemoved()
        {
            var simulation = new Simulation(new GameSettings());
            // The bus stands at the end of its last stretch, on a stop; take the road behind it.
            simulation.Buses[0].GetSegment(out var next, out _, out _);
            Assert.IsFalse(simulation.RemoveRoad(next).Ok);
            Assert.IsTrue(simulation.SellBus().Ok);
            Run(simulation, 120f);
            Assert.AreEqual(0, simulation.Buses.Count);
            Assert.IsTrue(simulation.RemoveRoad(next).Ok);
        }

        [Test]
        public void NobodyQueuesUntilABusHasCalled()
        {
            var simulation = new Simulation(new GameSettings());
            var far = simulation.Stops[1];
            Run(simulation, 10f);
            Assert.IsFalse(far.Served);
            Assert.AreEqual(0, far.Waiting);
            Run(simulation, 120f);
            Assert.IsTrue(far.Served);
        }

        [Test]
        public void StopsNeedStraightRoad()
        {
            var simulation = new Simulation(new GameSettings());
            var row = OpenRow(simulation, 3);
            foreach (var tile in row) Assert.IsTrue(simulation.BuildRoad(tile).Ok);
            Assert.IsTrue(simulation.BuildStop(row[1]).Ok);
            Assert.IsFalse(simulation.BuildRoad(row[1].Offset(0, 1)).Ok);
            Assert.IsFalse(simulation.BuildStop(simulation.Towns[0].Centre).Ok);
        }

        [Test]
        public void SlowDeliveriesPayLess()
        {
            var settings = new GameSettings();
            float fast = Fares.ForPassengers(31, 30, 0f, settings);
            Assert.That(fast, Is.EqualTo(31 * 30 * 255 * 3185f / 2097152f).Within(0.01f));
            Assert.Less(Fares.ForPassengers(31, 30, 60f, settings), fast);
            Assert.That(Fares.ForPassengers(31, 30, 100000f, settings), Is.GreaterThan(0f).And.LessThan(fast * 31f / 255f));
        }

        [Test]
        public void PeopleGiveUpOnlyAtPoorStops()
        {
            Assert.AreEqual(0f, StationRating.GivingUp(175, 500));
            Assert.Greater(StationRating.GivingUp(100, 50), 0f);
            Assert.Greater(StationRating.GivingUp(40, 500), StationRating.GivingUp(100, 500));
            Assert.LessOrEqual(StationRating.GivingUp(0, 1), 1f);
        }

        [Test]
        public void FasterVehiclesRaiseTheRating()
        {
            // An old vehicle, so that without speed the target sits just below the current rating.
            int slow = StationRating.Next(175, 0, 100, 5);
            int fast = StationRating.Next(175, 0, 100, 5, 255);
            Assert.Greater(fast, slow);
        }

        [Test]
        public void RatingMovesSlowly()
        {
            Assert.AreEqual(177, StationRating.Next(175, 0, 0, 0));
            Assert.AreEqual(173, StationRating.Next(175, 100, 2000, 5));
        }

        /// <summary>Lays a diagonal stretch across open ground and returns its tiles.</summary>
        private static TileCoord[] BuildDiagonal(Simulation simulation, int length)
        {
            for (int y = 1; y + length < simulation.Map.Height - 1; y++)
            {
                for (int x = 1; x + length < simulation.Map.Width - 1; x++)
                {
                    bool open = true;
                    for (int j = -1; j <= length; j++)
                    {
                        for (int i = -1; i <= length; i++) open &= simulation.Map[new TileCoord(x + i, y + j)] == TileType.Grass;
                    }
                    if (!open) continue;

                    var tiles = new TileCoord[length];
                    for (int i = 0; i < length; i++)
                    {
                        tiles[i] = new TileCoord(x + i, y + i);
                        Assert.IsTrue(simulation.BuildRoad(tiles[i]).Ok);
                    }
                    return tiles;
                }
            }
            Assert.Fail("No open ground.");
            return null;
        }

        [Test]
        public void DiagonalRoadTakesStopsAndBuses()
        {
            var simulation = new Simulation(new GameSettings());
            var road = BuildDiagonal(simulation, 4);
            Assert.IsTrue(simulation.BuildStop(road[0]).Ok);
            Assert.IsTrue(simulation.BuildStop(road[2]).Ok);
            bool depot = false;
            foreach (var side in simulation.Map.Neighbours(road[3])) depot = depot || simulation.BuildRoadDepot(side).Ok;
            Assert.IsTrue(depot);
            Assert.IsTrue(simulation.BuyBus(simulation.StopAt(road[0]), simulation.StopAt(road[2])).Ok);

            var bus = simulation.Buses[1];
            for (int i = 0; i < 1000; i++)
            {
                simulation.Step();
                bus.GetSegment(out var from, out var to, out _);
                // Skip the short drive out of the depot.
                if (simulation.Map[from] == TileType.RoadDepot || simulation.Map[to] == TileType.RoadDepot) continue;
                if (from.Equals(road[3]) || to.Equals(road[3])) continue;
                Assert.AreEqual(1, System.Math.Abs(from.X - to.X));
                Assert.AreEqual(1, System.Math.Abs(from.Y - to.Y));
            }
        }

        [Test]
        public void AStopRefusesABendBesideIt()
        {
            var simulation = new Simulation(new GameSettings());
            var road = BuildDiagonal(simulation, 3);
            Assert.IsTrue(simulation.BuildStop(road[1]).Ok);
            Assert.IsFalse(simulation.BuildRoad(road[1].Offset(1, 0)).Ok);
        }

        [Test]
        public void OrdinaryBendsDoNotCutTheCorner()
        {
            var simulation = new Simulation(new GameSettings());
            var centre = simulation.Towns[0].Centre;
            foreach (var next in simulation.Map.RoadLinks(centre.Offset(1, 0)))
            {
                Assert.AreNotEqual(centre.Offset(0, 1), next);
            }
        }
    }
}
