using System.IO;
using System.Linq;
using System.Text.Json;
using NUnit.Framework;
using UnityTTD.Core;

namespace UnityTTD.Tests
{
    /// <summary>Computer companies playing with the game's own industries.</summary>
    public class RivalShippedTests
    {
        private static Simulation Play(GameSettings settings, int years)
        {
            var path = Path.Combine(TestContext.CurrentContext.TestDirectory, "content.json");
            var content = JsonSerializer.Deserialize<Content>(File.ReadAllText(path), new JsonSerializerOptions { IncludeFields = true });
            var simulation = new Simulation(settings, content);
            int steps = (int)(years * 365 * settings.daySeconds / Simulation.StepSeconds);
            for (int i = 0; i < steps; i++) simulation.Step();
            return simulation;
        }

        [Test]
        public void SeveralTrainsShareASignalledLineWithoutGettingStuck()
        {
            var simulation = Play(new GameSettings { seed = 3, rivals = 1, startYear = 1980, vehicleBreakdowns = 0 }, 4);
            var lines = simulation.Trains.GroupBy(t => t.Depot).ToList();
            Assert.IsNotEmpty(simulation.Signals);
            Assert.That(lines.Max(l => l.Count()), Is.GreaterThan(1), "A busy line should get a second train.");
            var before = simulation.Companies[1].Years.Sum(y => y[FinanceCategory.TransportIncome]);
            Assert.IsFalse(simulation.Trains.Any(t => t.State == TrainState.Crashed));
            Assert.That(before, Is.GreaterThan(50000));
            foreach (var train in lines.Where(l => l.Count() > 1).SelectMany(l => l))
            {
                Assert.That(train.ProfitLastYear + train.ProfitThisYear, Is.GreaterThan(0), "Every train on a shared line should be getting through.");
            }
        }

        [Test]
        public void RivalsBridgeWithTrackThatBendsAndClimbsWhereStraightSpansWillNot()
        {
            foreach (int seed in new[] { 2, 8 })
            {
                var settings = new GameSettings { seed = seed, rivals = 1, startYear = 1980, mapSize = 64, hillHeight = 4, seaCoasts = 1, rivers = 2, vehicleBreakdowns = 0 };
                var simulation = Play(settings, 3);
                var rival = simulation.Companies[1];
                var raised = simulation.Map.FreeTracks.Where(simulation.Map.IsRaised).ToList();
                Assert.IsNotEmpty(raised, $"Seed {seed} should have a shaped bridge.");
                Assert.IsTrue(raised.All(f => f.Owner == rival.Id));
                Assert.IsTrue(simulation.Trains.All(t => t.State != TrainState.Crashed && t.ProfitThisYear + t.ProfitLastYear > 0),
                    $"Seed {seed}: every train should be getting through.");

                var loaded = SaveGame.Read(SaveGame.Write(simulation));
                Assert.AreEqual(StateHash.Of(simulation), StateHash.Of(loaded));
            }
        }

        [Test]
        public void RivalsUseShipsAndAircraftAsWellAsRailAndRoad()
        {
            int ships = 0, planes = 0, trains = 0, trucks = 0, carriages = 0;
            for (int seed = 1; seed <= 12; seed++)
            {
                var settings = new GameSettings { seed = seed, rivals = 1, startYear = 1980, mapSize = seed <= 4 ? 128 : 64, hillHeight = seed % 2 * 4, seaCoasts = 3, rivers = 1 };
                var simulation = Play(settings, 4);
                ships += simulation.Ships.Count;
                planes += simulation.Aircraft.Count;
                trains += simulation.Trains.Count;
                trucks += simulation.Trucks.Count;
                carriages += simulation.Trains.Sum(t => t.PassengerCarriages);
            }
            TestContext.WriteLine($"ships {ships} planes {planes} trains {trains} trucks {trucks} carriages {carriages}");
            Assert.That(ships, Is.GreaterThan(0));
            Assert.That(planes, Is.GreaterThan(0));
            Assert.That(trains, Is.GreaterThan(0));
            Assert.That(trucks, Is.GreaterThan(0));
        }
    }
}
