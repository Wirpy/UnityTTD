using System;
using NUnit.Framework;
using UnityTTD.Core;

namespace UnityTTD.Tests
{
    public class EconomyTests
    {
        private static void RunUntil(Simulation simulation, DateTime date)
        {
            while (simulation.Calendar.Date < date) simulation.Step();
        }

        /// <summary>A game with one-step days, so years pass quickly.</summary>
        private static Simulation FastYears(GameSettings settings)
        {
            settings.secondsPerDay = Simulation.StepSeconds;
            return new Simulation(settings);
        }

        [Test]
        public void ADayLastsAsLongAsTheSettingsSay()
        {
            var simulation = new Simulation(new GameSettings { secondsPerDay = 2f, startYear = 1960 });
            for (int i = 0; i < 39; i++) simulation.Step();
            Assert.AreEqual(new DateTime(1960, 1, 1), simulation.Calendar.Date);
            simulation.Step();
            Assert.AreEqual(new DateTime(1960, 1, 2), simulation.Calendar.Date);
        }

        [Test]
        public void BorrowingStopsAtTheMaximum()
        {
            var simulation = new Simulation(new GameSettings { startMoney = 10000, startLoan = 0, maxLoan = 2500, loanStep = 1000 });
            for (int i = 0; i < 3; i++) Assert.IsTrue(simulation.Borrow().Ok);
            Assert.IsFalse(simulation.Borrow().Ok);
            Assert.AreEqual(2500, simulation.Company.Loan);
            Assert.AreEqual(12500, simulation.Company.Money);
            Assert.AreEqual(0, simulation.Company.ThisYear.Total);
        }

        [Test]
        public void RepayingNeedsTheMoneyAndALoan()
        {
            var simulation = new Simulation(new GameSettings { startMoney = 1500, startLoan = 2000, loanStep = 1000 });
            Assert.IsTrue(simulation.Repay().Ok);
            Assert.IsFalse(simulation.Repay().Ok, "only 500 left");
            Assert.AreEqual(1000, simulation.Company.Loan);
            Assert.AreEqual(500, simulation.Company.Money);
            Assert.IsFalse(new Simulation(new GameSettings { startLoan = 0 }).Repay().Ok);
        }

        [Test]
        public void InterestIsChargedMonthlyAndCountedInItsOwnYear()
        {
            var simulation = FastYears(new GameSettings { startLoan = 12000, loanInterestPercentPerYear = 10f });
            RunUntil(simulation, new DateTime(1951, 1, 1));
            var years = simulation.Company.Years;
            Assert.AreEqual(2, years.Count);
            Assert.AreEqual(1950, years[0].Year);
            Assert.AreEqual(-1200, years[0][FinanceCategory.LoanInterest], 0.001);
            Assert.AreEqual(0, years[1][FinanceCategory.LoanInterest]);
        }

        [Test]
        public void SpendingIsSortedIntoItsOwnLines()
        {
            var simulation = new Simulation(new GameSettings());
            var from = simulation.Stops[0];
            var to = simulation.Stops[1];
            Assert.IsTrue(simulation.BuyBus(from, to).Ok);
            Assert.IsTrue(simulation.SellBus().Ok);
            Assert.IsTrue(simulation.BuildStop(from.Tile.Offset(1, 0)).Ok);

            var year = simulation.Company.ThisYear;
            Assert.AreEqual(0, year[FinanceCategory.Vehicles], "a new bus sells for what it cost");
            Assert.AreEqual(-150, year[FinanceCategory.Construction]);
            Assert.AreEqual(0, year[FinanceCategory.RunningCosts]);
        }

        [Test]
        public void BorrowingAndRepayingAllMoveWholeSteps()
        {
            var simulation = new Simulation(new GameSettings());
            Assert.IsTrue(simulation.Borrow(all: true).Ok);
            Assert.AreEqual(300000, simulation.Company.Loan);
            Assert.IsTrue(simulation.BuildStop(simulation.Stops[0].Tile.Offset(1, 0)).Ok);
            Assert.IsTrue(simulation.Repay(all: true).Ok);
            Assert.AreEqual(10000, simulation.Company.Loan);
            Assert.AreEqual(9850, simulation.Company.Money);
        }

        [Test]
        public void AnOverdraftCostsInterestAndRaisesAWarning()
        {
            var simulation = FastYears(new GameSettings { startMoney = -500000, startLoan = 0, loanInterestPercentPerYear = 12f });
            RunUntil(simulation, new DateTime(1950, 6, 1));
            Assert.Less(simulation.Company.ThisYear[FinanceCategory.LoanInterest], -20000);
            Assert.AreEqual(5, simulation.Company.MonthsInTrouble);
        }

        [Test]
        public void AVehicleLosesValueAsItAges()
        {
            var simulation = FastYears(new GameSettings());
            Assert.IsTrue(simulation.BuyBus(simulation.Stops[0], simulation.Stops[1]).Ok);
            var bus = simulation.Buses[1];
            RunUntil(simulation, new DateTime(1950, 1, 9));
            Assert.AreEqual(4921 - 4921 / 256.0, bus.Value, 0.001);
        }

        [Test]
        public void PaymentGrowsWithDistanceAndFallsWithTime()
        {
            double quick = CargoPayment.Income(3185, 30, 31, 0, 0, 24);
            Assert.AreEqual(3185.0 * 30 * 31 * 255 / 2097152, quick, 0.001);
            Assert.Less(CargoPayment.Income(3185, 30, 31, 100, 0, 24), quick);
            Assert.AreEqual(3185.0 * 30 * 31 * 31 / 2097152, CargoPayment.Income(3185, 30, 31, 10000, 0, 24), 0.001);
        }

        [Test]
        public void OnlyThreeYearsOfBooksAreKept()
        {
            var simulation = FastYears(new GameSettings());
            RunUntil(simulation, new DateTime(1954, 2, 1));
            Assert.AreEqual(3, simulation.Company.Years.Count);
            Assert.AreEqual(1952, simulation.Company.Years[0].Year);
        }

        [Test]
        public void YearlyBooksAddUpToTheCashInHand()
        {
            var simulation = FastYears(new GameSettings());
            RunUntil(simulation, new DateTime(1952, 3, 1));
            double total = 0;
            foreach (var year in simulation.Company.Years) total += year.Total;
            Assert.AreEqual(3, simulation.Company.Years.Count);
            Assert.AreEqual(simulation.Settings.startMoney + total, simulation.Company.Money, 0.001);
        }
    }
}
