using System;
using System.Linq;
using NUnit.Framework;
using UnityTTD.Core;

namespace UnityTTD.Tests
{
    public class DestinationTests
    {
        /// <summary>
        /// The two towns' stops with one in open country between them, a bus on each half and
        /// none going the whole way.
        /// </summary>
        private static Simulation Chain(bool destinations, out BusStop west, out BusStop middle, out BusStop east)
        {
            var simulation = new Simulation(new GameSettings { passengerDestinations = destinations, cargoDestinations = destinations, startMoney = 1000000, mapSize = 64 });
            var a = west = simulation.Stops[0];
            var c = east = simulation.Stops[1];
            var road = PathFinder.Find(simulation.Map, a.Tile, c.Tile, t => simulation.Map[t] == TileType.Road);
            middle = null;
            foreach (var tile in road.OrderBy(t => Math.Abs(t.ManhattanDistance(a.Tile) - t.ManhattanDistance(c.Tile))))
            {
                if (simulation.BuildStop(tile).Ok)
                {
                    middle = simulation.StopAt(tile);
                    break;
                }
            }
            Assert.IsNotNull(middle);
            // The bus the game starts with is turned round at the middle stop.
            var first = simulation.Buses[0];
            Assert.IsTrue(simulation.AddOrder(first, middle.Tile).Ok);
            Assert.IsTrue(simulation.RemoveOrder(first, 1).Ok);
            Assert.IsTrue(simulation.BuyBus(middle, east).Ok);
            return simulation;
        }

        /// <summary>The most people ever waiting at the middle stop, which no house is near.</summary>
        private static int MostAtMiddle(Simulation simulation, BusStop middle)
        {
            int most = 0;
            for (int i = 0; i < (int)(600f / Simulation.StepSeconds); i++)
            {
                simulation.Step();
                most = Math.Max(most, middle.Waiting);
            }
            return most;
        }

        [Test]
        public void PeopleChangeBusesToReachTheOtherTown()
        {
            var simulation = Chain(true, out var west, out var middle, out _);
            Assert.Greater(MostAtMiddle(simulation, middle), 0);
            Assert.Greater(simulation.Company.ThisYear[FinanceCategory.TransportIncome] + simulation.Company.TotalEarned, 0);
        }

        [Test]
        public void WithoutDestinationsNobodyWaitsToChange()
        {
            var simulation = Chain(false, out _, out var middle, out _);
            Assert.AreEqual(0, MostAtMiddle(simulation, middle));
        }

        [Test]
        public void TheStationSaysWhereThoseWaitingAreGoing()
        {
            var simulation = Chain(true, out var west, out var middle, out var east);
            bool named = false;
            for (int i = 0; i < (int)(600f / Simulation.StepSeconds) && !named; i++)
            {
                simulation.Step();
                named = simulation.PassengersBoundFor(west).Any(b => b.Place == simulation.StationName(east));
            }
            Assert.IsTrue(named);
        }

        /// <summary>A stop with two places to go, one of which gets far more buses.</summary>
        [Test]
        public void MorePeoplePickTheWayWithMoreRoom()
        {
            var simulation = Chain(true, out var west, out var middle, out var east);
            float Share()
            {
                simulation.Step();
                var draws = simulation.Destinations(Delivery.Passengers, middle.Tile);
                return draws.Find(d => d.Key.Equals(east.Tile)).Value / draws.Find(d => d.Key.Equals(west.Tile)).Value;
            }
            float before = Share();
            for (int i = 0; i < 3; i++) Assert.IsTrue(simulation.BuyBus(middle, east).Ok);
            Assert.Greater(Share(), before * 1.5f);
        }

        [Test]
        public void AJoinedStationKeepsItsDestinationsOverTheDay()
        {
            var simulation = new Simulation(new GameSettings { cargoDestinations = true, startMoney = 1000000 }, CargoTests.TestContent());
            var (from, to) = CargoTests.Connect(simulation, CargoTests.Named(simulation, "mine"), CargoTests.Named(simulation, "plant"));
            Assert.IsTrue(simulation.Map.Neighbours(from.Tile).Any(next => simulation.BuildTruckStop(next).Ok));
            var added = simulation.TruckStops[simulation.TruckStops.Count - 1];
            Assert.IsTrue(added.Cargo.SameStationAs(from.Cargo));
            Assert.IsTrue(simulation.BuyTruck(from, to).Ok);

            bool waiting = false;
            for (int i = 0; i < 40000; i++)
            {
                simulation.Step();
                if (simulation.CargoBoundFor(from.Cargo, "coal").Count > 0) waiting = true;
                else Assert.IsFalse(waiting && from.Cargo.Waiting("coal") > 0, "Those waiting forgot where they were going.");
            }
            Assert.IsTrue(waiting);
        }

        [Test]
        public void MailHasItsOwnSetting()
        {
            var simulation = new Simulation(new GameSettings { mailDestinations = true });
            Assert.IsTrue(simulation.HasDestinations("mail"));
            Assert.IsFalse(simulation.HasDestinations("coal"));
            Assert.IsFalse(simulation.HasDestinations(Delivery.Passengers));
        }

        [Test]
        public void ALoadedGameWithDestinationsCarriesOnTheSame()
        {
            var original = Chain(true, out _, out var middle, out _);
            MostAtMiddle(original, middle);
            var loaded = SaveGame.Read(SaveGame.Write(original));
            SaveTests.AssertSame(original, loaded);
            for (int i = 0; i < 20000; i++)
            {
                original.Step();
                loaded.Step();
            }
            SaveTests.AssertSame(original, loaded);
        }
    }
}
