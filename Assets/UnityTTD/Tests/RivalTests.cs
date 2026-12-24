using System.Linq;
using NUnit.Framework;
using UnityTTD.Core;

namespace UnityTTD.Tests
{
    public class RivalTests
    {
        private static void Run(Simulation simulation, int days)
        {
            int steps = (int)(days * simulation.Settings.daySeconds / Simulation.StepSeconds);
            for (int i = 0; i < steps; i++) simulation.Step();
        }

        private static Content CoalAndPower() => new Content
        {
            cargo = new[] { new CargoType { id = "coal", name = "Coal", basePayment = 5916, fastPeriods = 7, slowPeriods = 255 } },
            industries = new[]
            {
                new IndustryType { id = "mine", name = "Coal mine", produces = "coal", unitsPerBatch = 15, shapes = new[] { "XX/XX" } },
                new IndustryType { id = "power", name = "Power station", accepts = new[] { "coal" }, shapes = new[] { "XX/XX" } },
            },
        };

        [Test]
        public void RivalsBuildRoutesThatEarnMoney()
        {
            int built = 0, earned = 0;
            for (int seed = 1; seed <= 8; seed++)
            {
                var simulation = new Simulation(new GameSettings { seed = seed, rivals = 1, vehicleBreakdowns = 0 }, CoalAndPower());
                var rival = simulation.Companies[1];
                Run(simulation, 365 * 3);
                built += simulation.Trucks.Count(t => t.Owner == rival.Id) > 0 ? 1 : 0;
                earned += rival.Years.Sum(y => y[FinanceCategory.TransportIncome]) > 5000 ? 1 : 0;
                Assert.IsFalse(rival.Closed);
            }
            Assert.That(built, Is.GreaterThanOrEqualTo(6), "Rivals should manage to run trucks on most maps.");
            Assert.That(earned, Is.GreaterThanOrEqualTo(6));
        }

        [Test]
        public void SevenRivalsOnHillsSeaAndRiversPlayTheSameEveryTime()
        {
            GameSettings Settings() => new GameSettings { rivals = 7, mapSize = 64, hillHeight = 4, seaCoasts = 1, rivers = 1 };
            var first = new Simulation(Settings());
            var second = new Simulation(Settings());
            Run(first, 800);
            Run(second, 800);
            Assert.AreEqual(8, first.League().Count);
            for (int i = 0; i < 8; i++) Assert.AreEqual(first.Companies[i].Money, second.Companies[i].Money);

            var loaded = SaveGame.Read(SaveGame.Write(first));
            Run(first, 200);
            Run(loaded, 200);
            for (int i = 0; i < 8; i++) Assert.AreEqual(first.Companies[i].Money, loaded.Companies[i].Money);
        }

        [Test]
        public void ACompanyInTroubleCanBeBoughtOrElseCloses()
        {
            // Nothing to build, and debts it can never cover.
            var settings = new GameSettings { rivals = 2, daySeconds = 0.05f, startMoney = 0, startLoan = 100000, maxLoan = 10000 };
            var simulation = new Simulation(settings, new Content());
            Assert.IsFalse(simulation.Execute(new BuyCompanyCommand(1)).Ok);
            Run(simulation, 120);
            var rival = simulation.Companies[1];
            Assert.IsTrue(simulation.IsForSale(rival));
            // Lend the player the price.
            simulation.Company.Earn(1000000);
            Assert.IsTrue(simulation.Execute(new BuyCompanyCommand(1)).Ok);
            Assert.IsTrue(rival.Closed);
            Assert.AreEqual(2, simulation.League().Count);
            Run(simulation, 400);
            Assert.IsTrue(simulation.Companies[2].Closed);
        }
    }
}
