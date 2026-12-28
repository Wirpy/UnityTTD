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
                built += simulation.Trucks.Any(t => t.Owner == rival.Id) || simulation.Trains.Any(t => t.Owner == rival.Id) ? 1 : 0;
                earned += rival.Years.Sum(y => y[FinanceCategory.TransportIncome]) > 5000 ? 1 : 0;
                Assert.IsFalse(rival.Closed);
            }
            Assert.That(built, Is.GreaterThanOrEqualTo(6), "Rivals should manage to run trucks or trains on most maps.");
            Assert.That(earned, Is.GreaterThanOrEqualTo(6));
        }

        [Test]
        public void ARivalHaulsFarByRailWithBridgesAndTunnels()
        {
            int lines = 0, paying = 0, bridges = 0, tunnels = 0;
            for (int seed = 1; seed <= 8; seed++)
            {
                var settings = new GameSettings { seed = seed, rivals = 1, mapSize = 64, hillHeight = 4, seaCoasts = 1, rivers = 2, vehicleBreakdowns = 0 };
                var simulation = new Simulation(settings, CoalAndPower());
                var rival = simulation.Companies[1];
                Run(simulation, 365 * 3);
                bridges += simulation.Map.Spans.Count(s => !s.Tunnel);
                tunnels += simulation.Map.Spans.Count(s => s.Tunnel);
                if (!simulation.Trains.Any(t => t.Owner == rival.Id)) continue;
                lines++;
                paying += rival.Years.Sum(y => y[FinanceCategory.TransportIncome]) > 10000 ? 1 : 0;
                Assert.AreEqual(0, simulation.RailStations.Count(s => s.Owner == rival.Id) % 2, "Every line has two stations and nothing is left over.");
            }
            Assert.That(lines, Is.GreaterThanOrEqualTo(5), "Rivals should lay railways on most maps with a long haul.");
            Assert.That(paying, Is.GreaterThanOrEqualTo(4), "Their trains should reach the other end and be paid.");
            Assert.That(bridges, Is.GreaterThan(0));
            Assert.That(tunnels + bridges, Is.GreaterThan(1));
        }

        [Test]
        public void OnALargeMapRivalsPlanOneAttemptAStepAndASaveInTheMiddleCarriesOn()
        {
            var settings = new GameSettings { seed = 2, rivals = 3, mapSize = 512, hillHeight = 4, seaCoasts = 1, rivers = 1 };
            var content = CoalAndPower();
            // Enough of them that some stand near each other on a map this big.
            foreach (var industry in content.industries) industry.count = 40;
            var simulation = new Simulation(settings, content);
            var waiting = (System.Collections.ICollection)typeof(Simulation)
                .GetField("rivalPlans", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(simulation);
            // Stop partway through the first move that takes more than one step.
            for (int i = 0; i < 20000 && waiting.Count == 0; i++) simulation.Step();
            Assert.That(waiting.Count, Is.GreaterThan(0), "A move should be spread over several steps.");

            var loaded = SaveGame.Read(SaveGame.Write(simulation));
            Assert.AreEqual(StateHash.Of(simulation), StateHash.Of(loaded));
            Run(simulation, 400);
            Run(loaded, 400);
            Assert.AreEqual(StateHash.Of(simulation), StateHash.Of(loaded));
            Assert.That(simulation.Trucks.Count() + simulation.Trains.Count(), Is.GreaterThan(0), "Rivals should still open routes on a large map.");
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
            Run(simulation, 220);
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

        // Debts no company here can ever cover.
        private static Simulation DeepInDebt() => new Simulation(
            new GameSettings { daySeconds = 0.05f, startMoney = 0, startLoan = 100000, maxLoan = 10000 }, new Content());

        [Test]
        public void PlayingAloneTheCompanyIsWarnedButNeverSoldOrClosed()
        {
            var simulation = DeepInDebt();
            Run(simulation, 500);
            var player = simulation.Companies[0];
            Assert.Greater(player.MonthsInTrouble, Simulation.MonthsUntilClosed);
            Assert.IsFalse(player.Closed);
            Assert.IsFalse(simulation.IsForSale(player));
            Assert.IsFalse(simulation.Execute(new RestartCompanyCommand()).Ok);
        }
    }
}
