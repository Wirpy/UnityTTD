using System.Linq;
using NUnit.Framework;
using UnityTTD.Core;

namespace UnityTTD.Tests
{
    public class GoalTests
    {
        private static void Run(Simulation simulation, int days)
        {
            int steps = (int)(days * simulation.Settings.daySeconds / Simulation.StepSeconds);
            for (int i = 0; i < steps; i++) simulation.Step();
        }

        [Test]
        public void GoalsAreMetOrMissedAndSaved()
        {
            var settings = new GameSettings
            {
                daySeconds = 0.05f,
                goals = new[]
                {
                    new Goal { kind = Goal.Stations, target = 2 },
                    new Goal { kind = Goal.Money, target = 10000000, beforeYear = 1951 },
                    new Goal { kind = Goal.Houses, target = 100000 },
                },
            };
            var simulation = new Simulation(settings);
            Run(simulation, 40);
            Assert.AreEqual(GoalState.Met, simulation.GoalStateOf(0));
            Assert.AreEqual(GoalState.Open, simulation.GoalStateOf(1));
            Run(simulation, 400);
            Assert.AreEqual(GoalState.Missed, simulation.GoalStateOf(1));
            Assert.AreEqual(GoalState.Open, simulation.GoalStateOf(2));
            Assert.AreEqual(1, simulation.Cargo.News.Count(n => n.StartsWith("Goal met")));

            var loaded = SaveGame.Read(SaveGame.Write(simulation));
            Assert.AreEqual(GoalState.Met, loaded.GoalStateOf(0));
            Assert.AreEqual(GoalState.Missed, loaded.GoalStateOf(1));
            Assert.AreEqual(10000000, loaded.Settings.goals[1].target);
        }

        [Test]
        public void AModAddsAndReplacesContent()
        {
            var content = new Content
            {
                cargo = new[] { new CargoType { id = "coal", name = "Coal", basePayment = 100 } },
            };
            content.Add(new Content
            {
                cargo = new[]
                {
                    new CargoType { id = "coal", name = "Black coal", basePayment = 200 },
                    new CargoType { id = "clay", name = "Clay", basePayment = 150 },
                },
            });
            CollectionAssert.AreEqual(new[] { "Black coal", "Clay" }, content.cargo.Select(c => c.name));
        }
    }
}
