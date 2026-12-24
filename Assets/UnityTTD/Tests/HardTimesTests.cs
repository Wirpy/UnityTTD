using System.Linq;
using NUnit.Framework;
using UnityTTD.Core;

namespace UnityTTD.Tests
{
    public class HardTimesTests
    {
        private static void Run(Simulation simulation, int days)
        {
            int steps = (int)(days * simulation.Settings.daySeconds / Simulation.StepSeconds);
            for (int i = 0; i < steps; i++) simulation.Step();
        }

        [Test]
        public void WithoutInflationPricesStayPut()
        {
            var simulation = new Simulation(new GameSettings { startYear = 1990 });
            Assert.AreEqual(1000, simulation.Price(1000));
            Assert.AreEqual(simulation.Settings.maxLoan, simulation.MaxLoan);
        }

        [Test]
        public void InflationRaisesPricesFasterThanPayments()
        {
            var simulation = new Simulation(new GameSettings { inflation = true, startYear = 1950 });
            // Thirty years of about 2% and 1%.
            Assert.That(simulation.Economy.PriceFactor, Is.InRange(1.7, 1.9));
            Assert.That(simulation.Economy.PaymentFactor, Is.InRange(1.3, 1.4));
            Assert.That(simulation.MaxLoan, Is.GreaterThan(simulation.Settings.maxLoan));
            Assert.AreEqual(0, simulation.MaxLoan % simulation.Settings.loanStep);
            double before = simulation.Company.Money;
            simulation.BuildRoad(new TileCoord(0, 0));
            Assert.That(before - simulation.Company.Money, Is.GreaterThan(simulation.Settings.roadCost));
        }

        [Test]
        public void ARecessionComesAndGoes()
        {
            var simulation = new Simulation(new GameSettings { recessions = true, daySeconds = 0.05f });
            for (int month = 0; month < 450 && !simulation.Economy.InRecession; month++) Run(simulation, 30);
            Assert.IsTrue(simulation.Economy.InRecession);
            for (int month = 0; month < 20 && simulation.Economy.InRecession; month++) Run(simulation, 30);
            Assert.IsFalse(simulation.Economy.InRecession);
            CollectionAssert.IsSubsetOf(new[] { "A recession has begun.", "The recession is over." }, simulation.Cargo.News);
        }

        [Test]
        public void DisastersStrikeInTheirYearsAndTheGameGoesOn()
        {
            var settings = new GameSettings { disasters = true, daySeconds = 0.05f, startYear = 1950, vehicleBreakdowns = 0 };
            var content = new Content
            {
                cargo = new[] { new CargoType { id = "coal", name = "Coal", basePayment = 100 } },
                industries = new[] { new IndustryType { id = "mine", name = "Coal mine", produces = "coal", unitsPerBatch = 5, count = 1, disaster = "subsidence" } },
            };
            var simulation = new Simulation(settings, content);
            Run(simulation, 365 * 20);
            Assert.IsTrue(simulation.Cargo.News.Any(n => n.Contains("subsided")), "No subsidence in twenty years.");
            Assert.IsTrue(simulation.Cargo.News.Any(n => n.Contains("UFO")), "No UFO in twenty years.");
            Assert.AreEqual(0, simulation.Buses.Count);
        }

        [Test]
        public void HardTimesAreSavedWithTheGame()
        {
            var simulation = new Simulation(new GameSettings { inflation = true, recessions = true, disasters = true, daySeconds = 0.05f });
            Run(simulation, 400);
            var loaded = SaveGame.Read(SaveGame.Write(simulation));
            Assert.AreEqual(simulation.Economy.PriceFactor, loaded.Economy.PriceFactor);
            Assert.AreEqual(simulation.Economy.PaymentFactor, loaded.Economy.PaymentFactor);
        }
    }
}
