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
            Assert.Greater(simulation.Company.TotalEarned, simulation.Company.TotalSpent);
            Assert.Greater(simulation.Company.Money, simulation.Settings.startMoney);
        }

        [Test]
        public void BusStaysOnTheRoadAndWithinCapacity()
        {
            var simulation = new Simulation(new GameSettings());
            for (int i = 0; i < 5000; i++)
            {
                simulation.Step();
                simulation.Bus.GetSegment(out var from, out var to, out var fraction);
                Assert.AreEqual(TileType.Road, simulation.Map[from]);
                Assert.AreEqual(TileType.Road, simulation.Map[to]);
                Assert.AreEqual(1, from.ManhattanDistance(to));
                Assert.That(fraction, Is.InRange(0f, 1f));
                Assert.That(simulation.Bus.Passengers, Is.InRange(0, simulation.Settings.busCapacity));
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
    }
}
