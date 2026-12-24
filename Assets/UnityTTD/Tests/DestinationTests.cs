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
        private static Simulation Chain(string destinations, out BusStop west, out BusStop middle, out BusStop east)
        {
            var simulation = new Simulation(new GameSettings { destinations = destinations, startMoney = 1000000, mapSize = 64 });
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
            var simulation = Chain("passengers", out var west, out var middle, out _);
            Assert.Greater(MostAtMiddle(simulation, middle), 0);
            Assert.Greater(simulation.Company.ThisYear[FinanceCategory.TransportIncome] + simulation.Company.TotalEarned, 0);
        }

        [Test]
        public void WithoutDestinationsNobodyWaitsToChange()
        {
            var simulation = Chain("off", out _, out var middle, out _);
            Assert.AreEqual(0, MostAtMiddle(simulation, middle));
        }

        [Test]
        public void ALoadedGameWithDestinationsCarriesOnTheSame()
        {
            var original = Chain("everything", out _, out var middle, out _);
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
