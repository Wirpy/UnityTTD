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

        /// <summary>A line two tiles below the road, long enough to reach from town to town.</summary>
        private static TileCoord[] Line(Simulation simulation)
        {
            var west = simulation.Towns[0].Centre;
            var east = simulation.Towns[1].Centre;
            int y = System.Math.Min(west.Y, east.Y) - 5;
            var line = new TileCoord[east.X - west.X + 1];
            for (int i = 0; i < line.Length; i++) line[i] = new TileCoord(west.X + i, y);
            return line;
        }

        private static Simulation WithLine(out TileCoord[] line, GameSettings settings = null)
        {
            var simulation = new Simulation(settings ?? new GameSettings { startMoney = 100000 });
            line = Line(simulation);
            foreach (var tile in line) Assert.IsTrue(simulation.BuildRail(tile).Ok, tile.ToString());
            return simulation;
        }

        private static void BuildStations(Simulation simulation, TileCoord a, TileCoord b)
        {
            Assert.IsTrue(simulation.BuildRailStation(a).Ok);
            Assert.IsTrue(simulation.BuildRailStation(b).Ok);
        }

        private static CommandResult Buy(Simulation simulation, TileCoord a, TileCoord b) =>
            simulation.BuyTrain(simulation.RailStationAt(a), simulation.RailStationAt(b));

        [Test]
        public void TrainCarriesPassengersAndEarnsMoney()
        {
            var simulation = WithLine(out var line);
            var end = line[line.Length - 1];
            BuildStations(simulation, line[0], end);
            Assert.Greater(simulation.RailStationAt(line[0]).Demand, 0f);
            Run(simulation, 60f);
            Assert.IsTrue(Buy(simulation, line[0], end).Ok);
            Assert.Greater(simulation.Trains[0].Passengers, 0);

            double before = simulation.Company.TotalEarned;
            Run(simulation, 60f);
            Assert.Greater(simulation.Company.TotalEarned, before);
        }

        [Test]
        public void TrainStaysOnItsTrack()
        {
            var simulation = WithLine(out var line);
            var end = line[line.Length - 1];
            BuildStations(simulation, line[0], end);
            Assert.IsTrue(Buy(simulation, line[0], end).Ok);
            bool reachedEnd = false;
            for (int i = 0; i < 2000; i++)
            {
                simulation.Step();
                for (int car = 0; car < Train.Cars; car++)
                {
                    simulation.Trains[0].GetCar(car, out var from, out var to, out var fraction);
                    Assert.AreEqual(TileType.Rail, simulation.Map[from]);
                    Assert.AreEqual(1, from.ManhattanDistance(to));
                    Assert.That(fraction, Is.InRange(0f, 1f));
                    reachedEnd |= to.Equals(end) && fraction > 0.999f;
                }
            }
            Assert.IsTrue(reachedEnd);
        }

        [Test]
        public void TwoTrainsCannotShareTrack()
        {
            var simulation = WithLine(out var line);
            var middle = line[line.Length / 2];
            var end = line[line.Length - 1];
            BuildStations(simulation, line[0], end);
            Assert.IsTrue(simulation.BuildRailStation(middle).Ok);
            Assert.IsTrue(Buy(simulation, line[0], middle).Ok);
            double money = simulation.Company.Money;
            Assert.IsFalse(Buy(simulation, middle, end).Ok);
            Assert.AreEqual(money, simulation.Company.Money);
            Assert.IsTrue(simulation.SellTrain().Ok);
            Assert.IsTrue(Buy(simulation, middle, end).Ok);
        }

        [Test]
        public void RemovingTakesTheStationFirstThenTheTrack()
        {
            var simulation = WithLine(out var line);
            var end = line[line.Length - 1];
            BuildStations(simulation, line[0], end);
            Assert.IsTrue(Buy(simulation, line[0], end).Ok);
            Assert.IsFalse(simulation.RemoveRail(line[0]).Ok);
            Assert.IsTrue(simulation.SellTrain().Ok);
            Assert.IsTrue(simulation.RemoveRail(line[0]).Ok);
            Assert.IsNull(simulation.RailStationAt(line[0]));
            Assert.AreEqual(TileType.Rail, simulation.Map[line[0]]);
            Assert.IsTrue(simulation.RemoveRail(line[0]).Ok);
            Assert.AreEqual(TileType.Grass, simulation.Map[line[0]]);
        }

        [Test]
        public void RefusedRailActionsCostNothing()
        {
            var simulation = WithLine(out var line);
            var end = line[line.Length - 1];
            BuildStations(simulation, line[0], end);
            Assert.IsTrue(simulation.RemoveRail(line[3]).Ok);
            double money = simulation.Company.Money;
            Assert.IsFalse(Buy(simulation, line[0], end).Ok);
            Assert.IsFalse(Buy(simulation, line[0], line[0]).Ok);
            Assert.IsFalse(simulation.BuildRail(line[0]).Ok);
            Assert.IsFalse(simulation.BuildRail(simulation.Stops[0].Tile).Ok);
            Assert.IsFalse(simulation.BuildRailStation(line[3]).Ok);
            Assert.IsFalse(simulation.BuildRailStation(line[0]).Ok);
            Assert.AreEqual(money, simulation.Company.Money);
        }

        [Test]
        public void StationsShareNearbyPassengersWithBusStops()
        {
            var simulation = new Simulation(new GameSettings { startMoney = 100000 });
            var stop = simulation.Stops[0];
            float before = stop.Demand;
            var centre = simulation.Towns[0].Centre;
            var open = default(TileCoord);
            for (int y = -4; y <= 4; y++)
            {
                for (int x = -4; x <= 4; x++)
                {
                    var tile = centre.Offset(x, y);
                    if (simulation.Map[tile] == TileType.Grass) open = tile;
                }
            }
            Assert.IsTrue(simulation.BuildRail(open).Ok);
            Assert.IsTrue(simulation.BuildRailStation(open).Ok);
            Assert.Less(stop.Demand, before);
        }
    }
}
