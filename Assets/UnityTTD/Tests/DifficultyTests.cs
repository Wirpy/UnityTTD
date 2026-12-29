using System.Linq;
using NUnit.Framework;
using UnityTTD.Core;

namespace UnityTTD.Tests
{
    public class DifficultyTests
    {
        private static void Run(Simulation simulation, double days)
        {
            int steps = (int)(days * simulation.Settings.daySeconds / Simulation.StepSeconds);
            for (int i = 0; i < steps; i++) simulation.Step();
        }

        [Test]
        public void BuildingAndRunningCostsRiseWithTheDifficulty()
        {
            var low = new Simulation(new GameSettings(), new Content());
            var high = new Simulation(new GameSettings { buildingCosts = 2, runningCosts = 1 }, new Content());
            Assert.AreEqual(600, low.Price(600));
            Assert.AreEqual(900, high.Price(600));
            Assert.AreEqual(1.0, low.RunningFactor, 1e-9);
            Assert.AreEqual(4.0 / 3.0, high.RunningFactor, 1e-9);
        }

        [Test]
        public void TheNewGameChoicesSetTheLoanInterestAndCosts()
        {
            var settings = new GameSettings();
            var choices = NewGameChoices.From(settings);
            Assert.AreEqual(300000, NewGameChoices.MaxLoans[choices.MaxLoan]);
            choices.MaxLoan = 0;
            choices.Interest = 2;
            choices.BuildingCosts = 1;
            choices.RunningCosts = 2;
            choices.RivalInterval = 2;
            choices.Apply(settings, new Content());
            Assert.AreEqual(100000, settings.maxLoan);
            Assert.AreEqual(100000, settings.startLoan);
            Assert.AreEqual(4f, settings.loanInterestPercentPerYear);
            Assert.AreEqual(1, settings.buildingCosts);
            Assert.AreEqual(2, settings.runningCosts);
            Assert.AreEqual(10, settings.rivalStartInterval);
        }

        [Test]
        public void RivalsStartOneByOneAndASaveKeepsTheDay()
        {
            // Ten minutes is 6000 of these short days.
            var simulation = new Simulation(new GameSettings { rivals = 2, rivalStartInterval = 10, daySeconds = 0.1f }, new Content());
            Assert.AreEqual(1, simulation.Companies.Count);
            Run(simulation, 3000);
            var loaded = SaveGame.Read(SaveGame.Write(simulation));
            Run(simulation, 4000);
            Run(loaded, 4000);
            Assert.AreEqual(2, simulation.Companies.Count);
            Assert.AreEqual(2, loaded.Companies.Count);
            Run(simulation, 7000);
            Assert.AreEqual(3, simulation.Companies.Count);
            Run(simulation, 7000);
            Assert.AreEqual(3, simulation.Companies.Count, "No more than were asked for.");
        }

        [Test]
        public void RivalsCanBeAddedToARunningGameUpToFourteen()
        {
            var simulation = new Simulation(new GameSettings(), new Content());
            Assert.IsTrue(simulation.Execute(new SetRuleCommand(GameRule.Rivals, 20)).Ok);
            Run(simulation, 2);
            Assert.AreEqual(15, simulation.Companies.Count);
            Assert.AreEqual(14, simulation.Companies.Count(c => c.Computer));
            Assert.AreEqual(15, simulation.Companies.Select(c => c.Name).Distinct().Count());
        }
    }
}
